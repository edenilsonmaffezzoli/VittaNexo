namespace VittaNexo.Domain.Entities;

/// <summary>
/// Bloqueio de horário.
/// </summary>
public class TimeBlock : ITenantOwned
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ClientId { get; set; }

    /// <summary>Atividade bloqueada. Nulo: o Bloqueio vale para o estúdio inteiro (todas as Atividades).</summary>
    public Guid? ActivityId { get; set; }

    public DayOfWeek DayOfWeek { get; set; }
    public TimeSpan StartTime { get; set; }
    public TimeSpan EndTime { get; set; }
    public string? Reason { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }

    // Relacionamentos
    public Activity? Activity { get; set; }
}