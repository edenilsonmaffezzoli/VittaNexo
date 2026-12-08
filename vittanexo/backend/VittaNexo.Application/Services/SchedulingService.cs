using VittaNexo.Application.DTOs;
using VittaNexo.Application.Interfaces;
using VittaNexo.Domain.Entities;

namespace VittaNexo.Application.Services;

public interface ISchedulingService
{
    Task<IEnumerable<SchedulingDto>> GetByStudentAsync(Guid studentId, DateTime? startDate = null, DateTime? endDate = null);

    /// <summary>Agenda geral do Cliente, com filtros opcionais de Atividade e de Profissional (9.4).</summary>
    Task<IEnumerable<SchedulingDto>> GetAllAsync(
        DateTime? startDate = null,
        DateTime? endDate = null,
        Guid? studentId = null,
        Guid? activityId = null,
        Guid? professionalId = null);

    Task<SchedulingDto?> GetByIdAsync(Guid id);
    Task<SchedulingDto> CreateAsync(CreateSchedulingRequest request);
    Task<RecurringSchedulingResult> CreateRecurringAsync(RecurringSchedulingRequest request);
    Task<SchedulingDto?> TransferAsync(TransferSchedulingRequest request);
    Task<bool> CancelAsync(Guid schedulingId, string? reason = null);
    Task<bool> CanStudentScheduleAsync(Guid studentId);
    Task<bool> IsTimeBlockedAsync(DayOfWeek dayOfWeek, TimeSpan startTime, TimeSpan endTime, Guid activityId);
}

public class RecurringSchedulingResult
{
    public bool Success { get; set; }
    public List<SchedulingDto> CreatedSchedulings { get; set; } = new();
    public List<FailedOccurrenceDto> FailedOccurrences { get; set; } = new();
    public string? Message { get; set; }
}

public class FailedOccurrenceDto
{
    public DateTime Date { get; set; }
    public string Reason { get; set; } = string.Empty;
}

/// <summary>
/// Agendamentos por Atividade (Requisitos 7 e 8). Ordem das validações da reserva:
/// 1) Atividade ativa; 2) Horário da Atividade; 3) Bloqueio; 4) pendência financeira;
/// 5) Matrícula e limite semanal da Matrícula (só o Aluno); 6) sobreposição do Aluno em qualquer
/// Atividade; 7) lotação da Atividade (só o Aluno). O estúdio (Cliente) dispensa 4, 5 e 7 (7.9).
/// </summary>
public class SchedulingService : ISchedulingService
{
    public const string StudentNotFoundMessage = "Aluno não encontrado";
    public const string ActivityNotFoundMessage = "Atividade não encontrada";
    public const string InactiveActivityMessage = "Esta atividade está inativa";
    public const string SlotNotReleasedMessage = "Este horário não está liberado na agenda";
    public const string BlockedMessage = "Horário está bloqueado";
    public const string NewSlotBlockedMessage = "Novo horário está bloqueado";
    public const string PendingPaymentMessage = "Aluno está com acesso bloqueado devido a pendências";
    public const string NotEnrolledMessage = "Você não está matriculado nesta atividade";
    public const string StudentOverlapMessage = "O aluno já tem aula neste horário";
    public const string SlotFullMessage = "Horário lotado";

    private readonly ISchedulingRepository _schedulingRepository;
    private readonly ISchedulingSeriesRepository _seriesRepository;
    private readonly IStudentRepository _studentRepository;
    private readonly ITimeBlockRepository _timeBlockRepository;
    private readonly IAvailableSlotRepository _slotRepository;
    private readonly IActivityRepository _activityRepository;
    private readonly IClientRepository _clientRepository;
    private readonly ITenantContext _tenant;
    private readonly IMonthlyPaymentRepository _paymentRepository;
    private readonly IAuditLogRepository _auditLogRepository;
    private readonly Guid _currentUserId;
    private readonly string _currentUsername;
    private readonly string _currentUserRole;

    /// <summary>Perfil do estúdio, liberado das regras do Aluno (Matrícula, limite semanal, lotação e pendências).</summary>
    private const string StudioRole = "Client";

