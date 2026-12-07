using System.Globalization;
using System.Text.Json;
using VittaNexo.Application.DTOs;
using VittaNexo.Application.Interfaces;
using VittaNexo.Domain.Entities;

namespace VittaNexo.Application.Services;

/// <summary>
/// Lotação dos horários: a do próprio horário tem prioridade; sem ela, vale a padrão do Cliente
/// (<see cref="Client.DefaultSlotCapacity"/>).
/// </summary>
public static class SlotCapacity
{
    /// <summary>Lotação padrão quando não há Cliente ou valor válido (uma pessoa por horário, como antes da grade).</summary>
    public const int InitialDefault = 1;
    public const int Min = Client.MinSlotCapacity;
    public const int Max = Client.MaxSlotCapacity;

    /// <summary>Lotação padrão do Cliente da requisição. Sem Cliente, vale <see cref="InitialDefault"/>.</summary>
    public static async Task<int> GetDefaultAsync(IClientRepository clients, ITenantContext tenant)
    {
        if (tenant.ClientId is not Guid clientId)
            return InitialDefault;

        var client = await clients.GetByIdAsync(clientId);
        return client != null && client.DefaultSlotCapacity >= Min ? client.DefaultSlotCapacity : InitialDefault;
    }

    public static int Effective(AvailableSlot slot, int defaultCapacity) => slot.Capacity ?? defaultCapacity;

    public static void Validate(int capacity, string field)
    {
        if (capacity < Min || capacity > Max)
            throw new InvalidOperationException($"{field} deve ficar entre {Min} e {Max} pessoas");
    }
}

public interface IAvailableSlotService
{
    Task<AvailableSlotGridDto> GetGridAsync();
    Task<AvailableSlotDto> CreateAsync(SaveAvailableSlotRequest request);
    Task<AvailableSlotDto?> UpdateAsync(Guid id, SaveAvailableSlotRequest request);
    Task<bool> DeleteAsync(Guid id);
    Task<int> SetDefaultCapacityAsync(int defaultCapacity);
    Task<IReadOnlyList<DaySlotDto>> GetDayAsync(DateTime date, Guid? studentId);
}

public class AvailableSlotService : IAvailableSlotService
{
    private readonly IAvailableSlotRepository _slotRepository;
    private readonly IClientRepository _clientRepository;
    private readonly ITenantContext _tenant;
    private readonly ISchedulingRepository _schedulingRepository;
    private readonly ITimeBlockRepository _timeBlockRepository;
    private readonly IAuditLogRepository _auditLogRepository;
    private readonly Guid _currentUserId;
    private readonly string _currentUsername;
    private readonly Func<DateTime> _utcNow;

    public AvailableSlotService(
        IAvailableSlotRepository slotRepository,
        IClientRepository clientRepository,
        ITenantContext tenant,
        ISchedulingRepository schedulingRepository,
        ITimeBlockRepository timeBlockRepository,
        IAuditLogRepository auditLogRepository,
        Guid currentUserId,
        string currentUsername,
        Func<DateTime>? utcNow = null)
    {
        _slotRepository = slotRepository;
        _clientRepository = clientRepository;
        _tenant = tenant;
        _schedulingRepository = schedulingRepository;
        _timeBlockRepository = timeBlockRepository;
        _auditLogRepository = auditLogRepository;
        _currentUserId = currentUserId;
        _currentUsername = currentUsername;
        _utcNow = utcNow ?? (() => DateTime.UtcNow);
    }

    public async Task<AvailableSlotGridDto> GetGridAsync()
    {
        var defaultCapacity = await GetDefaultCapacityAsync();
        var slots = await _slotRepository.GetAllAsync();
        var today = WeekCalendar.Today(_utcNow());
        var bookings = await _schedulingRepository.GetActiveBetweenAsync(today);

        return new AvailableSlotGridDto
        {
            DefaultCapacity = defaultCapacity,
            Slots = slots
                .OrderBy(s => DayOrder(s.DayOfWeek))
                .ThenBy(s => s.StartTime)
                .Select(s => ToDto(s, defaultCapacity, bookings))
                .ToList()
        };
    }

