using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;
using Microsoft.EntityFrameworkCore;
using VittaNexo.Application.Interfaces;
using VittaNexo.Application.Services;
using VittaNexo.Domain.Entities;
using VittaNexo.Infrastructure.Data;
using VittaNexo.Infrastructure.Repositories;

namespace VittaNexo.Tests.Unit;

/// <summary>
/// Teste de propriedade da geração das mensalidades da plataforma
/// (ClientInvoiceService.EnsureMonthAsync) sobre o EF Core InMemory.
/// </summary>
public class InvoiceGenerationPropertyTests
{
    private static readonly TimeProvider Clock =
        new FixedTimeProvider(new DateTimeOffset(2026, 4, 1, 2, 0, 0, TimeSpan.Zero));

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }

    // ---------- Especificação gerada ----------

    /// <summary>Fatura já gravada antes da geração (do mês alvo ou de outro mês).</summary>
    /// <param name="MonthOffset">Distância em meses do mês alvo (0 = o próprio mês alvo).</param>
    public sealed record ExistingInvoiceSpec(int MonthOffset, decimal Amount, int DueDay, bool Paid)
    {
        public override string ToString() =>
            $"(+{MonthOffset}m valor={Amount} dia={DueDay} {(Paid ? "paga" : "sem pagamento")})";
    }

    public sealed record ClientSpec(
        bool IsActive,
        int DueDay,
        decimal PlanAmount,
        ExistingInvoiceSpec? TargetInvoice,
        ExistingInvoiceSpec[] OtherMonthInvoices)
    {
        public override string ToString() =>
            $"{(IsActive ? "ativo" : "inativo")} dia={DueDay} plano={PlanAmount} " +
            $"alvo={(TargetInvoice?.ToString() ?? "nenhuma")} " +
            $"outros=[{string.Join(" ", OtherMonthInvoices.Select(o => o.ToString()))}]";
    }

    public sealed record Scenario(int Year, int Month, int Runs, ClientSpec[] Clients)
    {
        public override string ToString() =>
            $"{Year}-{Month:00} execuções={Runs}; clientes=[{string.Join("; ", Clients.Select(c => c.ToString()))}]";
    }

    private static readonly Gen<decimal> AmountGen =
        Gen.OneOf(Gen.Constant(0m), Gen.Choose(1, 1_000_000).Select(cents => cents / 100m));

    private static readonly Gen<int> DueDayGen = Gen.Choose(BillingRules.MinDueDay, BillingRules.MaxDueDay);

    private static Gen<ExistingInvoiceSpec> ExistingInvoiceGen(Gen<int> offsetGen) =>
        from offset in offsetGen
        from amount in AmountGen
        from dueDay in DueDayGen
        from paid in Gen.Elements(true, false)
        select new ExistingInvoiceSpec(offset, amount, dueDay, paid);

    // Outros meses: de 3 meses antes a 3 meses depois do alvo, nunca o próprio mês alvo
    private static readonly Gen<int> OtherOffsetGen = Gen.Elements(-3, -2, -1, 1, 2, 3);

    private static readonly Gen<ClientSpec> ClientGen =
        from isActive in Gen.Elements(true, false)
        from dueDay in DueDayGen
        from plan in AmountGen
        from hasTarget in Gen.Elements(true, false)
        from target in ExistingInvoiceGen(Gen.Constant(0))
        from otherCount in Gen.Choose(0, 2)
        from others in ExistingInvoiceGen(OtherOffsetGen).ArrayOf(otherCount)
        select new ClientSpec(
            isActive, dueDay, plan, hasTarget ? target : null,
            // Uma fatura por mês por Cliente, como garante o índice único
            others.DistinctBy(o => o.MonthOffset).ToArray());

    private static readonly Gen<Scenario> ScenarioGen =
        from year in Gen.Choose(2024, 2030)
        from month in Gen.Choose(1, 12)
        from runs in Gen.Choose(1, 4)
        from count in Gen.Choose(0, 6)
        from clients in ClientGen.ArrayOf(count)
        select new Scenario(year, month, runs, clients);

    // ---------- Execução ----------

    /// <summary>Cópia de todos os campos de uma fatura, para conferir que nada mudou.</summary>
    private sealed record InvoiceSnapshot(
        Guid Id, Guid ClientId, int Year, int Month, decimal Amount, DateOnly DueDate,
        DateOnly? PaidAt, decimal? PaidAmount, string? PaymentMethod, string? Observation,
        DateTime CreatedAt, DateTime? UpdatedAt)
    {
        public static InvoiceSnapshot Of(ClientInvoice i) => new(
            i.Id, i.ClientId, i.Year, i.Month, i.Amount, i.DueDate,
            i.PaidAt, i.PaidAmount, i.PaymentMethod, i.Observation, i.CreatedAt, i.UpdatedAt);
    }

    private static VittaNexoDbContext CreateContext(string databaseName) =>
        new(new DbContextOptionsBuilder<VittaNexoDbContext>().UseInMemoryDatabase(databaseName).Options,
            FixedTenantContext.None);

    private static ClientInvoiceService CreateService(VittaNexoDbContext context) =>
        new(new ClientInvoiceRepository(context), new AuditLogRepository(context), Clock,
            Guid.NewGuid(), "usuarioadm");

    private static ClientInvoice ToInvoice(Guid clientId, DateOnly targetMonth, ExistingInvoiceSpec spec)
    {
        var month = targetMonth.AddMonths(spec.MonthOffset);
        return new ClientInvoice
        {
            ClientId = clientId,
            Year = month.Year,
            Month = month.Month,
            Amount = spec.Amount,
            DueDate = new DateOnly(month.Year, month.Month, spec.DueDay),
            PaidAt = spec.Paid ? new DateOnly(month.Year, month.Month, 1) : null,
            PaidAmount = spec.Paid ? spec.Amount + 1m : null,
            PaymentMethod = spec.Paid ? "Pix" : null,
            Observation = spec.Paid ? "Pagamento anterior" : null,
            CreatedAt = new DateTime(2020, 1, 1, 12, 0, 0, DateTimeKind.Utc),
            UpdatedAt = spec.Paid ? new DateTime(2020, 1, 2, 12, 0, 0, DateTimeKind.Utc) : null
        };
    }

    private static async Task<Property> CheckAsync(Scenario scenario)
    {
        var databaseName = Guid.NewGuid().ToString();
        var targetMonth = new DateOnly(scenario.Year, scenario.Month, 1);
        var clients = new List<(Client Client, ClientSpec Spec)>();

        // Estado inicial: Clientes e faturas já existentes
        await using (var context = CreateContext(databaseName))
        {
            for (var index = 0; index < scenario.Clients.Length; index++)
            {
                var spec = scenario.Clients[index];
                var client = new Client
                {
                    TradeName = $"Studio {index:00}",
                    ContactName = "Responsável",
                    Email = $"studio{index}@example.com",
                    MaxStudents = 50,
                    PlanAmount = spec.PlanAmount,
                    DueDay = spec.DueDay,
                    IsActive = spec.IsActive
                };
                context.Clients.Add(client);
                if (spec.TargetInvoice is not null)
                    context.ClientInvoices.Add(ToInvoice(client.Id, targetMonth, spec.TargetInvoice));
                foreach (var other in spec.OtherMonthInvoices)
                    context.ClientInvoices.Add(ToInvoice(client.Id, targetMonth, other));
                clients.Add((client, spec));
            }
            await context.SaveChangesAsync();
        }

        List<InvoiceSnapshot> before;
        await using (var context = CreateContext(databaseName))
        {
            before = (await context.ClientInvoices.AsNoTracking().ToListAsync()).Select(InvoiceSnapshot.Of).ToList();
        }

        // k execuções, cada uma num contexto novo, como requisições separadas
        var results = new List<int>();
        for (var run = 0; run < scenario.Runs; run++)
        {
            await using var context = CreateContext(databaseName);
            results.Add(await CreateService(context).EnsureMonthAsync(scenario.Year, scenario.Month));
        }

        List<ClientInvoice> after;
        await using (var context = CreateContext(databaseName))
        {
            after = await context.ClientInvoices.AsNoTracking().ToListAsync();
        }

        var beforeIds = before.Select(b => b.Id).ToHashSet();
        var created = after.Where(i => !beforeIds.Contains(i.Id)).ToList();
        var expectedCreatedClients = clients
            .Where(c => c.Spec.IsActive && c.Spec.TargetInvoice is null)
            .Select(c => c.Client.Id)
            .ToHashSet();

        // As faturas que já existiam (do mês alvo e de outros meses) continuam idênticas
        var afterById = after.ToDictionary(i => i.Id);
        var preservedUnchanged = before.All(b =>
            afterById.TryGetValue(b.Id, out var current) && InvoiceSnapshot.Of(current) == b);

        // Exatamente uma fatura nova por Cliente ativo sem fatura do mês, e só do mês alvo
        var createdOnlyTargetMonth = created.All(i => i.Year == scenario.Year && i.Month == scenario.Month);
        var createdClients = created.Select(i => i.ClientId).ToList();
        var createdExactly = createdClients.Count == expectedCreatedClients.Count
            && createdClients.ToHashSet().SetEquals(expectedCreatedClients);

        // Nenhum Cliente inativo ganhou fatura nova
        var inactiveIds = clients.Where(c => !c.Spec.IsActive).Select(c => c.Client.Id).ToHashSet();
        var noneForInactive = created.All(i => !inactiveIds.Contains(i.ClientId));

        // Vencimento no Dia_de_Vencimento do mês alvo e valor do plano vigente, sem pagamento
        var specById = clients.ToDictionary(c => c.Client.Id, c => c.Spec);
        var createdValues = created.All(i =>
            specById.TryGetValue(i.ClientId, out var spec)
            && i.DueDate == new DateOnly(scenario.Year, scenario.Month, spec.DueDay)
            && i.Amount == spec.PlanAmount
            && i.PaidAt is null && i.PaidAmount is null && i.PaymentMethod is null);

        // Uma fatura do mês alvo por Cliente que tem fatura nesse mês
        var oneTargetPerClient = after
            .Where(i => i.Year == scenario.Year && i.Month == scenario.Month)
            .GroupBy(i => i.ClientId)
            .All(g => g.Count() == 1);

        // A primeira execução informa quantas criou; as seguintes não criam nada
        var returnValues = results[0] == expectedCreatedClients.Count && results.Skip(1).All(r => r == 0);

        return preservedUnchanged.Label("faturas existentes inalteradas")
            .And(createdOnlyTargetMonth.Label("novas só do mês alvo"))
            .And(createdExactly.Label(
                $"uma nova por Cliente ativo sem fatura (esperadas {expectedCreatedClients.Count}, criadas {created.Count})"))
            .And(noneForInactive.Label("nenhuma para Cliente inativo"))
            .And(createdValues.Label("vencimento e valor do plano vigentes"))
            .And(oneTargetPerClient.Label("no máximo uma do mês alvo por Cliente"))
            .And(returnValues.Label($"retornos [{string.Join(", ", results)}]"));
    }

    // Property 3: Geração de mensalidades idempotente e completa
    // **Validates: Requirements 3.6, 5.1, 5.2, 5.3**
    [Property(MaxTest = 200)]
    public Property Property3_GeracaoDeMensalidadesIdempotenteECompleta()
    {
        return Prop.ForAll(Arb.From(ScenarioGen),
            scenario => CheckAsync(scenario).GetAwaiter().GetResult());
    }
}