    public SchedulingService(
        ISchedulingRepository schedulingRepository,
        ISchedulingSeriesRepository seriesRepository,
        IStudentRepository studentRepository,
        ITimeBlockRepository timeBlockRepository,
        IAvailableSlotRepository slotRepository,
        IActivityRepository activityRepository,
        IClientRepository clientRepository,
        ITenantContext tenant,
        IMonthlyPaymentRepository paymentRepository,
        IAuditLogRepository auditLogRepository,
        Guid currentUserId,
        string currentUsername,
        string currentUserRole)
    {
        _schedulingRepository = schedulingRepository;
        _seriesRepository = seriesRepository;
        _studentRepository = studentRepository;
        _timeBlockRepository = timeBlockRepository;
        _slotRepository = slotRepository;
        _activityRepository = activityRepository;
        _clientRepository = clientRepository;
        _tenant = tenant;
        _paymentRepository = paymentRepository;
        _auditLogRepository = auditLogRepository;
        _currentUserId = currentUserId;
        _currentUsername = currentUsername;
        _currentUserRole = currentUserRole;
    }

    private bool IsStudio => _currentUserRole == StudioRole;

    /// <summary>"Limite semanal de {Atividade} ({N} aulas) atingido", com "aula" no singular quando N = 1 (7.5).</summary>
    public static string WeeklyLimitMessage(string activityName, int weeklyFrequency) =>
        $"Limite semanal de {activityName} ({weeklyFrequency} {(weeklyFrequency == 1 ? "aula" : "aulas")}) atingido";

    public async Task<IEnumerable<SchedulingDto>> GetByStudentAsync(Guid studentId, DateTime? startDate = null, DateTime? endDate = null)
    {
        var schedulings = await _schedulingRepository.GetByStudentIdAsync(studentId, startDate, endDate);
        return await MapToDtoList(schedulings);
    }

    public async Task<IEnumerable<SchedulingDto>> GetAllAsync(
        DateTime? startDate = null,
        DateTime? endDate = null,
        Guid? studentId = null,
        Guid? activityId = null,
        Guid? professionalId = null)
    {
        var schedulings = await _schedulingRepository.GetAllAsync(startDate, endDate, studentId, activityId, professionalId);
        return await MapToDtoList(schedulings);
    }

    public async Task<SchedulingDto?> GetByIdAsync(Guid id)
    {
        var scheduling = await _schedulingRepository.GetByIdAsync(id);
        if (scheduling == null) return null;
        return await MapToDto(scheduling);
    }

    public async Task<SchedulingDto> CreateAsync(CreateSchedulingRequest request)
    {
        var student = await _studentRepository.GetByIdAsync(request.StudentId)
            ?? throw new InvalidOperationException(StudentNotFoundMessage);

        // 1) Atividade ativa do Cliente (1.9)
        var activity = await RequireActiveActivityAsync(request.ActivityId);

        // 2) Horário liberado da Atividade com este dia, início e fim (7.6)
        var endTime = request.StartTime.Add(TimeSpan.FromMinutes(request.DurationInMinutes));
        var slot = await RequireSlotAsync(activity.Id, request.ScheduledDate.DayOfWeek, request.StartTime, endTime);

        // 3) Bloqueio do estúdio inteiro ou da Atividade (6.4)
        if (await _timeBlockRepository.IsTimeBlockedAsync(request.ScheduledDate.DayOfWeek, request.StartTime, endTime, activity.Id))
            throw new InvalidOperationException(BlockedMessage);

        // 4) Pendência financeira (o estúdio nunca é bloqueado)
        if (!await CanStudentScheduleAsync(request.StudentId))
            throw new InvalidOperationException(PendingPaymentMessage);

        // 5) Matrícula e limite semanal da Matrícula, só para o Aluno (7.4, 7.5, 7.9)
        if (!IsStudio)
        {
            var enrollment = RequireEnrollment(student, activity.Id);
            var reason = await WeeklyLimitReasonAsync(student.Id, activity, enrollment, request.ScheduledDate);
            if (reason != null)
                throw new InvalidOperationException(reason);
        }

        // 6) Sobreposição do Aluno em qualquer Atividade e 7) lotação da Atividade (7.3, 7.7)
        var unavailable = await CheckOccupancyAsync(slot, activity, request.StudentId, request.ScheduledDate, null);
        if (unavailable != null)
            throw new InvalidOperationException(unavailable);

        // A aula grava a Atividade e o Responsável do Horário naquele momento (7.8)
        var professional = EffectiveProfessionalOf(slot, activity);
        var scheduling = new Scheduling
        {
            ActivityId = activity.Id,
            ProfessionalId = ActivityRules.EffectiveProfessional(slot, activity),
            StudentId = request.StudentId,
            ScheduledDate = request.ScheduledDate.Date,
            StartTime = request.StartTime,
            EndTime = endTime,
            Status = SchedulingStatus.Scheduled,
            Type = SchedulingType.Single
        };

        scheduling = await _schedulingRepository.CreateAsync(scheduling);

        // Log de auditoria
        await _auditLogRepository.CreateAsync(new AuditLog
        {
            UserId = _currentUserId,
            Username = _currentUsername,
            Operation = AuditOperations.Create,
            EntityName = nameof(Scheduling),
            EntityId = scheduling.Id,
            NewValue = System.Text.Json.JsonSerializer.Serialize(new
            {
                scheduling.StudentId,
                scheduling.ActivityId,
                scheduling.ProfessionalId,
                scheduling.ScheduledDate,
                StartTime = scheduling.StartTime.ToString(),
                EndTime = scheduling.EndTime.ToString()
            })
        });

        return await MapToDto(scheduling, activity, professional, student);
    }

