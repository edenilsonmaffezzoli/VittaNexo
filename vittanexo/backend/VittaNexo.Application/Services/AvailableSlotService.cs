using System.Globalization;
using System.Text.Json;
using VittaNexo.Application.DTOs;
using VittaNexo.Application.Interfaces;
using VittaNexo.Domain.Entities;

namespace VittaNexo.Application.Services;

/// <summary>
/// Lotação dos horários: a do próprio horário tem prioridade; sem ela, vale a padrão da Atividade
/// (<see cref="ActivityRules.EffectiveCapacity"/>).
/// </summary>
public static class SlotCapacity
{
    public const int Min = Activity.MinCapacity;
    public const int Max = Activity.MaxCapacity;

    /// <summary>
    /// Lotação_do_Horário de um horário lido com a Atividade (<see cref="AvailableSlot.Activity"/>).
    /// Os repositórios de horários sempre carregam a Atividade.
    /// </summary>
    public static int Effective(AvailableSlot slot)
    {
        ArgumentNullException.ThrowIfNull(slot);
        var activity = slot.Activity
            ?? throw new InvalidOperationException("A atividade do horário não foi carregada para calcular a lotação");
        return ActivityRules.EffectiveCapacity(slot, activity);
    }

    public static void Validate(int capacity, string field)
    {
        if (capacity < Min || capacity > Max)
            throw new InvalidOperationException($"{field} deve ficar entre {Min} e {Max} pessoas");
    }
}

/// <summary>
/// Grade semanal por Atividade (Requisito 4), troca do Responsável próprio (5.1, 5.3, 13.3) e
/// horários do dia de uma Atividade (7.2, 7.3). Erros de regra saem como
/// <see cref="InvalidOperationException"/> (400) e Atividade inexistente ou de outro Cliente, na
/// consulta da grade e do dia, como <see cref="KeyNotFoundException"/> (404).
/// </summary>
public interface IAvailableSlotService
{
    /// <summary>Grade de uma Atividade, com os padrões dela e a ocupação futura de cada horário.</summary>
    Task<AvailableSlotGridDto> GetGridAsync(Guid activityId);

    Task<AvailableSlotDto> CreateAsync(SaveAvailableSlotRequest request);

    /// <summary>Nulo quando o horário não existe (ou é de outro Cliente).</summary>
    Task<AvailableSlotDto?> UpdateAsync(Guid id, SaveAvailableSlotRequest request);

    Task<bool> DeleteAsync(Guid id);

    /// <summary>
    /// Quantas Aulas_Futuras passariam para outro Responsável se o Responsável próprio do horário
    /// virasse <paramref name="professionalId"/> (nulo: volta a valer o padrão da Atividade).
    /// Nulo quando o horário não existe.
    /// </summary>
    Task<ProfessionalChangePreviewDto?> PreviewProfessionalChangeAsync(Guid id, Guid? professionalId);

    /// <summary>
    /// Horários de uma Atividade ativa numa data, com as vagas contadas só dentro da Atividade.
    /// Com <paramref name="requireEnrollment"/> (consulta do próprio Aluno), exige Matrícula do
    /// <paramref name="studentId"/> na Atividade (Requisito 10.4).
    /// </summary>
    Task<IReadOnlyList<DaySlotDto>> GetDayAsync(DateTime date, Guid activityId, Guid? studentId, bool requireEnrollment = false);
}

public class AvailableSlotService : IAvailableSlotService
{
    public const string ChooseActivityMessage = "Escolha uma atividade ativa";
    public const string ActivityNotFoundMessage = ActivityService.NotFoundMessage;
    public const string InactiveActivityMessage = "Esta atividade está inativa";
    public const string ActivityChangeMessage =
        "Não é possível mudar a atividade de um horário. Crie um horário novo na outra atividade.";
    public const string InactiveProfessionalMessage = ActivityService.InactiveProfessionalMessage;
    public const string NotEnrolledMessage = SchedulingService.NotEnrolledMessage;

    private readonly IAvailableSlotRepository _slotRepository;
    private readonly IActivityRepository _activityRepository;
    private readonly IProfessionalRepository _professionalRepository;
    private readonly ISchedulingRepository _schedulingRepository;
    private readonly ITimeBlockRepository _timeBlockRepository;
    private readonly IAuditLogRepository _auditLogRepository;
    private readonly Guid _currentUserId;
    private readonly string _currentUsername;
    private readonly Func<DateTime> _utcNow;

