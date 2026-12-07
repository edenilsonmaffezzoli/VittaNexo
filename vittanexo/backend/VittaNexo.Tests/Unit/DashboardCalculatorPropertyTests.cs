using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;
using VittaNexo.Application.Services;
using VittaNexo.Domain.Entities;

namespace VittaNexo.Tests.Unit;

/// <summary>
/// Teste de propriedade do Painel do ADM (DashboardCalculator.Build), comparado com um modelo
/// de referência escrito a partir do Glossário, sem usar BillingRules.
/// </summary>
public class DashboardCalculatorPropertyTests
{
    // ---------- Especificação gerada ----------

    /// <param name="MonthOffset">Distância em meses do mês de hoje (de -14 a +14).</param>
    /// <param name="PaidOffsetDays">Dias somados ao vencimento para a data de pagamento; nulo = sem pagamento.</param>
    public sealed record InvoiceSpec(int MonthOffset, decimal Amount, int? PaidOffsetDays, decimal PaidAmount)
    {
        public override string ToString() =>
            $"({MonthOffset:+0;-0;0}m valor={Amount} " +
            (PaidOffsetDays.HasValue ? $"paga {PaidOffsetDays:+0;-0;0}d valorPago={PaidAmount})" : "sem pagamento)");
    }

    /// <param name="ActiveStudents">Alunos ativos informados ao painel; nulo = Cliente fora do dicionário.</param>
    public sealed record ClientSpec(
        string TradeName, bool IsActive, int DueDay, int MaxStudents, int? ActiveStudents, InvoiceSpec[] Invoices)
    {
        public override string ToString() =>
            $"{TradeName} {(IsActive ? "ativo" : "inativo")} dia={DueDay} limite={MaxStudents} " +
            $"alunos={(ActiveStudents?.ToString() ?? "-")} faturas=[{string.Join(" ", Invoices.Select(i => i.ToString()))}]";
    }

    public sealed record Scenario(DateOnly Today, int Months, ClientSpec[] Clients)
    {
        public override string ToString() =>
            $"hoje={Today:yyyy-MM-dd} meses={Months}; clientes=[{string.Join("; ", Clients.Select(c => c.ToString()))}]";
    }

    private static readonly Gen<decimal> AmountGen =
        Gen.OneOf(Gen.Constant(0m), Gen.Choose(1, 100_000).Select(cents => cents / 100m));

    private static readonly Gen<InvoiceSpec> InvoiceGen =
        from offset in Gen.Choose(-14, 14)
        from amount in AmountGen
        from paid in Gen.Elements(true, false)
        from paidOffset in Gen.Choose(-20, 40)
        from paidAmount in Gen.OneOf(Gen.Constant(amount), AmountGen)
        select new InvoiceSpec(offset, amount, paid ? paidOffset : null, paidAmount);

    // Nomes repetidos e com maiúsculas diferentes exercitam os desempates de ordenação
    private static readonly Gen<string> TradeNameGen =
        Gen.Elements("Alfa", "alfa", "Beta", "BETA", "Gama", "Delta", "Épsilon", "Zeta");

    private static readonly Gen<ClientSpec> ClientGen =
        from name in TradeNameGen
        from isActive in Gen.Elements(true, true, true, false)
        from dueDay in Gen.Choose(1, 28)
        from maxStudents in Gen.Choose(1, 20)
        from students in Gen.Choose(0, 25)
        from inDictionary in Gen.Elements(true, true, true, true, false)
        from count in Gen.Choose(0, 6)
        from invoices in InvoiceGen.ArrayOf(count)
        select new ClientSpec(
            name, isActive, dueDay, maxStudents, inDictionary ? students : null,
            // Uma fatura por Cliente e mês, como garante o índice único
            invoices.DistinctBy(i => i.MonthOffset).ToArray());

    // Hoje em qualquer dia do mês, incluindo viradas de mês e de ano
    private static readonly Gen<DateOnly> TodayGen =
        from year in Gen.Choose(2024, 2030)
        from month in Gen.Choose(1, 12)
        from day in Gen.Choose(1, DateTime.DaysInMonth(year, month))
        select new DateOnly(year, month, day);

    private static readonly Gen<Scenario> ScenarioGen =
        from today in TodayGen
        from months in Gen.Elements(6, 12)
        from count in Gen.Choose(0, 8)
        from clients in ClientGen.ArrayOf(count)
        select new Scenario(today, months, clients);

    // ---------- Montagem das entradas ----------