    public async Task<RecurringSchedulingResult> CreateRecurringAsync(RecurringSchedulingRequest request)
    {
        var result = new RecurringSchedulingResult();

        var student = await _studentRepository.GetByIdAsync(request.StudentId)
            ?? throw new InvalidOperationException(StudentNotFoundMessage);

        // As regras que valem igual para todas as semanas recusam a série inteira (8.1):
        // Atividade ativa, Horário da Atividade na grade, pendência e Matrícula do Aluno.
        var activity = await RequireActiveActivityAsync(request.ActivityId);

        var endTime = request.StartTime.Add(TimeSpan.FromMinutes(request.DurationInMinutes));
        var slot = await RequireSlotAsync(activity.Id, request.DayOfWeek, request.StartTime, endTime);

        if (!await CanStudentScheduleAsync(request.StudentId))
            throw new InvalidOperationException(PendingPaymentMessage);

        var enrollment = IsStudio ? null : RequireEnrollment(student, activity.Id);

        var professional = EffectiveProfessionalOf(slot, activity);
        var professionalId = ActivityRules.EffectiveProfessional(slot, activity);

        // Criar série
        var series = new SchedulingSeries
        {
            ActivityId = activity.Id,
            StudentId = request.StudentId,
            DayOfWeek = request.DayOfWeek,
            StartTime = request.StartTime,
            EndTime = endTime,
            DurationInMinutes = request.DurationInMinutes,
            StartDate = request.StartDate,
            EndDate = request.StartDate.AddDays((request.NumberOfWeeks - 1) * 7)
        };

        series = await _seriesRepository.CreateAsync(series);

        var successCount = 0;
        var failCount = 0;

        // Cada ocorrência passa pelas regras que dependem da data (Requisito 7)
        for (int week = 0; week < request.NumberOfWeeks; week++)
        {
            var currentDate = request.StartDate.AddDays(week * 7);

            // Ajustar para o dia da semana correto
            var daysToAdd = ((int)request.DayOfWeek - (int)currentDate.DayOfWeek + 7) % 7;
            currentDate = currentDate.AddDays(daysToAdd);

            var reason = await OccurrenceRejectionAsync(slot, activity, enrollment, student.Id, currentDate, endTime);
            if (reason != null)
            {
                result.FailedOccurrences.Add(new FailedOccurrenceDto { Date = currentDate, Reason = reason });
                failCount++;
                continue;
            }

            var scheduling = new Scheduling
            {
                ActivityId = activity.Id,
                ProfessionalId = professionalId,
                StudentId = request.StudentId,
                ScheduledDate = currentDate.Date,
                StartTime = request.StartTime,
                EndTime = endTime,
                Status = SchedulingStatus.Scheduled,
                Type = SchedulingType.Recurring,
                SeriesId = series.Id,
                OccurrenceNumber = week + 1
            };

            scheduling = await _schedulingRepository.CreateAsync(scheduling);
            result.CreatedSchedulings.Add(await MapToDto(scheduling, activity, professional, student));
            successCount++;
        }

        // Log de auditoria
        await _auditLogRepository.CreateAsync(new AuditLog
        {
            UserId = _currentUserId,
            Username = _currentUsername,
            Operation = AuditOperations.Create,
            EntityName = nameof(SchedulingSeries),
            EntityId = series.Id,
            NewValue = System.Text.Json.JsonSerializer.Serialize(new
            {
                series.StudentId,
                series.ActivityId,
                ProfessionalId = professionalId,
                series.DayOfWeek,
                series.StartDate,
                series.EndDate,
                SuccessCount = successCount,
                FailedCount = failCount
            })
        });

        result.Success = successCount > 0;
        result.Message = $"Criadas {successCount} aulas, {failCount} falhas";

        return result;
    }

