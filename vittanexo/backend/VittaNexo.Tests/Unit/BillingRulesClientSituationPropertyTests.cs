using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;
using VittaNexo.Application.Services;
using VittaNexo.Domain.Entities;

namespace VittaNexo.Tests.Unit;

/// <summary>
/// Teste de propriedade da situação financeira do Cliente (BillingRules.ClientSituation),
/// comparada com um modelo de referência escrito direto a partir do Glossário.
/// </summary>
public class BillingRulesClientSituationPropertyTests
{
    // ---------- Especificação gerada ----------

    /// <param name="DueDate">Vencimento da fatura.</param>
    /// <param name="PaidAt">Data do pagamento, ou nulo quando não paga.</param>
    public sealed record InvoiceSpec(DateOnly DueDate, DateOnly? PaidAt)
    {
        public override string ToString() =>
            $"venc={DueDate:yyyy-MM-dd} pago={(PaidAt.HasValue ? PaidAt.Value.ToString("yyyy-MM-dd") : "não")}";
    }

    public sealed record Scenario(DateOnly Today, InvoiceSpec[] Invoices)
    {
        public override string ToString() =>
            $"hoje={Today:yyyy-MM-dd}; faturas=[{string.Join("; ", Invoices.Select(i => i.ToString()))}]";
    }

    // Data_Atual entre 2025 e 2027, com qualquer dia do mês (inclusive 29 a 31 e viradas de ano)
    private static readonly Gen<DateOnly> TodayGen =
        Gen.Choose(0, 3 * 365).Select(offset => new DateOnly(2025, 1, 1).AddDays(offset));

    /// <summary>
    /// Vencimentos perto de hoje: o mesmo dia, dias vizinhos, dias corridos até cerca de dois meses
    /// para os dois lados e o Dia_de_Vencimento (1 a 28) de meses anteriores, do mês atual e dos próximos.
    /// </summary>
    private static Gen<DateOnly> DueDateGen(DateOnly today) =>
        Gen.OneOf(
            Gen.Elements(today, today.AddDays(-1), today.AddDays(1)),
            Gen.Choose(-70, 70).Select(days => today.AddDays(days)),
            from months in Gen.Choose(-3, 3)
            from day in Gen.Choose(BillingRules.MinDueDay, BillingRules.MaxDueDay)
            let month = new DateOnly(today.Year, today.Month, 1).AddMonths(months)
            select new DateOnly(month.Year, month.Month, day));

    private static Gen<InvoiceSpec> InvoiceGen(DateOnly today) =>
        from due in DueDateGen(today)
        from paid in Gen.Elements(true, false)
        from paidOffset in Gen.Choose(-40, 0)
        select new InvoiceSpec(due, paid ? today.AddDays(paidOffset) : null);

    private static readonly Gen<Scenario> ScenarioGen =
        from today in TodayGen
        from count in Gen.Choose(0, 8)
        from invoices in InvoiceGen(today).ArrayOf(count)
        select new Scenario(today, invoices);

    // ---------- Modelo de referência ----------

    /// <summary>
    /// Situação_Financeira pelo Glossário, sem usar BillingRules:
    /// Atrasado quando alguma fatura sem pagamento venceu antes de hoje;
    /// Em_Aberto quando não há atraso e alguma fatura sem pagamento (vence hoje ou depois)
    /// vence no mês de hoje ou antes; Em_Dia nos demais casos.
    /// </summary>
    private static ClientFinancialSituation Reference(Scenario scenario)
    {
        var today = scenario.Today;
        var todayMonthIndex = today.Year * 12 + today.Month;

        var unpaid = scenario.Invoices.Where(i => i.PaidAt is null).ToList();
        if (unpaid.Any(i => i.DueDate.DayNumber < today.DayNumber))
            return ClientFinancialSituation.Atrasado;

        var openUntilThisMonth = unpaid.Any(i =>
            i.DueDate.DayNumber >= today.DayNumber && i.DueDate.Year * 12 + i.DueDate.Month <= todayMonthIndex);

        return openUntilThisMonth ? ClientFinancialSituation.EmAberto : ClientFinancialSituation.EmDia;
    }

    private static ClientInvoice ToEntity(InvoiceSpec spec) => new()
    {
        ClientId = Guid.NewGuid(),
        Year = spec.DueDate.Year,
        Month = spec.DueDate.Month,
        Amount = 100m,
        DueDate = spec.DueDate,
        PaidAt = spec.PaidAt,
        PaidAmount = spec.PaidAt.HasValue ? 100m : null,
        PaymentMethod = spec.PaidAt.HasValue ? "Pix" : null
    };

    // Property 6: Situação financeira igual ao modelo de referência
    // **Validates: Requirements 5.9**
    [Property(MaxTest = 200)]
    public Property Property6_SituacaoFinanceiraIgualAoModeloDeReferencia()
    {
        return Prop.ForAll(Arb.From(ScenarioGen), scenario =>
        {
            var expected = Reference(scenario);
            var actual = BillingRules.ClientSituation(scenario.Invoices.Select(ToEntity).ToList(), scenario.Today);
            return (actual == expected).Label($"esperado {expected}, obtido {actual}");
        });
    }
}
