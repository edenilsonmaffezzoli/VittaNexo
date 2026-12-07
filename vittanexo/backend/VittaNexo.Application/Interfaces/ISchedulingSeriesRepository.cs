using VittaNexo.Domain.Entities;

namespace VittaNexo.Application.Interfaces;

public interface ISchedulingSeriesRepository
{
    Task<SchedulingSeries?> GetByIdAsync(Guid id);
    Task<IEnumerable<SchedulingSeries>> GetByStudentIdAsync(Guid studentId);
    Task<SchedulingSeries> CreateAsync(SchedulingSeries series);
    Task<SchedulingSeries> UpdateAsync(SchedulingSeries series);
    Task<bool> ExistsAsync(Guid id);
}