    public async Task<SchedulingDto?> TransferAsync(TransferSchedulingRequest request)
    {
        var scheduling = await _schedulingRepository.GetByIdAsync(request.SchedulingId);
        if (scheduling == null)
            return null;

        // A transferência mantém a Atividade da aula (8.2)
        var activity = scheduling.Activity
            ?? await _activityRepository.GetByIdAsync(scheduling.ActivityId)
            ?? throw new InvalidOperationException(ActivityNotFoundMessage);

        var previousValue = System.Text.Json.JsonSerializer.Serialize(new
        {
            scheduling.ScheduledDate,
            StartTime = scheduling.StartTime.ToString(),
            EndTime = scheduling.EndTime.ToString(),
            scheduling.ProfessionalId
        });

        var newEndTime = request.NewStartTime.Add(scheduling.EndTime - scheduling.StartTime);

        // Horário da mesma Atividade no novo dia e horário (8.2)
        var newSlot = await RequireSlotAsync(activity.Id, request.NewDate.DayOfWeek, request.NewStartTime, newEndTime);

        if (await _timeBlockRepository.IsTimeBlockedAsync(request.NewDate.DayOfWeek, request.NewStartTime, newEndTime, activity.Id))
            throw new InvalidOperationException(NewSlotBlockedMessage);

        if (!await CanStudentScheduleAsync(scheduling.StudentId))
            throw new InvalidOperationException(PendingPaymentMessage);

        // Para outra Semana, o Aluno respeita o limite da Matrícula na nova Semana (8.4)
        var currentWeekStart = GetWeekStart(scheduling.ScheduledDate);
        var newWeekStart = GetWeekStart(request.NewDate);
        if (!IsStudio && currentWeekStart != newWeekStart)
        {
            // A navegação Student do agendamento vem sem as Matrículas: o Aluno é lido com elas
            var student = await _studentRepository.GetByIdAsync(scheduling.StudentId)
                ?? throw new InvalidOperationException(StudentNotFoundMessage);
            var enrollment = RequireEnrollment(student, activity.Id);
            var reason = await WeeklyLimitReasonAsync(student.Id, activity, enrollment, request.NewDate);
            if (reason != null)
                throw new InvalidOperationException(reason);
        }

        var unavailable = await CheckOccupancyAsync(newSlot, activity, scheduling.StudentId, request.NewDate, request.SchedulingId);
        if (unavailable != null)
            throw new InvalidOperationException(unavailable);

        // A aula passa a ter o Responsável do novo Horário (8.3)
        var professional = EffectiveProfessionalOf(newSlot, activity);
        scheduling.ScheduledDate = request.NewDate.Date;
        scheduling.StartTime = request.NewStartTime;
        scheduling.EndTime = newEndTime;
        scheduling.ProfessionalId = ActivityRules.EffectiveProfessional(newSlot, activity);
        scheduling.Status = SchedulingStatus.Transferred;
        scheduling.UpdatedAt = DateTime.UtcNow;

        scheduling = await _schedulingRepository.UpdateAsync(scheduling);

        // Log de auditoria
        await _auditLogRepository.CreateAsync(new AuditLog
        {
            UserId = _currentUserId,
            Username = _currentUsername,
            Operation = AuditOperations.Transfer,
            EntityName = nameof(Scheduling),
            EntityId = scheduling.Id,
            PreviousValue = previousValue,
            NewValue = System.Text.Json.JsonSerializer.Serialize(new
            {
                scheduling.ScheduledDate,
                StartTime = scheduling.StartTime.ToString(),
                EndTime = scheduling.EndTime.ToString(),
                scheduling.ProfessionalId
            })
        });

        return await MapToDto(scheduling, activity, professional);
    }

