namespace VittaNexo.Domain.Entities;

/// <summary>
/// Horário liberado na grade semanal da agenda. Vale para todas as semanas até ser alterado.
/// Só é possível agendar aula em um horário liberado.
/// </summary>
public class AvailableSlot : ITenantOwned
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ClientId { get; set; }

    /// <summary>Atividade a que o Horário pertence (obrigatória).</summary>
    public Guid ActivityId { get; set; }

    public DayOfWeek DayOfWeek { get; set; }
    public TimeSpan StartTime { get; set; }
    public TimeSpan EndTime { get; set; }

    /// <summary>
    /// Lotação máxima deste horário. Nulo: vale a lotação padrão
    /// da Atividade (<see cref="Activity.DefaultCapacity"/>). Quando preenchida, tem prioridade sobre a padrão.
    /// </summary>
    public int? Capacity { get; set; }

    /// <summary>
    /// Responsável próprio do Horário. Nulo: vale o Responsável_Padrão da Atividade
    /// (<see cref="Activity.DefaultProfessionalId"/>).
    /// </summary>
    public Guid? ProfessionalId { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }

    // Relacionamentos
    public Activity? Activity { get; set; }
    public Professional? Professional { get; set; }
}
