using VittaNexo.Domain.Entities;

namespace VittaNexo.Application.Interfaces;

public interface IAvailableSlotRepository
{
    Task<IReadOnlyList<AvailableSlot>> GetAllAsync();
    Task<IReadOnlyList<AvailableSlot>> GetByDayAsync(DayOfWeek dayOfWeek);
    Task<AvailableSlot?> GetByIdAsync(Guid id);

    /// <summary>Horário liberado com exatamente este dia, início e fim.</summary>
    Task<AvailableSlot?> FindAsync(DayOfWeek dayOfWeek, TimeSpan startTime, TimeSpan endTime);

    /// <summary>Primeiro horário do mesmo dia que se sobrepõe ao intervalo informado.</summary>
    Task<AvailableSlot?> FindOverlapAsync(DayOfWeek dayOfWeek, TimeSpan startTime, TimeSpan endTime, Guid? excludeId = null);

    Task<AvailableSlot> CreateAsync(AvailableSlot slot);
    Task<AvailableSlot> UpdateAsync(AvailableSlot slot);
    Task DeleteAsync(AvailableSlot slot);
}

public interface ISettingRepository
{
    Task<string?> GetValueAsync(string key);
    Task SetValueAsync(string key, string value);
}