    public async Task<bool> CancelAsync(Guid schedulingId, string? reason = null)
    {
        var scheduling = await _schedulingRepository.GetByIdAsync(schedulingId);
        if (scheduling == null)
            return false;

        var previousValue = System.Text.Json.JsonSerializer.Serialize(new
        {
            scheduling.Status,
            scheduling.ScheduledDate,
            StartTime = scheduling.StartTime.ToString()
        });

        scheduling.Status = SchedulingStatus.Cancelled;
        scheduling.CancelledAt = DateTime.UtcNow;
        scheduling.CancellationReason = reason;
        scheduling.UpdatedAt = DateTime.UtcNow;

        await _schedulingRepository.UpdateAsync(scheduling);

        // Log de auditoria
        await _auditLogRepository.CreateAsync(new AuditLog
        {
            UserId = _currentUserId,
            Username = _currentUsername,
            Operation = AuditOperations.Cancel,
            EntityName = nameof(Scheduling),
            EntityId = scheduling.Id,
            PreviousValue = previousValue,
            NewValue = System.Text.Json.JsonSerializer.Serialize(new
            {
                scheduling.Status,
                scheduling.CancellationReason
            })
        });

        return true;
    }

    public async Task<bool> CanStudentScheduleAsync(Guid studentId)
    {
        // O estúdio (Cliente) pode sempre agendar
        if (IsStudio)
            return true;

        // Verificar se o aluno está com pendência
        var hasOverdue = await _paymentRepository.HasOverduePaymentsAsync(studentId);
        return !hasOverdue;
    }

    public async Task<bool> IsTimeBlockedAsync(DayOfWeek dayOfWeek, TimeSpan startTime, TimeSpan endTime, Guid activityId)
    {
        return await _timeBlockRepository.IsTimeBlockedAsync(dayOfWeek, startTime, endTime, activityId);
    }

    private static DateTime GetWeekStart(DateTime date) => WeekCalendar.StartOfWeek(date);

    /// <summary>Atividade do Cliente (filtro global) e ativa; de outro Cliente aparece como inexistente.</summary>
    private async Task<Activity> RequireActiveActivityAsync(Guid activityId)
    {
        var activity = await _activityRepository.GetByIdAsync(activityId)
            ?? throw new InvalidOperationException(ActivityNotFoundMessage);
        if (!activity.IsActive)
            throw new InvalidOperationException(InactiveActivityMessage);
        return activity;
    }

    /// <summary>Horário da Atividade com este dia, início e fim; sem ele não há agendamento (7.6).</summary>
    private async Task<AvailableSlot> RequireSlotAsync(Guid activityId, DayOfWeek dayOfWeek, TimeSpan startTime, TimeSpan endTime) =>
        await _slotRepository.FindAsync(activityId, dayOfWeek, startTime, endTime)
            ?? throw new InvalidOperationException(SlotNotReleasedMessage);

    /// <summary>Matrícula do Aluno na Atividade (7.4).</summary>
    private static StudentActivity RequireEnrollment(Student student, Guid activityId) =>
        student.Enrollments.FirstOrDefault(e => e.ActivityId == activityId)
            ?? throw new InvalidOperationException(NotEnrolledMessage);

    /// <summary>
    /// Motivo de recusa por limite semanal, ou nulo: o Aluno já tem na Semana da data, na mesma
    /// Atividade, agendamentos não cancelados em quantidade igual ou maior que a Frequência_Semanal (7.5).
    /// </summary>
    private async Task<string?> WeeklyLimitReasonAsync(Guid studentId, Activity activity, StudentActivity enrollment, DateTime date)
    {
        var used = await _schedulingRepository.GetWeeklyActiveCountAsync(studentId, activity.Id, GetWeekStart(date));
        return used >= enrollment.WeeklyFrequency
            ? WeeklyLimitMessage(activity.Name, enrollment.WeeklyFrequency)
            : null;
    }

