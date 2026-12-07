using VittaNexo.Domain.Entities;

namespace VittaNexo.Application.Services;

/// <summary>Situação de uma Mensalidade_da_Plataforma, calculada a cada consulta.</summary>
public enum ClientInvoiceStatus
{
    EmAberto = 1,
    Atrasada = 2,
    Paga = 3
}

/// <summary>Situação financeira de um Cliente com o VittaNexo.</summary>
public enum ClientFinancialSituation
{
    EmDia = 1,
    EmAberto = 2,
    Atrasado = 3
}

/// <summary>
/// Regras de cobrança da mensalidade da plataforma. Funções puras: a Data_Atual
/// (hoje no fuso America/Sao_Paulo) é sempre recebida como parâmetro.
/// </summary>
public static class BillingRules
{
    public const int MinDueDay = 1;
    public const int MaxDueDay = 28;

    /// <summary>Data_Atual: data de hoje em America/Sao_Paulo a partir do relógio informado.</summary>
    public static DateOnly Today(TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(timeProvider);
        return DateOnly.FromDateTime(WeekCalendar.Today(timeProvider.GetUtcNow().UtcDateTime));
    }

    /// <summary>Vencimento da mensalidade: o Dia_de_Vencimento (1 a 28) do ano e mês informados.</summary>
    public static DateOnly DueDate(int year, int month, int dueDay)
    {
        if (month is < 1 or > 12)
            throw new ArgumentOutOfRangeException(nameof(month), month, "O mês deve estar entre 1 e 12");
        if (dueDay is < MinDueDay or > MaxDueDay)
            throw new ArgumentOutOfRangeException(nameof(dueDay), dueDay, "O dia de vencimento deve estar entre 1 e 28");

        return new DateOnly(year, month, dueDay);
    }

    /// <summary>
    /// Paga quando há pagamento registrado; Atrasada quando não há pagamento e o vencimento
    /// é anterior a hoje; Em aberto nos demais casos.
    /// </summary>
    public static ClientInvoiceStatus InvoiceStatus(DateOnly? paidAt, DateOnly dueDate, DateOnly today)
    {
        if (paidAt.HasValue)
            return ClientInvoiceStatus.Paga;

        return dueDate < today ? ClientInvoiceStatus.Atrasada : ClientInvoiceStatus.EmAberto;
    }

    /// <summary>Situação de uma fatura a partir do pagamento e do vencimento gravados.</summary>
    public static ClientInvoiceStatus InvoiceStatus(ClientInvoice invoice, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(invoice);
        return InvoiceStatus(invoice.PaidAt, invoice.DueDate, today);
    }

    /// <summary>
    /// Atrasado quando alguma fatura está Atrasada; Em aberto quando não há atraso e alguma
    /// fatura Em aberto vence no mês de hoje ou antes; Em dia nos demais casos.
    /// </summary>
    public static ClientFinancialSituation ClientSituation(IEnumerable<ClientInvoice> invoices, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(invoices);

        var hasOpenUntilThisMonth = false;
        foreach (var invoice in invoices)
        {
            var status = InvoiceStatus(invoice, today);
            if (status == ClientInvoiceStatus.Atrasada)
                return ClientFinancialSituation.Atrasado;

            if (status == ClientInvoiceStatus.EmAberto && IsSameMonthOrEarlier(invoice.DueDate, today))
                hasOpenUntilThisMonth = true;
        }

        return hasOpenUntilThisMonth ? ClientFinancialSituation.EmAberto : ClientFinancialSituation.EmDia;
    }

    /// <summary>Dias corridos desde o vencimento até hoje; zero quando ainda não venceu.</summary>
    public static int DaysOverdue(DateOnly dueDate, DateOnly today) =>
        Math.Max(0, today.DayNumber - dueDate.DayNumber);

    private static bool IsSameMonthOrEarlier(DateOnly date, DateOnly today) =>
        date.Year < today.Year || (date.Year == today.Year && date.Month <= today.Month);
}
