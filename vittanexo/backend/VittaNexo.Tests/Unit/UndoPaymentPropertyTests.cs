using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;
using Microsoft.EntityFrameworkCore;
using VittaNexo.Application.DTOs;
using VittaNexo.Application.Interfaces;
using VittaNexo.Application.Services;
using VittaNexo.Domain.Entities;
using VittaNexo.Infrastructure.Data;
using VittaNexo.Infrastructure.Repositories;

namespace VittaNexo.Tests.Unit;

/// <summary>
/// Teste de propriedade de registrar e desfazer o pagamento de uma mensalidade da plataforma
/// (ClientInvoiceService.RegisterPaymentAsync e UndoPaymentAsync) sobre o EF Core InMemory.
/// </summary>
public class UndoPaymentPropertyTests
{
    // 01/04/2026 02:00 UTC = 31/03/2026 23:00 em São Paulo: a Data_Atual é 31/03/2026
    private static readonly DateOnly Hoje = new(2026, 3, 31);
    private static readonly TimeProvider Clock =
        new FixedTimeProvider(new DateTimeOffset(2026, 4, 1, 2, 0, 0, TimeSpan.Zero));

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }

    // ---------- Especificação gerada ----------

    /// <param name="DueOffset">Dias do vencimento em relação a hoje (negativo = já venceu).</param>
    /// <param name="PaidOffset">Dias da data do pagamento antes de hoje (0 a 60).</param>
    public sealed record Scenario(
        int DueOffset,
        decimal Amount,
        int PaidOffset,
        decimal PaidAmount,
        string PaymentMethod,
        string? Observation)
    {
        public override string ToString() =>
            $"vencimento=hoje{DueOffset:+#;-#;+0}d valor={Amount} pago=hoje-{PaidOffset}d " +
            $"valorPago={PaidAmount} forma=\"{PaymentMethod}\" obs={(Observation is null ? "nula" : $"\"{Observation}\"")}";
    }

    // Valores de 0 a 10000 com duas casas decimais
    private static readonly Gen<decimal> AmountGen = Gen.Choose(0, 1_000_000).Select(cents => cents / 100m);

    // Valor pago válido: maior que zero, até 10000
    private static readonly Gen<decimal> PaidAmountGen = Gen.Choose(1, 1_000_000).Select(cents => cents / 100m);

    private static readonly char[] Letters =
        "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789çãéõÁ-/".ToCharArray();

    // Texto sem espaços nas pontas (o serviço apara) e com espaços internos possíveis
    private static Gen<string> TextGen(int maxLength) =>
        from length in Gen.Choose(1, maxLength)
        from middle in Gen.Elements(Letters.Append(' ').ToArray()).ArrayOf(Math.Max(0, length - 2))
        from first in Gen.Elements(Letters)
        from last in Gen.Elements(Letters)
        select length == 1 ? first.ToString() : first + new string(middle) + last;

    private static readonly Gen<Scenario> ScenarioGen =
        from dueOffset in Gen.Choose(-90, 60)
        from amount in AmountGen
        from paidOffset in Gen.Choose(0, 60)
        from paidAmount in PaidAmountGen
        from method in TextGen(ClientInvoice.PaymentMethodMaxLength)
        from hasObservation in Gen.Elements(true, false)
        from observation in TextGen(ClientInvoice.ObservationMaxLength)
        select new Scenario(dueOffset, amount, paidOffset, paidAmount, method, hasObservation ? observation : null);

    // ---------- Execução ----------

    /// <summary>Valores de negócio da fatura (sem CreatedAt e UpdatedAt) e a situação calculada.</summary>
    private sealed record InvoiceState(
        Guid Id, Guid ClientId, int Year, int Month, decimal Amount, DateOnly DueDate,
        DateOnly? PaidAt, decimal? PaidAmount, string? PaymentMethod, string? Observation,
        ClientInvoiceStatus Status)
    {
        public static InvoiceState Of(ClientInvoice i) => new(
            i.Id, i.ClientId, i.Year, i.Month, i.Amount, i.DueDate,
            i.PaidAt, i.PaidAmount, i.PaymentMethod, i.Observation,
            BillingRules.InvoiceStatus(i, Hoje));
    }

    private static VittaNexoDbContext CreateContext(string databaseName) =>
        new(new DbContextOptionsBuilder<VittaNexoDbContext>().UseInMemoryDatabase(databaseName).Options,
            FixedTenantContext.None);

    private static ClientInvoiceService CreateService(VittaNexoDbContext context) =>
        new(new ClientInvoiceRepository(context), new AuditLogRepository(context), Clock,
            Guid.NewGuid(), "usuarioadm");

    private static async Task<InvoiceState> LoadAsync(string databaseName, Guid id)
    {
        await using var context = CreateContext(databaseName);
        return InvoiceState.Of(await context.ClientInvoices.AsNoTracking().SingleAsync(i => i.Id == id));
    }

    private static async Task<Property> CheckAsync(Scenario scenario)
    {
        var databaseName = Guid.NewGuid().ToString();
        var dueDate = Hoje.AddDays(scenario.DueOffset);
        Guid invoiceId;

        // Estado inicial: Cliente com uma fatura sem pagamento e sem observação
        await using (var context = CreateContext(databaseName))
        {
            var client = new Client
            {
                TradeName = "Studio Propriedade",
                ContactName = "Responsável",
                Email = "studio@example.com",
                MaxStudents = 50,
                PlanAmount = scenario.Amount,
                DueDay = Math.Min(dueDate.Day, BillingRules.MaxDueDay)
            };
            var invoice = new ClientInvoice
            {
                ClientId = client.Id,
                Year = dueDate.Year,
                Month = dueDate.Month,
                Amount = scenario.Amount,
                DueDate = dueDate,
                CreatedAt = new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc)
            };
            context.Clients.Add(client);
            context.ClientInvoices.Add(invoice);
            await context.SaveChangesAsync();
            invoiceId = invoice.Id;
        }

        var before = await LoadAsync(databaseName, invoiceId);

        var request = new RegisterClientInvoicePaymentRequest
        {
            PaidAt = Hoje.AddDays(-scenario.PaidOffset),
            PaidAmount = scenario.PaidAmount,
            PaymentMethod = scenario.PaymentMethod,
            Observation = scenario.Observation
        };

        // Registrar e desfazer em contextos separados, como requisições diferentes
        ClientInvoiceDto registered;
        await using (var context = CreateContext(databaseName))
        {
            registered = await CreateService(context).RegisterPaymentAsync(invoiceId, request);
        }
        var paid = await LoadAsync(databaseName, invoiceId);

        ClientInvoiceDto undone;
        await using (var context = CreateContext(databaseName))
        {
            undone = await CreateService(context).UndoPaymentAsync(invoiceId);
        }
        var after = await LoadAsync(databaseName, invoiceId);

        // Estado intermediário: paga, com os dados do pagamento pedido e o resto igual
        var expectedPaid = before with
        {
            PaidAt = request.PaidAt,
            PaidAmount = request.PaidAmount,
            PaymentMethod = request.PaymentMethod,
            Observation = request.Observation,
            Status = ClientInvoiceStatus.Paga
        };
        var paidAsRequested = paid == expectedPaid;
        var registeredDto = registered.Status == nameof(ClientInvoiceStatus.Paga)
            && registered.PaidAt == request.PaidAt
            && registered.PaidAmount == request.PaidAmount
            && registered.DaysOverdue == 0;

        // Depois de desfazer: os mesmos valores e a mesma situação de antes
        var restored = after == before;
        var undoneDto = undone.Status == before.Status.ToString()
            && undone.PaidAt is null && undone.PaidAmount is null
            && undone.PaymentMethod is null && undone.Observation is null
            && undone.DaysOverdue == (before.Status == ClientInvoiceStatus.Atrasada
                ? BillingRules.DaysOverdue(dueDate, Hoje)
                : 0);

        return paidAsRequested.Label($"após registrar: esperado paga com o pedido, obtido {paid}")
            .And(registeredDto.Label($"retorno do registro: {registered.Status} {registered.PaidAt} {registered.PaidAmount}"))
            .And(restored.Label($"após desfazer: antes {before}, depois {after}"))
            .And(undoneDto.Label($"retorno do desfazer: {undone.Status} atraso={undone.DaysOverdue}"));
    }

    // Property 5: Desfazer pagamento volta ao estado anterior
    // **Validates: Requirements 5.8**
    [Property(MaxTest = 200)]
    public Property Property5_DesfazerPagamentoVoltaAoEstadoAnterior()
    {
        return Prop.ForAll(Arb.From(ScenarioGen),
            scenario => CheckAsync(scenario).GetAwaiter().GetResult());
    }
}