    /// <summary>Motivo de recusa de uma ocorrência da série, ou nulo, na ordem das regras da reserva.</summary>
    private async Task<string?> OccurrenceRejectionAsync(
        AvailableSlot slot, Activity activity, StudentActivity? enrollment, Guid studentId, DateTime date, TimeSpan endTime)
    {
        if (await _timeBlockRepository.IsTimeBlockedAsync(date.DayOfWeek, slot.StartTime, endTime, activity.Id))
            return BlockedMessage;

        if (enrollment != null)
        {
            var limit = await WeeklyLimitReasonAsync(studentId, activity, enrollment, date);
            if (limit != null)
                return limit;
        }

        return await CheckOccupancyAsync(slot, activity, studentId, date, null);
    }

    /// <summary>
    /// Motivo para recusar o horário na data, ou nulo se estiver livre: o aluno já tem aula
    /// sobreposta em qualquer Atividade (7.7), ou o horário atingiu a lotação, contada só dentro da
    /// Atividade (7.3). O estúdio (Cliente) pode passar da lotação (7.9).
    /// </summary>
    private async Task<string?> CheckOccupancyAsync(AvailableSlot slot, Activity activity, Guid studentId, DateTime date, Guid? excludeId)
    {
        if (await _schedulingRepository.StudentHasActiveInWindowAsync(studentId, date, slot.StartTime, slot.EndTime, excludeId))
            return StudentOverlapMessage;

        if (IsStudio)
            return null;

        var capacity = ActivityRules.EffectiveCapacity(slot, activity);
        var booked = await _schedulingRepository.CountActiveInWindowAsync(date, slot.StartTime, slot.EndTime, activity.Id, excludeId);
        return booked >= capacity ? SlotFullMessage : null;
    }

    /// <summary>
    /// Profissional Responsável do Horário (o próprio ou o padrão da Atividade), lido das navegações
    /// carregadas pelo repositório de Horários. Nulo quando não há Responsável.
    /// </summary>
    private static Professional? EffectiveProfessionalOf(AvailableSlot slot, Activity activity)
    {
        var professionalId = ActivityRules.EffectiveProfessional(slot, activity);
        if (professionalId is null)
            return null;

        Professional?[] candidates = [slot.Professional, activity.DefaultProfessional, slot.Activity?.DefaultProfessional];
        return candidates.FirstOrDefault(p => p?.Id == professionalId);
    }

    private async Task<List<SchedulingDto>> MapToDtoList(IEnumerable<Scheduling> schedulings)
    {
        var result = new List<SchedulingDto>();
        foreach (var s in schedulings)
        {
            result.Add(await MapToDto(s));
        }
        return result;
    }

    /// <summary>
    /// DTO com a Atividade e o Responsável (9.1). As consultas do repositório já trazem as
    /// navegações; na criação e na transferência elas são passadas explicitamente.
    /// </summary>
    private async Task<SchedulingDto> MapToDto(
        Scheduling scheduling,
        Activity? activity = null,
        Professional? professional = null,
        Student? student = null)
    {
        var studentName = (student ?? scheduling.Student)?.Name
            ?? (await _studentRepository.GetByIdAsync(scheduling.StudentId))?.Name
            ?? "Unknown";

        var activityName = (activity ?? scheduling.Activity)?.Name ?? string.Empty;

        string? professionalName = null;
        if (scheduling.ProfessionalId is Guid professionalId)
        {
            Professional?[] candidates = [professional, scheduling.Professional];
            professionalName = candidates.FirstOrDefault(p => p?.Id == professionalId)?.Name;
        }

        return new SchedulingDto
        {
            Id = scheduling.Id,
            StudentId = scheduling.StudentId,
            StudentName = studentName,
            ActivityId = scheduling.ActivityId,
            ActivityName = activityName,
            ProfessionalId = scheduling.ProfessionalId,
            ProfessionalName = professionalName,
            ScheduledDate = scheduling.ScheduledDate,
            StartTime = scheduling.StartTime,
            EndTime = scheduling.EndTime,
            Status = scheduling.Status.ToString(),
            Type = scheduling.Type.ToString(),
            SeriesId = scheduling.SeriesId,
            OccurrenceNumber = scheduling.OccurrenceNumber,
            CreatedAt = scheduling.CreatedAt
        };
    }
}
