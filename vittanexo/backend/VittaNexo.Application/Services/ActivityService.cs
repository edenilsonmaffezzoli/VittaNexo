using System.Text.Json;
using VittaNexo.Application.DTOs;
using VittaNexo.Application.Interfaces;
using VittaNexo.Domain.Entities;

namespace VittaNexo.Application.Services;

/// <summary>
/// Cadastro de Atividades do Cliente (Requisito 1): lista com contagens, cadastro, edição, ativação
/// e desativação, troca do Responsável_Padrão com atualização das Aulas_Futuras (4.9, 5.2, 5.3) e a
/// consulta das Atividades do Aluno (7.1). Não existe exclusão. Erros de regra saem como
/// <see cref="InvalidOperationException"/> (400) e Atividade inexistente ou de outro Cliente como
/// <see cref="KeyNotFoundException"/> (404).
/// </summary>
public interface IActivityService
{
    /// <param name="active">true para ativas, false para inativas, nulo para todas.</param>
    Task<IReadOnlyList<ActivityDto>> GetListAsync(bool? active);

    Task<ActivityDto> GetByIdAsync(Guid id);
    Task<ActivityDto> CreateAsync(SaveActivityRequest request);
    Task<ActivityDto> UpdateAsync(Guid id, SaveActivityRequest request);
    Task<ActivityDto> DeactivateAsync(Guid id);
    Task<ActivityDto> ActivateAsync(Guid id);

    /// <summary>Quantas Aulas_Futuras passariam para <paramref name="professionalId"/> se ele fosse o novo Responsável_Padrão.</summary>
    Task<ProfessionalChangePreviewDto> PreviewProfessionalChangeAsync(Guid id, Guid? professionalId);

    /// <summary>Atividades ativas em que o Aluno tem Matrícula, com as aulas usadas e restantes na Semana atual.</summary>
    Task<IReadOnlyList<MyActivityDto>> GetMineAsync(Guid studentId);
}

public class ActivityService : IActivityService
{
    public const string NotFoundMessage = "Atividade não encontrada";
    public const string NameMessage = "Informe o nome da atividade (até 100 caracteres)";
    public const string DescriptionLengthMessage = "A descrição deve ter no máximo 500 caracteres";
    public const string DurationMessage = "A duração padrão deve ficar entre 5 e 480 minutos";
    public const string CapacityMessage = "A lotação padrão deve ficar entre 1 e 500 pessoas";
    public const string DuplicateNameMessage = "Já existe uma atividade com este nome";
    public const string InactiveProfessionalMessage = "Escolha um profissional ativo";

    private readonly IActivityRepository _repository;
    private readonly IProfessionalRepository _professionalRepository;
    private readonly IAuditLogRepository _auditLogRepository;
    private readonly TimeProvider _timeProvider;
    private readonly Guid _currentUserId;
    private readonly string _currentUsername;

    public ActivityService(
        IActivityRepository repository,
        IProfessionalRepository professionalRepository,
        IAuditLogRepository auditLogRepository,
        TimeProvider timeProvider,
        Guid currentUserId,
        string currentUsername)
    {
        _repository = repository;
        _professionalRepository = professionalRepository;
        _auditLogRepository = auditLogRepository;
        _timeProvider = timeProvider;
        _currentUserId = currentUserId;
        _currentUsername = currentUsername;
    }

    public async Task<IReadOnlyList<ActivityDto>> GetListAsync(bool? active)
    {
        var activities = await _repository.GetAllAsync(active);
        var slotCounts = await _repository.CountSlotsByActivityAsync();
        var enrolled = await _repository.CountActiveEnrolledStudentsByActivityAsync();
        var professionalNames = (await _professionalRepository.GetAllAsync())
            .ToDictionary(p => p.Id, p => p.Name);

        return activities
            .OrderBy(a => a.Name, StringComparer.InvariantCultureIgnoreCase)
            .Select(a => ToDto(a, slotCounts, enrolled, professionalNames))
            .ToList();
    }

    public async Task<ActivityDto> GetByIdAsync(Guid id)
    {
        var activity = await _repository.GetByIdAsync(id)
            ?? throw new KeyNotFoundException(NotFoundMessage);
        return await BuildDtoAsync(activity);
    }

