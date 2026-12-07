using VittaNexo.Domain.Entities;

namespace VittaNexo.Application.Interfaces;

public interface ISchedulingRepository
{
    Task<Scheduling?> GetByIdAsync(Guid id);
    Task<IEnumerable<Scheduling>> GetByStudentIdAsync(Guid studentId, DateTime? startDate = null, DateTime? endDate = null);
    Task<IEnumerable<Scheduling>> GetAllAsync(DateTime? startDate = null, DateTime? endDate = null, Guid? studentId = null);
    Task<IEnumerable<Scheduling>> GetByDateRangeAsync(DateTime startDate, DateTime endDate);
    Task<IEnumerable<Scheduling>> GetBySeriesIdAsync(Guid seriesId);
    Task<bool> HasConflictAsync(DateTime date, TimeSpan startTime, TimeSpan endTime, Guid? excludeId = null);
    Task<Scheduling> CreateAsync(Scheduling scheduling);
    Task<Scheduling> UpdateAsync(Scheduling scheduling);
    Task<int> GetWeeklyScheduledCountAsync(Guid studentId, DateTime weekStart);
    Task<int> GetWeeklyCancelledCountAsync(Guid studentId, DateTime weekStart);
}