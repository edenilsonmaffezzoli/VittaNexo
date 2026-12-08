namespace VittaNexo.Domain.Entities;

/// <summary>
/// Série de agendamentos recorrentes.
/// </summary>
public class SchedulingSeries : ITenantOwned
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ClientId { get; set; }
    public Guid StudentId { get; set; }

    /// <summary>Atividade de todas as ocorrências da série (obrigatória).</summary>
    public Guid ActivityId { get; set; }

    public DayOfWeek DayOfWeek { get; set; }
    public TimeSpan StartTime { get; set; }
    public TimeSpan EndTime { get; set; }
    public int DurationInMinutes { get; set; } = 60;
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }

    // Relacionamentos
    public Student? Student { get; set; }
    public Activity? Activity { get; set; }
    public ICollection<Scheduling> Occurrences { get; set; } = new List<Scheduling>();
}