    public async Task<ActivityDto> CreateAsync(SaveActivityRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var data = Validate(request);
        await EnsureUniqueNameAsync(data.Name, null);
        await EnsureActiveProfessionalAsync(data.DefaultProfessionalId);

        var activity = new Activity
        {
            Name = data.Name,
            Description = data.Description,
            DefaultDurationMinutes = data.DefaultDurationMinutes,
            DefaultCapacity = data.DefaultCapacity,
            DefaultProfessionalId = data.DefaultProfessionalId,
            IsActive = true,
            CreatedAt = _timeProvider.GetUtcNow().UtcDateTime
        };

        // O ClientId vem do token na gravação (VittaNexoDbContext.ApplyTenantRules)
        activity = await _repository.CreateAsync(activity);
        await AuditAsync(AuditOperations.Create, activity.Id, null, Snapshot(activity));

        return await BuildDtoAsync(activity);
    }

    public async Task<ActivityDto> UpdateAsync(Guid id, SaveActivityRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var activity = await _repository.GetByIdAsync(id)
            ?? throw new KeyNotFoundException(NotFoundMessage);

        var data = Validate(request);
        await EnsureUniqueNameAsync(data.Name, activity.Id);
        var newProfessional = await EnsureActiveProfessionalAsync(data.DefaultProfessionalId);

        var previousValue = Snapshot(activity);
        var previousProfessionalId = activity.DefaultProfessionalId;
        var professionalChanged = previousProfessionalId != data.DefaultProfessionalId;

        IReadOnlyList<Scheduling> changedBookings = [];
        if (professionalChanged)
        {
            // Requisito 4.9: o novo padrão não pode deixar o Profissional em dois Horários sobrepostos
            var slots = await _repository.GetAllSlotsAsync();
            var activities = (await _repository.GetAllAsync()).ToDictionary(a => a.Id);
            var conflict = ActivityRules.FindDefaultProfessionalConflict(
                activity.Id, data.DefaultProfessionalId, slots, activities);
            if (conflict is not null)
                throw new InvalidOperationException(BuildProfessionalConflictMessage(newProfessional!.Name, conflict));

            // Requisitos 5.2 e 5.3: só as Aulas_Futuras dos Horários sem Responsável próprio mudam
            changedBookings = await ChangedFutureBookingsAsync(activity.Id, data.DefaultProfessionalId, slots);
            foreach (var booking in changedBookings)
            {
                booking.ProfessionalId = data.DefaultProfessionalId;
                booking.UpdatedAt = _timeProvider.GetUtcNow().UtcDateTime;
            }
        }

        activity.Name = data.Name;
        activity.Description = data.Description;
        activity.DefaultDurationMinutes = data.DefaultDurationMinutes;
        activity.DefaultCapacity = data.DefaultCapacity;
        activity.DefaultProfessionalId = data.DefaultProfessionalId;
        activity.UpdatedAt = _timeProvider.GetUtcNow().UtcDateTime;

        activity = await _repository.UpdateAsync(activity, changedBookings);
        await AuditAsync(AuditOperations.Update, activity.Id, previousValue, Snapshot(activity));

        // Requisito 13.3: a troca que altera Aulas_Futuras tem registro próprio com a quantidade
        if (changedBookings.Count > 0)
        {
            var previousName = previousProfessionalId is null
                ? null
                : (await _professionalRepository.GetByIdAsync(previousProfessionalId.Value))?.Name;
            await AuditAsync(
                AuditOperations.ChangeProfessional,
                activity.Id,
                JsonSerializer.Serialize(new { ProfessionalId = previousProfessionalId, ProfessionalName = previousName }),
                JsonSerializer.Serialize(new
                {
                    ProfessionalId = data.DefaultProfessionalId,
                    ProfessionalName = newProfessional?.Name,
                    AffectedBookings = changedBookings.Count
                }));
        }

        return await BuildDtoAsync(activity);
    }

    public async Task<ActivityDto> DeactivateAsync(Guid id) => await SetActiveAsync(id, false);

    public async Task<ActivityDto> ActivateAsync(Guid id) => await SetActiveAsync(id, true);

    public async Task<ProfessionalChangePreviewDto> PreviewProfessionalChangeAsync(Guid id, Guid? professionalId)
    {
        var activity = await _repository.GetByIdAsync(id)
            ?? throw new KeyNotFoundException(NotFoundMessage);

        if (activity.DefaultProfessionalId == professionalId)
            return new ProfessionalChangePreviewDto { AffectedBookings = 0 };

        var slots = await _repository.GetAllSlotsAsync();
        var changed = await ChangedFutureBookingsAsync(activity.Id, professionalId, slots);
        return new ProfessionalChangePreviewDto { AffectedBookings = changed.Count };
    }