    private static (List<Client> Clients, List<ClientInvoice> Invoices, Dictionary<Guid, int> Students)
        BuildInputs(Scenario scenario)
    {
        var clients = new List<Client>();
        var invoices = new List<ClientInvoice>();
        var students = new Dictionary<Guid, int>();
        var currentMonth = new DateOnly(scenario.Today.Year, scenario.Today.Month, 1);

        foreach (var spec in scenario.Clients)
        {
            var client = new Client
            {
                TradeName = spec.TradeName,
                ContactName = "Responsável",
                Email = "contato@exemplo.com",
                MaxStudents = spec.MaxStudents,
                PlanAmount = 100m,
                DueDay = spec.DueDay,
                IsActive = spec.IsActive
            };
            clients.Add(client);
            if (spec.ActiveStudents.HasValue)
                students[client.Id] = spec.ActiveStudents.Value;

            foreach (var inv in spec.Invoices)
            {
                var month = currentMonth.AddMonths(inv.MonthOffset);
                var dueDate = new DateOnly(month.Year, month.Month, spec.DueDay);
                invoices.Add(new ClientInvoice
                {
                    ClientId = client.Id,
                    Year = month.Year,
                    Month = month.Month,
                    Amount = inv.Amount,
                    DueDate = dueDate,
                    PaidAt = inv.PaidOffsetDays.HasValue ? dueDate.AddDays(inv.PaidOffsetDays.Value) : null,
                    PaidAmount = inv.PaidOffsetDays.HasValue ? inv.PaidAmount : null
                });
            }
        }

        return (clients, invoices, students);
    }

    // ---------- Modelo de referência (Glossário) ----------

    // Atrasada: sem pagamento e vencimento anterior à Data_Atual
    private static bool IsOverdue(ClientInvoice i, DateOnly today) => i.PaidAt is null && i.DueDate < today;

    // Em_Aberto: sem pagamento e não atrasada
    private static bool IsOpen(ClientInvoice i, DateOnly today) => i.PaidAt is null && !(i.DueDate < today);

    private static string ReferenceSituation(IReadOnlyCollection<ClientInvoice> invoices, DateOnly today)
    {
        if (invoices.Any(i => IsOverdue(i, today)))
            return "Atrasado";

        var monthKey = today.Year * 12 + today.Month;
        if (invoices.Any(i => IsOpen(i, today) && i.DueDate.Year * 12 + i.DueDate.Month <= monthKey))
            return "EmAberto";

        return "EmDia";
    }

    /// <summary>Meses do período, do mais antigo ao mês de hoje, por aritmética de (ano, mês).</summary>
    private static List<(int Year, int Month)> ReferenceMonths(DateOnly today, int months)
    {
        var result = new List<(int, int)>();
        var index = today.Year * 12 + (today.Month - 1);
        for (var k = months - 1; k >= 0; k--)
        {
            var i = index - k;
            result.Add((i / 12, i % 12 + 1));
        }
        return result;
    }

