using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;
using VittaNexo.Application.Services;
using VittaNexo.Domain.Entities;

namespace VittaNexo.Tests.Unit;

/// <summary>
/// Teste de propriedade da situação da Mensalidade_da_Plataforma calculada por
/// <see cref="BillingRules.InvoiceStatus(DateOnly?, DateOnly, DateOnly)"/>,
/// comparada com um modelo de referência escrito direto a partir do Requisito 5.4.
/// </summary>
public class BillingRulesInvoiceStatusPropertyTests
{
    // Intervalo amplo de datas: 01/01/2000 a 31/12/2100
    private static readonly int MinDay = new DateOnly(2000, 1, 1).DayNumber;
    private static readonly int MaxDay = new DateOnly(2100, 12, 31).DayNumber;

    public sealed record Scenario(DateOnly Today, DateOnly DueDate, DateOnly? PaidAt)
    {
        public override string ToString() =>
            $"hoje={Today:yyyy-MM-dd}; vencimento={DueDate:yyyy-MM-dd}; " +
            $"pagamento={(PaidAt.HasValue ? PaidAt.Value.ToString("yyyy-MM-dd") : "nenhum")}";
    }

    private static Gen<DateOnly> AnyDate =>
        Gen.Choose(MinDay, MaxDay).Select(DateOnly.FromDayNumber);

    // Data deslocada de uma referência, limitada ao intervalo amplo
    private static DateOnly Shift(DateOnly reference, int days) =>
        DateOnly.FromDayNumber(Math.Clamp(reference.DayNumber + days, MinDay, MaxDay));

    // Vencimento com viés para a fronteira: igual a hoje, vizinhos (±1 a ±3 dias),
    // deslocamentos de até um ano e datas independentes
    private static Gen<DateOnly> DueDateNear(DateOnly today) =>
        Gen.Choose(0, 9).SelectMany(kind => kind switch
        {
            0 or 1 or 2 => Gen.Constant(today),
            3 or 4 or 5 => Gen.Choose(-3, 3).Select(d => Shift(today, d)),
            6 or 7 => Gen.Choose(-366, 366).Select(d => Shift(today, d)),
            _ => AnyDate
        });

    // Pagamento ausente em metade dos casos; quando presente, perto do vencimento,
    // perto de hoje ou em qualquer data (inclusive futura)
    private static Gen<DateOnly?> PaidAtNear(DateOnly today, DateOnly dueDate) =>
        Gen.Choose(0, 7).SelectMany(kind => kind switch
        {
            0 or 1 or 2 or 3 => Gen.Constant<DateOnly?>(null),
            4 => Gen.Choose(-3, 3).Select(d => (DateOnly?)Shift(dueDate, d)),
            5 => Gen.Choose(-3, 3).Select(d => (DateOnly?)Shift(today, d)),
            _ => AnyDate.Select(d => (DateOnly?)d)
        });

    private static readonly Gen<Scenario> ScenarioGen =
        from today in AnyDate
        from dueDate in DueDateNear(today)
        from paidAt in PaidAtNear(today, dueDate)
        select new Scenario(today, dueDate, paidAt);

    // Modelo de referência do Requisito 5.4
    private static ClientInvoiceStatus Expected(Scenario s)
    {
        if (s.PaidAt is not null)
            return ClientInvoiceStatus.Paga;
        if (s.DueDate.DayNumber < s.Today.DayNumber)
            return ClientInvoiceStatus.Atrasada;
        return ClientInvoiceStatus.EmAberto;
    }

    private static bool Check(Scenario s)
    {
        var expected = Expected(s);

        // Sobrecarga com as datas
        var byDates = BillingRules.InvoiceStatus(s.PaidAt, s.DueDate, s.Today);

        // Sobrecarga com a fatura; os demais campos não podem influenciar a situação
        var invoice = new ClientInvoice
        {
            ClientId = Guid.NewGuid(),
            Year = s.DueDate.Year,
            Month = s.DueDate.Month,
            Amount = 150m,
            DueDate = s.DueDate,
            PaidAt = s.PaidAt,
            PaidAmount = s.PaidAt is null ? null : 150m,
            PaymentMethod = s.PaidAt is null ? null : "Pix"
        };
        var byInvoice = BillingRules.InvoiceStatus(invoice, s.Today);

        return byDates == expected && byInvoice == expected;
    }

    // Property 4: Situação da mensalidade igual ao modelo de referência
    // **Validates: Requirements 5.4**
    [Property(MaxTest = 200)]
    public Property Property4_SituacaoDaMensalidadeIgualAoModeloDeReferencia()
    {
        return Prop.ForAll(Arb.From(ScenarioGen), Check);
    }
}
