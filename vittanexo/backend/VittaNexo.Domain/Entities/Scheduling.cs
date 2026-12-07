namespace VittaNexo.Domain.Entities;

/// <summary>
/// Agendamento de aula.
/// </summary>
public class Scheduling : ITenantOwned
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ClientId { get; set; }
    public Guid StudentId { get; set; }
    public DateTime ScheduledDate { get; set; }
    public TimeSpan StartTime { get; set; }
    public TimeSpan EndTime { get; set; }
    public SchedulingStatus Status { get; set; } = SchedulingStatus.Scheduled;
    public SchedulingType Type { get; set; } = SchedulingType.Single;
    
    // Para agendamentos recorrentes
    public Guid? SeriesId { get; set; }
    public int? OccurrenceNumber { get; set; }
    
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }
    public DateTime? CancelledAt { get; set; }
    public string? CancellationReason { get; set; }

    // Relacionamentos
    public Student? Student { get; set; }
}

public enum SchedulingStatus
{
    Scheduled = 1,
    Completed = 2,
    Cancelled = 3,
    Transferred = 4
}

public enum SchedulingType
{
    Single = 1,
    Recurring = 2
}