    public AvailableSlotService(
        IAvailableSlotRepository slotRepository,
        IActivityRepository activityRepository,
        IProfessionalRepository professionalRepository,
        ISchedulingRepository schedulingRepository,
        ITimeBlockRepository timeBlockRepository,
        IAuditLogRepository auditLogRepository,
        Guid currentUserId,
        string currentUsername,
        Func<DateTime>? utcNow = null)
    {
        _slotRepository = slotRepository;
        _activityRepository = activityRepository;
        _professionalRepository = professionalRepository;
        _schedulingRepository = schedulingRepository;
        _timeBlockRepository = timeBlockRepository;
        _auditLogRepository = auditLogRepository;
        _currentUserId = currentUserId;
        _currentUsername = currentUsername;
        _utcNow = utcNow ?? (() => DateTime.UtcNow);
    }

    // ---------- Grade ----------

    public async Task<AvailableSlotGridDto> GetGridAsync(Guid activityId)
    {
        var activity = await _activityRepository.GetByIdAsync(activityId)
            ?? throw new KeyNotFoundException(ActivityNotFoundMessage);

        var slots = await _slotRepository.GetAllAsync(activityId);
        var bookings = await FutureBookingsOfActivityAsync(activityId);
        var names = await ProfessionalNamesAsync();

        return new AvailableSlotGridDto
        {
            Activity = new GridActivityDto
            {
                Id = activity.Id,
                Name = activity.Name,
                DefaultDurationMinutes = activity.DefaultDurationMinutes,
                DefaultCapacity = activity.DefaultCapacity,
                DefaultProfessionalId = activity.DefaultProfessionalId,
                DefaultProfessionalName = NameOf(activity.DefaultProfessionalId, names),
                IsActive = activity.IsActive
            },
            Slots = slots
                .OrderBy(s => DayOrder(s.DayOfWeek))
                .ThenBy(s => s.StartTime)
                .Select(s => ToDto(s, activity, bookings, names))
                .ToList()
        };
    }

    public async Task<AvailableSlotDto> CreateAsync(SaveAvailableSlotRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var data = Normalize(request);

        // Requisitos 4.1 e 1.9: o Horário novo precisa de uma Atividade ativa do Cliente
        if (request.ActivityId == Guid.Empty)
            throw new InvalidOperationException(ChooseActivityMessage);
        var activity = await _activityRepository.GetByIdAsync(request.ActivityId)
            ?? throw new InvalidOperationException(ActivityNotFoundMessage);
        if (!activity.IsActive)
            throw new InvalidOperationException(InactiveActivityMessage);

        await EnsureActiveProfessionalAsync(data.ProfessionalId);
        await EnsureNoGridConflictAsync(null, activity, data);

        var slot = new AvailableSlot
        {
            ActivityId = activity.Id,
            DayOfWeek = data.DayOfWeek,
            StartTime = data.Start,
            EndTime = data.End,
            Capacity = data.Capacity,
            ProfessionalId = data.ProfessionalId
        };

        slot = await _slotRepository.CreateAsync(slot);
        await AuditAsync(AuditOperations.Create, slot.Id, null, Snapshot(slot));

        return await ToDtoAsync(slot, activity);
    }

    public async Task<AvailableSlotDto?> UpdateAsync(Guid id, SaveAvailableSlotRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var slot = await _slotRepository.GetByIdAsync(id);
        if (slot == null) return null;

        // A Atividade não muda na edição: as aulas já marcadas pertencem a ela.
        // Vazio no pedido mantém a Atividade do horário.
        if (request.ActivityId != Guid.Empty && request.ActivityId != slot.ActivityId)
            throw new InvalidOperationException(ActivityChangeMessage);

        var activity = await ActivityOfAsync(slot);
        var data = Normalize(request);

        // Requisito 4.10: só o Responsável escolhido agora precisa estar ativo; manter o atual
        // não impede a edição dos outros campos
        var ownProfessionalChanged = slot.ProfessionalId != data.ProfessionalId;
        if (ownProfessionalChanged)
            await EnsureActiveProfessionalAsync(data.ProfessionalId);

        await EnsureNoGridConflictAsync(slot.Id, activity, data);

        var previous = Snapshot(slot);
        var previousEffective = ActivityRules.EffectiveProfessional(slot, activity);
        var newEffective = data.ProfessionalId ?? activity.DefaultProfessionalId;

        // Requisitos 5.1 e 5.3: a troca do Responsável próprio passa as Aulas_Futuras do horário
        // para o novo Responsável. As aulas pertencem à janela gravada antes desta edição, por isso
        // a busca usa o dia e o intervalo anteriores, mesmo que a edição também mude o horário.
        IReadOnlyList<Scheduling> changedBookings = [];
        if (ownProfessionalChanged)
        {
            changedBookings = await ChangedFutureBookingsAsync(slot, newEffective);
            var now = _utcNow();
            foreach (var booking in changedBookings)
            {
                booking.ProfessionalId = newEffective;
                booking.UpdatedAt = now;
            }
        }

        slot.DayOfWeek = data.DayOfWeek;
        slot.StartTime = data.Start;
        slot.EndTime = data.End;
        slot.Capacity = data.Capacity;
        slot.ProfessionalId = data.ProfessionalId;
        slot.UpdatedAt = _utcNow();

        slot = await _slotRepository.UpdateAsync(slot, changedBookings);
        await AuditAsync(AuditOperations.Update, slot.Id, previous, Snapshot(slot));

        // Requisito 13.3: a troca que altera Aulas_Futuras tem registro próprio com a quantidade
        if (changedBookings.Count > 0)
        {
            await AuditAsync(
                AuditOperations.ChangeProfessional,
                slot.Id,
                JsonSerializer.Serialize(new
                {
                    ProfessionalId = previousEffective,
                    ProfessionalName = await ProfessionalNameAsync(previousEffective)
                }),
                JsonSerializer.Serialize(new
                {
                    ProfessionalId = newEffective,
                    ProfessionalName = await ProfessionalNameAsync(newEffective),
                    AffectedBookings = changedBookings.Count
                }));
        }

        return await ToDtoAsync(slot, activity);
    }

