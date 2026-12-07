using VittaNexo.Application.Services;
using VittaNexo.Domain.Entities;

namespace VittaNexo.Application.DTOs;

/// <summary>
/// Mensalidade da plataforma de um Cliente, com a situação calculada na leitura.
/// Compartilhado entre a conta do Cliente (/api/client/me) e as telas do ADM.
/// </summary>
public class ClientInvoiceDto
{
    public Guid Id { get; set; }
    public Guid ClientId { get; set; }
    public int Year { get; set; }
    public int Month { get; set; }
    public decimal Amount { get; set; }
    public DateOnly DueDate { get; set; }

    /// <summary>"Paga", "EmAberto" ou "Atrasada" (nome de <see cref="ClientInvoiceStatus"/>).</summary>
    public string Status { get; set; } = string.Empty;

    public DateOnly? PaidAt { get; set; }
    public decimal? PaidAmount { get; set; }
    public string? PaymentMethod { get; set; }
    public string? Observation { get; set; }

    /// <summary>Dias desde o vencimento; zero quando paga ou ainda não vencida.</summary>
    public int DaysOverdue { get; set; }

    /// <summary>Monta o DTO calculando a situação e os dias de atraso para a Data_Atual informada.</summary>
    public static ClientInvoiceDto From(ClientInvoice invoice, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(invoice);

        var status = BillingRules.InvoiceStatus(invoice, today);
        return new ClientInvoiceDto
        {
            Id = invoice.Id,
            ClientId = invoice.ClientId,
            Year = invoice.Year,
            Month = invoice.Month,
            Amount = invoice.Amount,
            DueDate = invoice.DueDate,
            Status = status.ToString(),
            PaidAt = invoice.PaidAt,
            PaidAmount = invoice.PaidAmount,
            PaymentMethod = invoice.PaymentMethod,
            Observation = invoice.Observation,
            DaysOverdue = status == ClientInvoiceStatus.Atrasada
                ? BillingRules.DaysOverdue(invoice.DueDate, today)
                : 0
        };
    }
}

/// <summary>Conta do próprio Cliente: situação com o VittaNexo e uso do limite de alunos.</summary>
public class ClientAccountDto
{
    public string TradeName { get; set; } = string.Empty;

    /// <summary>"EmDia", "EmAberto" ou "Atrasado" (nome de <see cref="ClientFinancialSituation"/>).</summary>
    public string Situation { get; set; } = string.Empty;

    public int ActiveStudents { get; set; }
    public int MaxStudents { get; set; }

    /// <summary>Somente as mensalidades Em aberto e Atrasadas, da mais antiga para a mais recente.</summary>
    public List<ClientInvoiceDto> Invoices { get; set; } = new();
}