    public async Task<IReadOnlyList<MyActivityDto>> GetMineAsync(Guid studentId)
    {
        var enrollments = (await _repository.GetEnrollmentsWithActivityAsync(studentId))
            .Where(e => e.Activity is { IsActive: true })
            .ToList();
        if (enrollments.Count == 0)
            return [];

        var weekStart = WeekCalendar.StartOfWeek(Today());
        var bookings = await _repository.GetStudentBookingsAsync(studentId, weekStart, weekStart.AddDays(7));

        return enrollments
            .OrderBy(e => e.Activity!.Name, StringComparer.InvariantCultureIgnoreCase)
            .Select(e =>
            {
                var used = ActivityRules.WeeklyUsage(bookings, studentId, e.ActivityId, weekStart);
                return new MyActivityDto
                {
                    ActivityId = e.ActivityId,
                    ActivityName = e.Activity!.Name,
                    Description = e.Activity.Description,
                    DefaultDurationMinutes = e.Activity.DefaultDurationMinutes,
                    WeeklyFrequency = e.WeeklyFrequency,
                    UsedThisWeek = used,
                    RemainingThisWeek = Math.Max(0, e.WeeklyFrequency - used)
                };
            })
            .ToList();
    }

    // ---------- Troca de Responsável ----------

    /// <summary>
    /// Aulas_Futuras dos Horários da Atividade sem Responsável próprio que passariam a ter
    /// <paramref name="newProfessionalId"/>. As que já têm esse Responsável não contam como alteradas.
    /// </summary>
    private async Task<IReadOnlyList<Scheduling>> ChangedFutureBookingsAsync(
        Guid activityId, Guid? newProfessionalId, IEnumerable<AvailableSlot> allSlots)
    {
        var today = Today();
        var bookings = await _repository.GetFutureBookingsAsync(activityId, today);

        return allSlots
            .Where(s => s.ActivityId == activityId && s.ProfessionalId is null)
            .SelectMany(s => ActivityRules.AffectedFutureBookings(
                bookings, activityId, s.DayOfWeek, s.StartTime, s.EndTime, today))
            .Where(b => b.ProfessionalId != newProfessionalId)
            .DistinctBy(b => b.Id)
            .ToList();
    }

    /// <summary>
    /// Mensagem do conflito de Responsável (4.8, 4.9), por exemplo
    /// "Ana já é responsável por Massagem 18:30–19:20 na segunda-feira".
    /// </summary>
    public static string BuildProfessionalConflictMessage(string professionalName, GridConflict conflict)
    {
        ArgumentNullException.ThrowIfNull(conflict);
        var slot = conflict.Slot;
        return $"{professionalName} já é responsável por {conflict.ActivityName} " +
               $"{FormatTime(slot.StartTime)}–{FormatTime(slot.EndTime)} {WeekdayPhrase(slot.DayOfWeek)}";
    }

    /// <summary>Dia da semana com o artigo: "no domingo", "na segunda-feira"...</summary>
    public static string WeekdayPhrase(DayOfWeek day) => day switch
    {
        DayOfWeek.Monday => "na segunda-feira",
        DayOfWeek.Tuesday => "na terça-feira",
        DayOfWeek.Wednesday => "na quarta-feira",
        DayOfWeek.Thursday => "na quinta-feira",
        DayOfWeek.Friday => "na sexta-feira",
        DayOfWeek.Saturday => "no sábado",
        _ => "no domingo"
    };

    private static string FormatTime(TimeSpan time) => $"{(int)time.TotalHours:00}:{time.Minutes:00}";

    /// <summary>Data_Atual no fuso America/Sao_Paulo.</summary>
    private DateTime Today() => WeekCalendar.Today(_timeProvider.GetUtcNow().UtcDateTime);

    // ---------- Situação ----------

    private async Task<ActivityDto> SetActiveAsync(Guid id, bool isActive)
    {
        var activity = await _repository.GetByIdAsync(id)
            ?? throw new KeyNotFoundException(NotFoundMessage);

        // Requisitos 1.8 e 1.10: só a situação muda; Horários, Matrículas e agendamentos ficam
        if (activity.IsActive != isActive)
        {
            var previousValue = Snapshot(activity);
            activity.IsActive = isActive;
            activity.UpdatedAt = _timeProvider.GetUtcNow().UtcDateTime;
            activity = await _repository.UpdateAsync(activity);

            await AuditAsync(
                isActive ? AuditOperations.Activate : AuditOperations.Deactivate,
                activity.Id, previousValue, Snapshot(activity));
        }

        return await BuildDtoAsync(activity);
    }

    // ---------- Montagem ----------