    public async Task<bool> DeleteAsync(Guid id)
    {
        var slot = await _slotRepository.GetByIdAsync(id);
        if (slot == null) return false;

        // Os agendamentos já marcados neste horário continuam valendo; só os novos ficam bloqueados.
        await _slotRepository.DeleteAsync(slot);
        await AuditAsync(AuditOperations.Delete, slot.Id, Snapshot(slot), null);
        return true;
    }

    public async Task<ProfessionalChangePreviewDto?> PreviewProfessionalChangeAsync(Guid id, Guid? professionalId)
    {
        var slot = await _slotRepository.GetByIdAsync(id);
        if (slot == null) return null;

        var ownProfessionalId = professionalId == Guid.Empty ? null : professionalId;
        if (slot.ProfessionalId == ownProfessionalId)
            return new ProfessionalChangePreviewDto { AffectedBookings = 0 };

        var activity = await ActivityOfAsync(slot);
        var newEffective = ownProfessionalId ?? activity.DefaultProfessionalId;
        var changed = await ChangedFutureBookingsAsync(slot, newEffective);
        return new ProfessionalChangePreviewDto { AffectedBookings = changed.Count };
    }

    // ---------- Dia ----------

    public async Task<IReadOnlyList<DaySlotDto>> GetDayAsync(
        DateTime date, Guid activityId, Guid? studentId, bool requireEnrollment = false)
    {
        var activity = await _activityRepository.GetByIdAsync(activityId)
            ?? throw new KeyNotFoundException(ActivityNotFoundMessage);

        // Requisito 10.4: o Aluno só consulta os Horários das Atividades em que tem Matrícula
        if (requireEnrollment)
        {
            var enrolled = studentId is { } id
                && (await _activityRepository.GetEnrollmentsWithActivityAsync(id)).Any(e => e.ActivityId == activityId);
            if (!enrolled)
                throw new InvalidOperationException(NotEnrolledMessage);
        }

        if (!activity.IsActive)
            throw new InvalidOperationException(InactiveActivityMessage);

        var day = date.Date;
        var slots = await _slotRepository.GetByDayAsync(day.DayOfWeek, activityId);
        if (slots.Count == 0) return Array.Empty<DaySlotDto>();

        // Requisito 7.3: só os agendamentos da Atividade ocupam vaga
        var bookings = (await _schedulingRepository.GetActiveBetweenAsync(day, day))
            .Where(b => b.ActivityId == activityId)
            .ToList();
        var blocks = (await _timeBlockRepository.GetByDayOfWeekAsync(day.DayOfWeek, true)).ToList();
        var names = await ProfessionalNamesAsync();
        var now = WeekCalendar.Now(_utcNow());

        return slots.Select(slot =>
        {
            var inSlot = bookings.Where(b => ActivityRules.Overlaps(b.StartTime, b.EndTime, slot.StartTime, slot.EndTime)).ToList();
            var capacity = ActivityRules.EffectiveCapacity(slot, activity);
            var remaining = Math.Max(0, capacity - inSlot.Count);
            var isPast = day < now.Date || (day == now.Date && slot.StartTime <= now.TimeOfDay);
            // Requisito 6.4: Bloqueio do estúdio inteiro ou desta Atividade
            var isBlocked = ActivityRules.IsBlocked(slot, blocks);
            var bookedByMe = studentId.HasValue && inSlot.Any(b => b.StudentId == studentId.Value);
            var professionalId = ActivityRules.EffectiveProfessional(slot, activity);

            return new DaySlotDto
            {
                Id = slot.Id,
                StartTime = slot.StartTime,
                EndTime = slot.EndTime,
                Capacity = capacity,
                Booked = inSlot.Count,
                Remaining = remaining,
                IsPast = isPast,
                IsBlocked = isBlocked,
                BookedByMe = bookedByMe,
                Available = !isPast && !isBlocked && !bookedByMe && remaining > 0,
                ProfessionalId = professionalId,
                ProfessionalName = NameOf(professionalId, names)
            };
        }).ToList();
    }

