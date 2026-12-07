using VittaNexo.Application.DTOs;
using VittaNexo.Application.Interfaces;
using VittaNexo.Domain.Entities;

namespace VittaNexo.Application.Services;

public interface ISchedulingService
{
    Task<IEnumerable<SchedulingDto>> GetByStudentAsync(Guid studentId, DateTime? startDate = null, DateTime? endDate = null);
    Task<IEnumerable<SchedulingDto>> GetAllAsync(DateTime? startDate = null, DateTime? endDate = null, Guid? studentId = null);
    Task<SchedulingDto?> GetByIdAsync(Guid id);
    Task<SchedulingDto> CreateAsync(CreateSchedulingRequest request);
    Task<RecurringSchedulingResult> CreateRecurringAsync(RecurringSchedulingRequest request);
    Task<SchedulingDto?> TransferAsync(TransferSchedulingRequest request);
    Task<bool> CancelAsync(Guid schedulingId, string? reason = null);
    Task<bool> CanStudentScheduleAsync(Guid studentId);
    Task<bool> IsTimeBlockedAsync(DayOfWeek dayOfWeek, TimeSpan startTime, TimeSpan endTime);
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

public class SchedulingService : ISchedulingService
{
    private readonly ISchedulingRepository _schedulingRepository;
    private readonly ISchedulingSeriesRepository _seriesRepository;
    private readonly IStudentRepository _studentRepository;
    private readonly ITimeBlockRepository _timeBlockRepository;
    private readonly IAvailableSlotRepository _slotRepository;
    private readonly IClientRepository _clientRepository;
    private readonly ITenantContext _tenant;
    private readonly IMonthlyPaymentRepository _paymentRepository;
    private readonly IAuditLogRepository _auditLogRepository;
    private readonly Guid _currentUserId;
    private readonly string _currentUsername;
    private readonly string _currentUserRole;

    /// <summary>Perfil do estúdio, liberado das regras do Aluno (lotação, limite semanal e pendências).</summary>
    private const string StudioRole = "Client";

    public SchedulingService(
        ISchedulingRepository schedulingRepository,
        ISchedulingSeriesRepository seriesRepository,
        IStudentRepository studentRepository,
        ITimeBlockRepository timeBlockRepository,
        IAvailableSlotRepository slotRepository,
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
        _clientRepository = clientRepository;
        _tenant = tenant;
        _paymentRepository = paymentRepository;
        _auditLogRepository = auditLogRepository;
        _currentUserId = currentUserId;
        _currentUsername = currentUsername;
        _currentUserRole = currentUserRole;
    }

    public async Task<IEnumerable<SchedulingDto>> GetByStudentAsync(Guid studentId, DateTime? startDate = null, DateTime? endDate = null)
    {
        var schedulings = await _schedulingRepository.GetByStudentIdAsync(studentId, startDate, endDate);
        return await MapToDtoList(schedulings);
    }