    public async Task<AvailableSlotDto> CreateAsync(SaveAvailableSlotRequest request)
    {
        var normalized = await ValidateAsync(request, null);
        var slot = new AvailableSlot
        {
            DayOfWeek = normalized.DayOfWeek,
            StartTime = normalized.StartTime,
            EndTime = normalized.EndTime,
            Capacity = normalized.Capacity
        };

        slot = await _slotRepository.CreateAsync(slot);
        await AuditAsync(AuditOperations.Create, nameof(AvailableSlot), slot.Id, null, Snapshot(slot));

        return await ToDtoWithBookingsAsync(slot);
    }

    public async Task<AvailableSlotDto?> UpdateAsync(Guid id, SaveAvailableSlotRequest request)
    {
        var slot = await _slotRepository.GetByIdAsync(id);
        if (slot == null) return null;

        var normalized = await ValidateAsync(request, id);
        var previous = Snapshot(slot);

        slot.DayOfWeek = normalized.DayOfWeek;
        slot.StartTime = normalized.StartTime;
        slot.EndTime = normalized.EndTime;
        slot.Capacity = normalized.Capacity;
        slot.UpdatedAt = DateTime.UtcNow;

        slot = await _slotRepository.UpdateAsync(slot);
        await AuditAsync(AuditOperations.Update, nameof(AvailableSlot), slot.Id, previous, Snapshot(slot));

        return await ToDtoWithBookingsAsync(slot);
    }

    public async Task<bool> DeleteAsync(Guid id)
    {
        var slot = await _slotRepository.GetByIdAsync(id);
        if (slot == null) return false;

        // Os agendamentos já marcados neste horário continuam valendo; só os novos ficam bloqueados.
        await _slotRepository.DeleteAsync(slot);
        await AuditAsync(AuditOperations.Delete, nameof(AvailableSlot), slot.Id, Snapshot(slot), null);
        return true;
    }

    public async Task<int> SetDefaultCapacityAsync(int defaultCapacity)
    {
        SlotCapacity.Validate(defaultCapacity, "A lotação padrão");

        // A lotação padrão é de cada Cliente; sem Cliente na requisição não há onde gravar.
        var client = (_tenant.ClientId is Guid clientId ? await _clientRepository.GetByIdAsync(clientId) : null)
            ?? throw new InvalidOperationException("Cliente não encontrado para este usuário");

        var previous = client.DefaultSlotCapacity;
        client.DefaultSlotCapacity = defaultCapacity;
        client.UpdatedAt = DateTime.UtcNow;
        await _clientRepository.UpdateAsync(client);

        await AuditAsync(
            AuditOperations.Update,
            nameof(Client),
            client.Id,
            JsonSerializer.Serialize(new { DefaultCapacity = previous }),
            JsonSerializer.Serialize(new { DefaultCapacity = defaultCapacity }));
        return defaultCapacity;
    }

    private Task<int> GetDefaultCapacityAsync() => SlotCapacity.GetDefaultAsync(_clientRepository, _tenant);