    // ---------- Validação ----------

    private sealed record SlotData(DayOfWeek DayOfWeek, TimeSpan Start, TimeSpan End, int? Capacity, Guid? ProfessionalId);

    private static SlotData Normalize(SaveAvailableSlotRequest request)
    {
        if (!Enum.IsDefined(request.DayOfWeek))
            throw new InvalidOperationException("Dia da semana inválido");

        // A grade trabalha em minutos inteiros.
        var start = TruncateToMinute(request.StartTime);
        var end = TruncateToMinute(request.EndTime);

        if (start < TimeSpan.Zero || end > TimeSpan.FromHours(24) || start >= end)
            throw new InvalidOperationException("O horário de fim precisa ser depois do início, no mesmo dia");

        if (request.Capacity.HasValue)
            SlotCapacity.Validate(request.Capacity.Value, "A lotação do horário");

        var professionalId = request.ProfessionalId == Guid.Empty ? null : request.ProfessionalId;
        return new SlotData(request.DayOfWeek, start, end, request.Capacity, professionalId);
    }

    /// <summary>
    /// Requisito 4.10: o Responsável próprio tem de ser um Profissional ativo do Cliente.
    /// O filtro global faz o Profissional de outro Cliente não ser encontrado.
    /// </summary>
    private async Task EnsureActiveProfessionalAsync(Guid? professionalId)
    {
        if (professionalId is null)
            return;

        var professional = await _professionalRepository.GetByIdAsync(professionalId.Value);
        if (professional is not { IsActive: true })
            throw new InvalidOperationException(InactiveProfessionalMessage);
    }

    /// <summary>
    /// Requisitos 4.6 a 4.8: recusa a sobreposição com outro Horário da mesma Atividade e a
    /// sobreposição com qualquer Horário que tenha o mesmo Responsável efetivo.
    /// </summary>
    private async Task EnsureNoGridConflictAsync(Guid? slotId, Activity activity, SlotData data)
    {
        var slots = await _activityRepository.GetAllSlotsAsync();
        var activities = (await _activityRepository.GetAllAsync()).ToDictionary(a => a.Id);
        activities[activity.Id] = activity;

        var effective = data.ProfessionalId ?? activity.DefaultProfessionalId;
        var candidate = new SlotCandidate(slotId, activity.Id, data.DayOfWeek, data.Start, data.End, effective);
        var conflict = ActivityRules.FindGridConflict(candidate, slots, activities);
        if (conflict is null)
            return;

        if (conflict.Kind == GridConflictKind.SameActivity)
        {
            throw new InvalidOperationException(
                $"Já existe o horário {FormatTime(conflict.Slot.StartTime)}–{FormatTime(conflict.Slot.EndTime)} " +
                $"de {conflict.ActivityName} neste dia, que se sobrepõe a este");
        }

        var name = await ProfessionalNameAsync(conflict.ProfessionalId) ?? "O profissional";
        throw new InvalidOperationException(ActivityService.BuildProfessionalConflictMessage(name, conflict));
    }

    // ---------- Troca de Responsável ----------

    /// <summary>
    /// Aulas_Futuras do horário (Atividade, dia da semana e intervalo atuais do <paramref name="slot"/>)
    /// que passariam a ter <paramref name="newProfessionalId"/>. As que já têm esse Responsável não
    /// contam como alteradas. Os agendamentos voltam rastreados, prontos para a gravação.
    /// </summary>
    private async Task<IReadOnlyList<Scheduling>> ChangedFutureBookingsAsync(AvailableSlot slot, Guid? newProfessionalId)
    {
        var today = Today();
        var bookings = await _activityRepository.GetFutureBookingsAsync(slot.ActivityId, today);
        return ActivityRules
            .AffectedFutureBookings(bookings, slot.ActivityId, slot.DayOfWeek, slot.StartTime, slot.EndTime, today)
            .Where(b => b.ProfessionalId != newProfessionalId)
            .ToList();
    }