    private async Task<ActivityDto> BuildDtoAsync(Activity activity)
    {
        var slotCounts = await _repository.CountSlotsByActivityAsync();
        var enrolled = await _repository.CountActiveEnrolledStudentsByActivityAsync();
        var names = new Dictionary<Guid, string>();
        if (activity.DefaultProfessionalId is { } professionalId
            && await _professionalRepository.GetByIdAsync(professionalId) is { } professional)
        {
            names[professional.Id] = professional.Name;
        }

        return ToDto(activity, slotCounts, enrolled, names);
    }

    private static ActivityDto ToDto(
        Activity activity,
        IReadOnlyDictionary<Guid, int> slotCounts,
        IReadOnlyDictionary<Guid, int> enrolled,
        IReadOnlyDictionary<Guid, string> professionalNames) => new()
    {
        Id = activity.Id,
        Name = activity.Name,
        Description = activity.Description,
        DefaultDurationMinutes = activity.DefaultDurationMinutes,
        DefaultCapacity = activity.DefaultCapacity,
        DefaultProfessionalId = activity.DefaultProfessionalId,
        DefaultProfessionalName = activity.DefaultProfessionalId is { } id
            && professionalNames.TryGetValue(id, out var name) ? name : null,
        IsActive = activity.IsActive,
        SlotCount = slotCounts.GetValueOrDefault(activity.Id),
        EnrolledStudents = enrolled.GetValueOrDefault(activity.Id),
        CreatedAt = activity.CreatedAt,
        UpdatedAt = activity.UpdatedAt
    };

    // ---------- Validação ----------

    private sealed record ActivityData(
        string Name, string? Description, int DefaultDurationMinutes, int DefaultCapacity, Guid? DefaultProfessionalId);

    private static ActivityData Validate(SaveActivityRequest request)
    {
        var name = Optional(request.Name);
        if (name is null || name.Length > Activity.NameMaxLength)
            throw new InvalidOperationException(NameMessage);

        var description = Optional(request.Description);
        if (description is not null && description.Length > Activity.DescriptionMaxLength)
            throw new InvalidOperationException(DescriptionLengthMessage);

        if (request.DefaultDurationMinutes is not { } duration
            || duration < Activity.MinDurationMinutes || duration > Activity.MaxDurationMinutes)
            throw new InvalidOperationException(DurationMessage);

        if (request.DefaultCapacity is not { } capacity
            || capacity < Activity.MinCapacity || capacity > Activity.MaxCapacity)
            throw new InvalidOperationException(CapacityMessage);

        var professionalId = request.DefaultProfessionalId == Guid.Empty ? null : request.DefaultProfessionalId;
        return new ActivityData(name, description, duration, capacity, professionalId);
    }

    /// <summary>Forma normalizada do nome para a unicidade: espaços das pontas retirados e minúsculas.</summary>
    public static string NormalizeName(string name) => name.Trim().ToLowerInvariant();

    private async Task EnsureUniqueNameAsync(string name, Guid? ignoreId)
    {
        // A lista de Atividades de um Cliente é pequena; a comparação fica no serviço
        // para valer igual em qualquer provedor (o índice do banco diferencia maiúsculas)
        var normalized = NormalizeName(name);
        var all = await _repository.GetAllAsync();
        if (all.Any(a => a.Id != ignoreId && NormalizeName(a.Name) == normalized))
            throw new InvalidOperationException(DuplicateNameMessage);
    }

    /// <summary>
    /// Requisito 1.6: o Responsável_Padrão tem de ser um Profissional ativo do Cliente.
    /// O filtro global faz o Profissional de outro Cliente não ser encontrado.
    /// </summary>
    private async Task<Professional?> EnsureActiveProfessionalAsync(Guid? professionalId)
    {
        if (professionalId is null)
            return null;

        var professional = await _professionalRepository.GetByIdAsync(professionalId.Value);
        if (professional is not { IsActive: true })
            throw new InvalidOperationException(InactiveProfessionalMessage);
        return professional;
    }

    private static string? Optional(string? value)
    {
        var trimmed = value?.Trim();
        return string.IsNullOrEmpty(trimmed) ? null : trimmed;
    }

    // ---------- Auditoria ----------

    private static string Snapshot(Activity activity) =>
        JsonSerializer.Serialize(new
        {
            activity.Name,
            activity.Description,
            activity.DefaultDurationMinutes,
            activity.DefaultCapacity,
            activity.DefaultProfessionalId,
            activity.IsActive
        });

    private Task AuditAsync(string operation, Guid activityId, string? previousValue, string? newValue) =>
        _auditLogRepository.CreateAsync(new AuditLog
        {
            UserId = _currentUserId,
            Username = _currentUsername,
            Operation = operation,
            EntityName = nameof(Activity),
            EntityId = activityId,
            PreviousValue = previousValue,
            NewValue = newValue
        });
}
