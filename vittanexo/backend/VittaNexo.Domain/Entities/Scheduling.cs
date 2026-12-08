namespace VittaNexo.Domain.Entities;

/// <summary>
/// Agendamento de aula.
/// </summary>
public class Scheduling : ITenantOwned
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ClientId { get; set; }
    public Guid StudentId { get; set; }

    /// <summary>Atividade da aula (obrigatória).</summary>
    public Guid ActivityId { get; set; }

    /// <summary>
    /// Responsável gravado na reserva: o do Horário naquele momento. Uma troca de Responsável
    /// atualiza só as Aulas_Futuras. Nulo: "A definir".
    /// </summary>
    public Guid? ProfessionalId { get; set; }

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
    public Activity? Activity { get; set; }
    public Professional? Professional { get; set; }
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