namespace VittaNexo.Application.DTOs;

public class SchedulingDto
{
    public Guid Id { get; set; }
    public Guid StudentId { get; set; }
    public string StudentName { get; set; } = string.Empty;

    /// <summary>Atividade da aula (9.1).</summary>
    public Guid ActivityId { get; set; }

    public string ActivityName { get; set; } = string.Empty;

    /// <summary>Responsável gravado na aula (9.1). Nulo: "A definir".</summary>
    public Guid? ProfessionalId { get; set; }

    public string? ProfessionalName { get; set; }
    public DateTime ScheduledDate { get; set; }
    public TimeSpan StartTime { get; set; }
    public TimeSpan EndTime { get; set; }
    public string Status { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
    public Guid? SeriesId { get; set; }
    public int? OccurrenceNumber { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class CreateSchedulingRequest
{
    public Guid StudentId { get; set; }

    /// <summary>Atividade do agendamento (obrigatória).</summary>
    public Guid ActivityId { get; set; }

    public DateTime ScheduledDate { get; set; }
    public TimeSpan StartTime { get; set; }
    public int DurationInMinutes { get; set; } = 60;
}

public class RecurringSchedulingRequest
{
    public Guid StudentId { get; set; }

    /// <summary>Atividade de todas as ocorrências (obrigatória).</summary>
    public Guid ActivityId { get; set; }

    public DayOfWeek DayOfWeek { get; set; }
    public TimeSpan StartTime { get; set; }
    public int DurationInMinutes { get; set; } = 60;
    public DateTime StartDate { get; set; }
    public int NumberOfWeeks { get; set; } = 4;
}

public class TransferSchedulingRequest
{
    public Guid SchedulingId { get; set; }
    public DateTime NewDate { get; set; }
    public TimeSpan NewStartTime { get; set; }
}

public class CancelSchedulingRequest
{
    public Guid SchedulingId { get; set; }
    public string? Reason { get; set; }
}

public class TimeBlockDto
{
    public Guid Id { get; set; }

    /// <summary>Atividade bloqueada; nulo: o Bloqueio vale para o estúdio inteiro.</summary>
    public Guid? ActivityId { get; set; }

    public string? ActivityName { get; set; }
    public DayOfWeek DayOfWeek { get; set; }
    public TimeSpan StartTime { get; set; }
    public TimeSpan EndTime { get; set; }
    public string? Reason { get; set; }
    public bool IsActive { get; set; }
}

public class CreateTimeBlockRequest
{
    /// <summary>Vazio: o Bloqueio vale para todas as Atividades do estúdio (6.1).</summary>
    public Guid? ActivityId { get; set; }

    public DayOfWeek DayOfWeek { get; set; }
    public TimeSpan StartTime { get; set; }
    public TimeSpan EndTime { get; set; }
    public string? Reason { get; set; }
}