    public async Task<IReadOnlyList<DaySlotDto>> GetDayAsync(DateTime date, Guid? studentId)
    {
        var day = date.Date;
        var slots = await _slotRepository.GetByDayAsync(day.DayOfWeek);
        if (slots.Count == 0) return Array.Empty<DaySlotDto>();

        var defaultCapacity = await GetDefaultCapacityAsync();
        var bookings = await _schedulingRepository.GetActiveBetweenAsync(day, day);
        var blocks = (await _timeBlockRepository.GetByDayOfWeekAsync(day.DayOfWeek, true)).ToList();
        var now = WeekCalendar.Now(_utcNow());

        return slots.Select(slot =>
        {
            var inSlot = bookings.Where(b => Overlaps(b.StartTime, b.EndTime, slot.StartTime, slot.EndTime)).ToList();
            var capacity = SlotCapacity.Effective(slot, defaultCapacity);
            var remaining = Math.Max(0, capacity - inSlot.Count);
            var isPast = day < now.Date || (day == now.Date && slot.StartTime <= now.TimeOfDay);
            var isBlocked = blocks.Any(b => Overlaps(b.StartTime, b.EndTime, slot.StartTime, slot.EndTime));
            var bookedByMe = studentId.HasValue && inSlot.Any(b => b.StudentId == studentId.Value);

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
                Available = !isPast && !isBlocked && !bookedByMe && remaining > 0
            };
        }).ToList();
    }

    private async Task<SaveAvailableSlotRequest> ValidateAsync(SaveAvailableSlotRequest request, Guid? excludeId)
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

        var overlap = await _slotRepository.FindOverlapAsync(request.DayOfWeek, start, end, excludeId);
        if (overlap != null)
            throw new InvalidOperationException(
                $"Já existe o horário {FormatTime(overlap.StartTime)}–{FormatTime(overlap.EndTime)} neste dia, que se sobrepõe a este");

        return new SaveAvailableSlotRequest
        {
            DayOfWeek = request.DayOfWeek,
            StartTime = start,
            EndTime = end,
            Capacity = request.Capacity
        };
    }

    private async Task<AvailableSlotDto> ToDtoWithBookingsAsync(AvailableSlot slot)
    {
        var defaultCapacity = await GetDefaultCapacityAsync();
        var bookings = await _schedulingRepository.GetActiveBetweenAsync(WeekCalendar.Today(_utcNow()));
        return ToDto(slot, defaultCapacity, bookings);
    }

    private static AvailableSlotDto ToDto(AvailableSlot slot, int defaultCapacity, IReadOnlyList<Scheduling> futureBookings)
    {
        var capacity = SlotCapacity.Effective(slot, defaultCapacity);
        var perDay = futureBookings
            .Where(b => b.ScheduledDate.DayOfWeek == slot.DayOfWeek
                && Overlaps(b.StartTime, b.EndTime, slot.StartTime, slot.EndTime))
            .GroupBy(b => b.ScheduledDate.Date)
            .Select(g => g.Count())
            .ToList();

        return new AvailableSlotDto
        {
            Id = slot.Id,
            DayOfWeek = slot.DayOfWeek,
            StartTime = slot.StartTime,
            EndTime = slot.EndTime,
            Capacity = slot.Capacity,
            EffectiveCapacity = capacity,
            FutureBookings = perDay.Sum(),
            MaxOccupancy = perDay.Count == 0 ? 0 : perDay.Max(),
            OverCapacityDays = perDay.Count(n => n > capacity)
        };
    }

    private Task AuditAsync(string operation, string entityName, Guid? entityId, string? previous, string? next) =>
        _auditLogRepository.CreateAsync(new AuditLog
        {
            UserId = _currentUserId,
            Username = _currentUsername,
            Operation = operation,
            EntityName = entityName,
            EntityId = entityId,
            PreviousValue = previous,
            NewValue = next
        });

    private static string Snapshot(AvailableSlot slot) => JsonSerializer.Serialize(new
    {
        slot.DayOfWeek,
        StartTime = slot.StartTime.ToString(),
        EndTime = slot.EndTime.ToString(),
        slot.Capacity
    });

    internal static bool Overlaps(TimeSpan aStart, TimeSpan aEnd, TimeSpan bStart, TimeSpan bEnd) =>
        aStart < bEnd && aEnd > bStart;

    /// <summary>Segunda primeiro, domingo por último.</summary>
    private static int DayOrder(DayOfWeek day) => ((int)day + 6) % 7;

    private static TimeSpan TruncateToMinute(TimeSpan t) => new(t.Days, t.Hours, t.Minutes, 0);

    private static string FormatTime(TimeSpan t) => t.ToString(@"hh\:mm", CultureInfo.InvariantCulture);
}
