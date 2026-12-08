namespace VittaNexo.Application.DTOs;

/// <summary>Horário liberado da grade semanal, com a ocupação futura (para avisar o administrador).</summary>
public class AvailableSlotDto
{
    public Guid Id { get; set; }
    public Guid ActivityId { get; set; }
    public DayOfWeek DayOfWeek { get; set; }
    public TimeSpan StartTime { get; set; }
    public TimeSpan EndTime { get; set; }

    /// <summary>Lotação própria do horário; nulo quando usa a padrão da Atividade.</summary>
    public int? Capacity { get; set; }

    /// <summary>Lotação que vale de fato (Lotação_do_Horário): a própria, ou a padrão da Atividade.</summary>
    public int EffectiveCapacity { get; set; }

    /// <summary>Responsável próprio do horário; nulo quando usa o padrão da Atividade.</summary>
    public Guid? ProfessionalId { get; set; }

    /// <summary>Responsável que vale de fato: o próprio, ou o padrão da Atividade. Nulo: "A definir".</summary>
    public Guid? EffectiveProfessionalId { get; set; }

    /// <summary>Nome do Responsável efetivo; nulo quando não há ("A definir" fica a cargo da tela).</summary>
    public string? ProfessionalName { get; set; }

    /// <summary>Aulas da Atividade marcadas neste horário de hoje em diante.</summary>
    public int FutureBookings { get; set; }

    /// <summary>Maior número de alunos da Atividade em um mesmo dia neste horário, de hoje em diante.</summary>
    public int MaxOccupancy { get; set; }

    /// <summary>Dias futuros em que a ocupação da Atividade passa da lotação que vale hoje.</summary>
    public int OverCapacityDays { get; set; }
}

/// <summary>Atividade da grade, com os padrões usados pelos Horários sem valor próprio.</summary>
public class GridActivityDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public int DefaultDurationMinutes { get; set; }
    public int DefaultCapacity { get; set; }
    public Guid? DefaultProfessionalId { get; set; }
    public string? DefaultProfessionalName { get; set; }
    public bool IsActive { get; set; }
}

/// <summary>Grade semanal de uma Atividade.</summary>
public class AvailableSlotGridDto
{
    public GridActivityDto Activity { get; set; } = new();
    public List<AvailableSlotDto> Slots { get; set; } = new();
}

public class SaveAvailableSlotRequest
{
    /// <summary>Atividade do horário. Obrigatória na criação; na edição não pode mudar.</summary>
    public Guid ActivityId { get; set; }

    public DayOfWeek DayOfWeek { get; set; }
    public TimeSpan StartTime { get; set; }
    public TimeSpan EndTime { get; set; }

    /// <summary>Vazio: usa a lotação padrão da Atividade.</summary>
    public int? Capacity { get; set; }

    /// <summary>Responsável próprio. Vazio: usa o Responsável padrão da Atividade.</summary>
    public Guid? ProfessionalId { get; set; }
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

    /// <summary>Responsável efetivo do horário; nulo: "A definir".</summary>
    public Guid? ProfessionalId { get; set; }

    public string? ProfessionalName { get; set; }
}
