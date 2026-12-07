namespace VittaNexo.Application.DTOs;

public class SchedulingDto
{
    public Guid Id { get; set; }
    public Guid StudentId { get; set; }
    public string StudentName { get; set; } = string.Empty;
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
    public DateTime ScheduledDate { get; set; }
    public TimeSpan StartTime { get; set; }
    public int DurationInMinutes { get; set; } = 60;
}

public class RecurringSchedulingRequest
{
    public Guid StudentId { get; set; }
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
    public DayOfWeek DayOfWeek { get; set; }
    public TimeSpan StartTime { get; set; }
    public TimeSpan EndTime { get; set; }
    public string? Reason { get; set; }
    public bool IsActive { get; set; }
}

public class CreateTimeBlockRequest
{
    public DayOfWeek DayOfWeek { get; set; }
    public TimeSpan StartTime { get; set; }
    public TimeSpan EndTime { get; set; }
    public string? Reason { get; set; }
}