    public async Task<IEnumerable<SchedulingDto>> GetAllAsync(DateTime? startDate = null, DateTime? endDate = null, Guid? studentId = null)
    {
        var schedulings = await _schedulingRepository.GetAllAsync(startDate, endDate, studentId);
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
        // Verificar se o aluno existe e está ativo
        var student = await _studentRepository.GetByIdAsync(request.StudentId);
        if (student == null)
            throw new InvalidOperationException("Aluno não encontrado");

        // Verificar se o aluno tem acesso (não está com pendência)
        if (!await CanStudentScheduleAsync(request.StudentId))
            throw new InvalidOperationException("Aluno está com acesso bloqueado devido a pendências");

        // Se não for o estúdio (Cliente), verificar frequência semanal
        if (_currentUserRole != StudioRole)
        {
            var weekStart = GetWeekStart(request.ScheduledDate);
            var scheduledCount = await _schedulingRepository.GetWeeklyScheduledCountAsync(request.StudentId, weekStart);
            var usedCount = scheduledCount; // canceladas já ficam fora da contagem

            if (usedCount >= student.WeeklyFrequency)
                throw new InvalidOperationException($"Limite de aulas semanais ({student.WeeklyFrequency}) atingido");
        }

        var endTime = request.StartTime.Add(TimeSpan.FromMinutes(request.DurationInMinutes));
        var slot = await RequireSlotAsync(request.ScheduledDate, request.StartTime, endTime);

        // Verificar horário bloqueado
        if (await _timeBlockRepository.IsTimeBlockedAsync(request.ScheduledDate.DayOfWeek, request.StartTime, endTime))
            throw new InvalidOperationException("Horário está bloqueado");

        var unavailable = await CheckOccupancyAsync(slot, request.StudentId, request.ScheduledDate, null);
        if (unavailable != null)
            throw new InvalidOperationException(unavailable);

        // Criar agendamento
        var scheduling = new Scheduling
        {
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
                scheduling.ScheduledDate,
                StartTime = scheduling.StartTime.ToString(),
                EndTime = scheduling.EndTime.ToString()
            })
        });

        return await MapToDto(scheduling);
    }

    public async Task<RecurringSchedulingResult> CreateRecurringAsync(RecurringSchedulingRequest request)
    {
        var result = new RecurringSchedulingResult();

        // Verificar se o aluno existe
        var student = await _studentRepository.GetByIdAsync(request.StudentId);
        if (student == null)
            throw new InvalidOperationException("Aluno não encontrado");

        // Verificar se o aluno tem acesso
        if (!await CanStudentScheduleAsync(request.StudentId))
            throw new InvalidOperationException("Aluno está com acesso bloqueado devido a pendências");

        // O horário precisa estar liberado na grade semanal (vale igual para todas as semanas).
        var slotEnd = request.StartTime.Add(TimeSpan.FromMinutes(request.DurationInMinutes));
        var slot = await _slotRepository.FindAsync(request.DayOfWeek, request.StartTime, slotEnd)
            ?? throw new InvalidOperationException(SlotNotReleasedMessage);

        // Criar série
        var series = new SchedulingSeries
        {
            StudentId = request.StudentId,
            DayOfWeek = request.DayOfWeek,
            StartTime = request.StartTime,
            EndTime = request.StartTime.Add(TimeSpan.FromMinutes(request.DurationInMinutes)),
            DurationInMinutes = request.DurationInMinutes,
            StartDate = request.StartDate,
            EndDate = request.StartDate.AddDays((request.NumberOfWeeks - 1) * 7)
        };

        series = await _seriesRepository.CreateAsync(series);

        var endTime = request.StartTime.Add(TimeSpan.FromMinutes(request.DurationInMinutes));
        var successCount = 0;
        var failCount = 0;

        // Gerar cada ocorrência
        for (int week = 0; week < request.NumberOfWeeks; week++)
        {
            var currentDate = request.StartDate.AddDays(week * 7);
            
            // Ajustar para o dia da semana correto
            var daysToAdd = ((int)request.DayOfWeek - (int)currentDate.DayOfWeek + 7) % 7;
            currentDate = currentDate.AddDays(daysToAdd);

            // Se não for o estúdio (Cliente), verificar frequência semanal
            bool canSchedule = true;
            if (_currentUserRole != StudioRole)
            {
                var weekStart = GetWeekStart(currentDate);
                var scheduledCount = await _schedulingRepository.GetWeeklyScheduledCountAsync(request.StudentId, weekStart);
                var usedCount = scheduledCount; // canceladas já ficam fora da contagem

                if (usedCount >= student.WeeklyFrequency)
                {
                    canSchedule = false;
                }
            }

            if (canSchedule)
            {
                // Verificar lotação e aula do próprio aluno no mesmo horário
                var unavailable = await CheckOccupancyAsync(slot, request.StudentId, currentDate, null);
                if (unavailable != null)
                {
                    result.FailedOccurrences.Add(new FailedOccurrenceDto
                    {
                        Date = currentDate,
                        Reason = unavailable
                    });
                    failCount++;
                    continue;
                }

                // Verificar horário bloqueado
                if (await _timeBlockRepository.IsTimeBlockedAsync(currentDate.DayOfWeek, request.StartTime, endTime))
                {
                    result.FailedOccurrences.Add(new FailedOccurrenceDto
                    {
                        Date = currentDate,
                        Reason = "Horário está bloqueado"
                    });
                    failCount++;
                    continue;
                }

                // Criar ocorrência
                var scheduling = new Scheduling
                {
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
                result.CreatedSchedulings.Add(await MapToDto(scheduling));
                successCount++;
            }
            else
            {
                result.FailedOccurrences.Add(new FailedOccurrenceDto
                {
                    Date = currentDate,
                    Reason = $"Limite de aulas semanais ({student.WeeklyFrequency}) atingido"
                });
                failCount++;
            }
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

        // Verificar se o aluno tem acesso
        if (!await CanStudentScheduleAsync(scheduling.StudentId))
            throw new InvalidOperationException("Aluno está com acesso bloqueado devido a pendências");

        var previousValue = System.Text.Json.JsonSerializer.Serialize(new
        {
            scheduling.ScheduledDate,
            StartTime = scheduling.StartTime.ToString(),
            EndTime = scheduling.EndTime.ToString()
        });

        var newEndTime = request.NewStartTime.Add(scheduling.EndTime - scheduling.StartTime);

        var newSlot = await RequireSlotAsync(request.NewDate, request.NewStartTime, newEndTime);

        // Verificar horário bloqueado
        if (await _timeBlockRepository.IsTimeBlockedAsync(request.NewDate.DayOfWeek, request.NewStartTime, newEndTime))
            throw new InvalidOperationException("Novo horário está bloqueado");

        var unavailable = await CheckOccupancyAsync(newSlot, scheduling.StudentId, request.NewDate, request.SchedulingId);
        if (unavailable != null)
            throw new InvalidOperationException(unavailable);

        // Verificar frequência (se não for o estúdio e se for transferência para outra semana)
        var currentWeekStart = GetWeekStart(scheduling.ScheduledDate);
        var newWeekStart = GetWeekStart(request.NewDate);

        if (_currentUserRole != StudioRole && currentWeekStart != newWeekStart)
        {
            var student = await _studentRepository.GetByIdAsync(scheduling.StudentId);
            if (student != null)
            {
                var scheduledCount = await _schedulingRepository.GetWeeklyScheduledCountAsync(scheduling.StudentId, newWeekStart);
                var usedCount = scheduledCount; // canceladas já ficam fora da contagem

                if (usedCount >= student.WeeklyFrequency)
                    throw new InvalidOperationException($"Limite de aulas semanais ({student.WeeklyFrequency}) atingido na nova semana");
            }
        }

        // Atualizar agendamento
        scheduling.ScheduledDate = request.NewDate.Date;
        scheduling.StartTime = request.NewStartTime;
        scheduling.EndTime = newEndTime;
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
                EndTime = scheduling.EndTime.ToString()
            })
        });

        return await MapToDto(scheduling);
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
        if (_currentUserRole == StudioRole)
            return true;

        // Verificar se o aluno está com pendência
        var hasOverdue = await _paymentRepository.HasOverduePaymentsAsync(studentId);
        return !hasOverdue;
    }

    public async Task<bool> IsTimeBlockedAsync(DayOfWeek dayOfWeek, TimeSpan startTime, TimeSpan endTime)
    {
        return await _timeBlockRepository.IsTimeBlockedAsync(dayOfWeek, startTime, endTime);
    }

    private static DateTime GetWeekStart(DateTime date) => WeekCalendar.StartOfWeek(date);

    internal const string SlotNotReleasedMessage = "Este horário não está liberado na agenda";

    /// <summary>Horário liberado da grade semanal com este dia, início e fim; sem ele não há agendamento.</summary>
    private async Task<AvailableSlot> RequireSlotAsync(DateTime date, TimeSpan startTime, TimeSpan endTime) =>
        await _slotRepository.FindAsync(date.DayOfWeek, startTime, endTime)
            ?? throw new InvalidOperationException(SlotNotReleasedMessage);

    /// <summary>
    /// Motivo para recusar o horário na data, ou nulo se estiver livre: o aluno já tem aula nele,
    /// ou o horário atingiu a lotação. O estúdio (Cliente) pode passar da lotação.
    /// </summary>
    private async Task<string?> CheckOccupancyAsync(AvailableSlot slot, Guid studentId, DateTime date, Guid? excludeId)
    {
        if (await _schedulingRepository.StudentHasActiveInWindowAsync(studentId, date, slot.StartTime, slot.EndTime, excludeId))
            return "O aluno já tem aula neste horário";

        if (_currentUserRole == StudioRole)
            return null;

        var capacity = SlotCapacity.Effective(slot, await SlotCapacity.GetDefaultAsync(_clientRepository, _tenant));
        var booked = await _schedulingRepository.CountActiveInWindowAsync(date, slot.StartTime, slot.EndTime, excludeId);
        return booked >= capacity ? "Horário lotado" : null;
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

    private async Task<SchedulingDto> MapToDto(Scheduling scheduling)
    {
        var student = await _studentRepository.GetByIdAsync(scheduling.StudentId);
        return new SchedulingDto
        {
            Id = scheduling.Id,
            StudentId = scheduling.StudentId,
            StudentName = student?.Name ?? "Unknown",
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