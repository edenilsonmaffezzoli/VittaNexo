using VittaNexo.Domain.Entities;

namespace VittaNexo.Application.Interfaces;

public interface ITimeBlockRepository
{
    Task<TimeBlock?> GetByIdAsync(Guid id);
    Task<IEnumerable<TimeBlock>> GetAllAsync(bool? isActive = null);
    Task<IEnumerable<TimeBlock>> GetByDayOfWeekAsync(DayOfWeek dayOfWeek, bool? isActive = null);
    Task<bool> IsTimeBlockedAsync(DayOfWeek dayOfWeek, TimeSpan startTime, TimeSpan endTime);
    Task<TimeBlock> CreateAsync(TimeBlock timeBlock);
    Task<TimeBlock> UpdateAsync(TimeBlock timeBlock);
    Task<bool> ExistsAsync(Guid id);
}