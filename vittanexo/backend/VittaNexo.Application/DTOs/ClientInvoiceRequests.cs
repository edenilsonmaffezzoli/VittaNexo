namespace VittaNexo.Application.DTOs;

/// <summary>Pagamento de uma mensalidade da plataforma, registrado manualmente pelo ADM.</summary>
public class RegisterClientInvoicePaymentRequest
{
    /// <summary>Data do pagamento; não pode ser posterior à Data_Atual.</summary>
    public DateOnly? PaidAt { get; set; }

    /// <summary>Valor pago; maior que zero.</summary>
    public decimal PaidAmount { get; set; }

    /// <summary>Forma de pagamento (obrigatória, até 50 caracteres).</summary>
    public string PaymentMethod { get; set; } = string.Empty;

    /// <summary>Observação opcional (até 500 caracteres).</summary>
    public string? Observation { get; set; }
}

/// <summary>Resultado da geração idempotente das mensalidades do mês.</summary>
public class EnsureInvoicesResultDto
{
    public int Year { get; set; }
    public int Month { get; set; }

    /// <summary>Quantidade de mensalidades criadas nesta chamada (zero quando já existiam).</summary>
    public int Created { get; set; }
}
