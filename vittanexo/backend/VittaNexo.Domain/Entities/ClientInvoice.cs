namespace VittaNexo.Domain.Entities;

/// <summary>
/// Mensalidade da plataforma: cobrança mensal de um Cliente pelo uso do VittaNexo.
/// Há no máximo uma por Cliente, ano e mês. A situação (paga, em aberto, atrasada)
/// não é gravada: é calculada a cada consulta a partir do pagamento e do vencimento.
/// </summary>
public class ClientInvoice
{
    public const int PaymentMethodMaxLength = 50;
    public const int ObservationMaxLength = 500;

    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ClientId { get; set; }
    public int Year { get; set; }
    public int Month { get; set; }

    /// <summary>Valor do plano vigente quando a mensalidade foi gerada.</summary>
    public decimal Amount { get; set; }

    public DateOnly DueDate { get; set; }

    // Pagamento registrado manualmente pelo ADM (nulos enquanto não pago)
    public DateOnly? PaidAt { get; set; }
    public decimal? PaidAmount { get; set; }
    public string? PaymentMethod { get; set; }
    public string? Observation { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }

    // Relacionamentos
    public Client? Client { get; set; }
}