    private static Property Check(Scenario scenario)
    {
        var (clients, invoices, students) = BuildInputs(scenario);
        var today = scenario.Today;

        var dto = DashboardCalculator.Build(clients, invoices, students, today, scenario.Months);

        // Receita: um item por mês do período, somando faturas de todos os Clientes
        var refMonths = ReferenceMonths(today, scenario.Months);
        var revenueMonthsOk = dto.Revenue.Select(r => (r.Year, r.Month)).SequenceEqual(refMonths);
        var revenueSumsOk = revenueMonthsOk && dto.Revenue.All(r =>
        {
            var ofMonth = invoices.Where(i => i.Year == r.Year && i.Month == r.Month).ToList();
            var expected = 0m;
            var received = 0m;
            foreach (var i in ofMonth)
            {
                expected += i.Amount;
                received += i.PaidAmount ?? 0m;
            }
            return r.Expected == expected && r.Received == received;
        });
        var thisMonthOk = dto.Revenue.Count > 0
            && dto.ExpectedThisMonth == dto.Revenue[^1].Expected
            && dto.ReceivedThisMonth == dto.Revenue[^1].Received;

        var active = clients.Where(c => c.IsActive).ToList();
        var invoicesOf = active.ToDictionary(c => c.Id, c => invoices.Where(i => i.ClientId == c.Id).ToList());
        var situationOf = active.ToDictionary(c => c.Id, c => ReferenceSituation(invoicesOf[c.Id], today));

        // Atrasados: exatamente os Clientes ativos em situação Atrasado
        var refOverdue = active
            .Where(c => situationOf[c.Id] == "Atrasado")
            .Select(c =>
            {
                var late = invoicesOf[c.Id].Where(i => IsOverdue(i, today)).ToList();
                var oldest = late.Min(i => i.DueDate);
                return (c.Id, Amount: late.Sum(i => i.Amount), Days: today.DayNumber - oldest.DayNumber);
            })
            .ToList();
        var overdueByClient = dto.Overdue.GroupBy(o => o.ClientId).ToDictionary(g => g.Key, g => g.ToList());
        var overdueSetOk = dto.Overdue.Count == refOverdue.Count
            && refOverdue.All(r => overdueByClient.TryGetValue(r.Id, out var items)
                && items.Count == 1 && items[0].Amount == r.Amount && items[0].DaysOverdue == r.Days);
        var overdueOrderOk = dto.Overdue.Zip(dto.Overdue.Skip(1)).All(p => p.First.DaysOverdue >= p.Second.DaysOverdue);
        var overdueCountOk = dto.OverdueClients == refOverdue.Count;
        var overdueAmountOk = dto.OverdueAmount == active
            .SelectMany(c => invoicesOf[c.Id])
            .Where(i => IsOverdue(i, today))
            .Sum(i => i.Amount);

        // Situações: cada Cliente ativo contado uma vez, na situação certa
        var activeOk = dto.ActiveClients == active.Count;
        var situationsOk = dto.Situations.EmDia == situationOf.Values.Count(s => s == "EmDia")
            && dto.Situations.EmAberto == situationOf.Values.Count(s => s == "EmAberto")
            && dto.Situations.Atrasado == situationOf.Values.Count(s => s == "Atrasado");
        var situationsSumOk = dto.Situations.EmDia + dto.Situations.EmAberto + dto.Situations.Atrasado == active.Count;

        // Uso: todos os Clientes ativos uma vez, em ordem não crescente de percentual
        var usageByClient = dto.Usage.GroupBy(u => u.ClientId).ToDictionary(g => g.Key, g => g.ToList());
        var usageSetOk = dto.Usage.Count == active.Count && active.All(c =>
        {
            if (!usageByClient.TryGetValue(c.Id, out var items) || items.Count != 1)
                return false;
            var studentsOfClient = students.TryGetValue(c.Id, out var n) ? n : 0;
            var percent = Math.Round(studentsOfClient * 100m / c.MaxStudents, 1, MidpointRounding.AwayFromZero);
            var u = items[0];
            return u.ActiveStudents == studentsOfClient && u.MaxStudents == c.MaxStudents
                && u.Percent == percent && u.TradeName == c.TradeName;
        });
        var usageOrderOk = dto.Usage.Zip(dto.Usage.Skip(1)).All(p => p.First.Percent >= p.Second.Percent);

        return revenueMonthsOk.Label($"meses da receita [{string.Join(", ", dto.Revenue.Select(r => $"{r.Year}-{r.Month:00}"))}]")
            .And(revenueSumsOk.Label("previsto e recebido por mês"))
            .And(thisMonthOk.Label("previsto e recebido do mês atual = último mês da receita"))
            .And(overdueSetOk.Label($"lista de atrasados (esperados {refOverdue.Count}, obtidos {dto.Overdue.Count})"))
            .And(overdueOrderOk.Label("atrasados por dias decrescentes"))
            .And(overdueCountOk.Label($"overdueClients={dto.OverdueClients}"))
            .And(overdueAmountOk.Label($"overdueAmount={dto.OverdueAmount}"))
            .And(activeOk.Label($"activeClients={dto.ActiveClients}"))
            .And(situationsOk.Label(
                $"situações emDia={dto.Situations.EmDia} emAberto={dto.Situations.EmAberto} atrasado={dto.Situations.Atrasado}"))
            .And(situationsSumOk.Label("soma das situações = Clientes ativos"))
            .And(usageSetOk.Label("uso com cada Cliente ativo uma vez"))
            .And(usageOrderOk.Label("uso em percentual não crescente"));
    }

    // Property 7: Painel do ADM igual às somas de referência
    // **Validates: Requirements 7.5, 7.6, 7.8, 7.9**
    [Property(MaxTest = 200)]
    public Property Property7_PainelDoAdmIgualAsSomasDeReferencia()
    {
        return Prop.ForAll(Arb.From(ScenarioGen), Check);
    }
}
