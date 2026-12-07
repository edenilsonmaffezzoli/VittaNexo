namespace VittaNexo.Domain.Entities;

/// <summary>
/// Horário liberado na grade semanal da agenda. Vale para todas as semanas até ser alterado.
/// Só é possível agendar aula em um horário liberado.
/// </summary>
public class AvailableSlot : ITenantOwned
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ClientId { get; set; }
    public DayOfWeek DayOfWeek { get; set; }
    public TimeSpan StartTime { get; set; }
    public TimeSpan EndTime { get; set; }

    /// <summary>
    /// Lotação máxima deste horário. Nulo: vale a lotação padrão
    /// do Cliente (<see cref="Client.DefaultSlotCapacity"/>). Quando preenchida, tem prioridade sobre a padrão.
    /// </summary>
    public int? Capacity { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }
}
