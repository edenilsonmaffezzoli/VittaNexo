using Microsoft.EntityFrameworkCore;
using VittaNexo.Application.Interfaces;
using VittaNexo.Domain.Entities;
using VittaNexo.Infrastructure.Data;

namespace VittaNexo.Infrastructure.Repositories;

public class TimeBlockRepository : ITimeBlockRepository
{
    private readonly VittaNexoDbContext _context;

    public TimeBlockRepository(VittaNexoDbContext context)
    {
        _context = context;
    }

    public async Task<TimeBlock?> GetByIdAsync(Guid id)
    {
        return await _context.TimeBlocks.FirstOrDefaultAsync(t => t.Id == id);
    }

    public async Task<IEnumerable<TimeBlock>> GetAllAsync(bool? isActive = null)
    {
        var query = _context.TimeBlocks.AsQueryable();
        if (isActive.HasValue)
            query = query.Where(t => t.IsActive == isActive.Value);
        return await query.ToListAsync();
    }

    public async Task<IEnumerable<TimeBlock>> GetByDayOfWeekAsync(DayOfWeek dayOfWeek, bool? isActive = null)
    {
        var query = _context.TimeBlocks.Where(t => t.DayOfWeek == dayOfWeek);
        if (isActive.HasValue)
            query = query.Where(t => t.IsActive == isActive.Value);
        return await query.ToListAsync();
    }

    public async Task<bool> IsTimeBlockedAsync(DayOfWeek dayOfWeek, TimeSpan startTime, TimeSpan endTime, Guid activityId)
    {
        // Mesma regra de ActivityRules.IsBlocked, traduzida para a consulta
        return await _context.TimeBlocks
            .AnyAsync(t => t.DayOfWeek == dayOfWeek
                && t.IsActive
                && (t.ActivityId == null || t.ActivityId == activityId)
                && t.StartTime < endTime
                && t.EndTime > startTime);
    }

    public async Task<TimeBlock> CreateAsync(TimeBlock timeBlock)
    {
        _context.TimeBlocks.Add(timeBlock);
        await _context.SaveChangesAsync();
        return timeBlock;
    }

    public async Task<TimeBlock> UpdateAsync(TimeBlock timeBlock)
    {
        _context.TimeBlocks.Update(timeBlock);
        await _context.SaveChangesAsync();
        return timeBlock;
    }

    public async Task<bool> ExistsAsync(Guid id)
    {
        return await _context.TimeBlocks.AnyAsync(t => t.Id == id);
    }
}