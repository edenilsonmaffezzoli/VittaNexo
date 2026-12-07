namespace VittaNexo.Application.DTOs;

/// <summary>Horário liberado da grade semanal, com a ocupação futura (para avisar o administrador).</summary>
public class AvailableSlotDto
{
    public Guid Id { get; set; }
    public DayOfWeek DayOfWeek { get; set; }
    public TimeSpan StartTime { get; set; }
    public TimeSpan EndTime { get; set; }

    /// <summary>Lotação própria do horário; nulo quando usa a padrão.</summary>
    public int? Capacity { get; set; }

    /// <summary>Lotação que vale de fato: a própria, ou a padrão.</summary>
    public int EffectiveCapacity { get; set; }

    /// <summary>Aulas marcadas neste horário de hoje em diante.</summary>
    public int FutureBookings { get; set; }

    /// <summary>Maior número de alunos em um mesmo dia neste horário, de hoje em diante.</summary>
    public int MaxOccupancy { get; set; }

    /// <summary>Dias futuros em que a ocupação passa da lotação que vale hoje.</summary>
    public int OverCapacityDays { get; set; }
}

public class AvailableSlotGridDto
{
    public int DefaultCapacity { get; set; }
    public List<AvailableSlotDto> Slots { get; set; } = new();
}

public class SaveAvailableSlotRequest
{
    public DayOfWeek DayOfWeek { get; set; }
    public TimeSpan StartTime { get; set; }
    public TimeSpan EndTime { get; set; }

    /// <summary>Vazio: usa a lotação padrão.</summary>
    public int? Capacity { get; set; }
}

public class DefaultCapacityRequest
{
    public int DefaultCapacity { get; set; }
}

/// <summary>Horário liberado de uma data, como o aluno vê ao agendar.</summary>
public class DaySlotDto
{
    public Guid Id { get; set; }
    public TimeSpan StartTime { get; set; }
    public TimeSpan EndTime { get; set; }
    public int Capacity { get; set; }
    public int Booked { get; set; }
    public int Remaining { get; set; }
    public bool IsPast { get; set; }
    public bool IsBlocked { get; set; }
    public bool BookedByMe { get; set; }

    /// <summary>Pode ser escolhido para um novo agendamento.</summary>
    public bool Available { get; set; }
}