    // ---------- Montagem ----------

    private async Task<Activity> ActivityOfAsync(AvailableSlot slot) =>
        slot.Activity
        ?? await _activityRepository.GetByIdAsync(slot.ActivityId)
        ?? throw new InvalidOperationException(ActivityNotFoundMessage);

    /// <summary>Agendamentos não cancelados da Atividade de hoje (Data_Atual) em diante.</summary>
    private async Task<IReadOnlyList<Scheduling>> FutureBookingsOfActivityAsync(Guid activityId) =>
        (await _schedulingRepository.GetActiveBetweenAsync(Today()))
            .Where(b => b.ActivityId == activityId)
            .ToList();

    private async Task<IReadOnlyDictionary<Guid, string>> ProfessionalNamesAsync() =>
        (await _professionalRepository.GetAllAsync()).ToDictionary(p => p.Id, p => p.Name);

    private async Task<string?> ProfessionalNameAsync(Guid? professionalId) =>
        professionalId is { } id ? (await _professionalRepository.GetByIdAsync(id))?.Name : null;

    private static string? NameOf(Guid? professionalId, IReadOnlyDictionary<Guid, string> names) =>
        professionalId is { } id && names.TryGetValue(id, out var name) ? name : null;

    private async Task<AvailableSlotDto> ToDtoAsync(AvailableSlot slot, Activity activity)
    {
        var bookings = await FutureBookingsOfActivityAsync(activity.Id);
        var names = await ProfessionalNamesAsync();
        return ToDto(slot, activity, bookings, names);
    }

    /// <param name="futureBookings">Agendamentos futuros não cancelados, só da Atividade do horário.</param>
    private static AvailableSlotDto ToDto(
        AvailableSlot slot,
        Activity activity,
        IReadOnlyList<Scheduling> futureBookings,
        IReadOnlyDictionary<Guid, string> names)
    {
        var capacity = ActivityRules.EffectiveCapacity(slot, activity);
        var effectiveProfessional = ActivityRules.EffectiveProfessional(slot, activity);
        var perDay = futureBookings
            .Where(b => b.ScheduledDate.DayOfWeek == slot.DayOfWeek
                && ActivityRules.Overlaps(b.StartTime, b.EndTime, slot.StartTime, slot.EndTime))
            .GroupBy(b => b.ScheduledDate.Date)
            .Select(g => g.Count())
            .ToList();

        return new AvailableSlotDto
        {
            Id = slot.Id,
            ActivityId = slot.ActivityId,
            DayOfWeek = slot.DayOfWeek,
            StartTime = slot.StartTime,
            EndTime = slot.EndTime,
            Capacity = slot.Capacity,
            EffectiveCapacity = capacity,
            ProfessionalId = slot.ProfessionalId,
            EffectiveProfessionalId = effectiveProfessional,
            ProfessionalName = NameOf(effectiveProfessional, names),
            FutureBookings = perDay.Sum(),
            MaxOccupancy = perDay.Count == 0 ? 0 : perDay.Max(),
            OverCapacityDays = perDay.Count(n => n > capacity)
        };
    }

    // ---------- Auditoria ----------

    private Task AuditAsync(string operation, Guid entityId, string? previous, string? next) =>
        _auditLogRepository.CreateAsync(new AuditLog
        {
            UserId = _currentUserId,
            Username = _currentUsername,
            Operation = operation,
            EntityName = nameof(AvailableSlot),
            EntityId = entityId,
            PreviousValue = previous,
            NewValue = next
        });

    private static string Snapshot(AvailableSlot slot) => JsonSerializer.Serialize(new
    {
        slot.ActivityId,
        slot.DayOfWeek,
        StartTime = slot.StartTime.ToString(),
        EndTime = slot.EndTime.ToString(),
        slot.Capacity,
        slot.ProfessionalId
    });

    // ---------- Utilitários ----------

    /// <summary>Data_Atual no fuso America/Sao_Paulo.</summary>
    private DateTime Today() => WeekCalendar.Today(_utcNow());

    /// <summary>Segunda primeiro, domingo por último.</summary>
    private static int DayOrder(DayOfWeek day) => ((int)day + 6) % 7;

    private static TimeSpan TruncateToMinute(TimeSpan t) => new(t.Days, t.Hours, t.Minutes, 0);

    private static string FormatTime(TimeSpan t) => t.ToString(@"hh\:mm", CultureInfo.InvariantCulture);
}
