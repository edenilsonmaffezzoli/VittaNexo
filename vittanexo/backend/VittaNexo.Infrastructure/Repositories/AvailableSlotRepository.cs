using Microsoft.EntityFrameworkCore;
using VittaNexo.Application.Interfaces;
using VittaNexo.Domain.Entities;
using VittaNexo.Infrastructure.Data;

namespace VittaNexo.Infrastructure.Repositories;

public class AvailableSlotRepository : IAvailableSlotRepository
{
    private readonly VittaNexoDbContext _context;

    public AvailableSlotRepository(VittaNexoDbContext context)
    {
        _context = context;
    }

    public async Task<IReadOnlyList<AvailableSlot>> GetAllAsync()
    {
        return await _context.AvailableSlots
            .OrderBy(s => s.DayOfWeek)
            .ThenBy(s => s.StartTime)
            .ToListAsync();
    }

    public async Task<IReadOnlyList<AvailableSlot>> GetByDayAsync(DayOfWeek dayOfWeek)
    {
        return await _context.AvailableSlots
            .Where(s => s.DayOfWeek == dayOfWeek)
            .OrderBy(s => s.StartTime)
            .ToListAsync();
    }

    public async Task<AvailableSlot?> GetByIdAsync(Guid id)
    {
        return await _context.AvailableSlots.FirstOrDefaultAsync(s => s.Id == id);
    }

    public async Task<AvailableSlot?> FindAsync(DayOfWeek dayOfWeek, TimeSpan startTime, TimeSpan endTime)
    {
        return await _context.AvailableSlots
            .FirstOrDefaultAsync(s => s.DayOfWeek == dayOfWeek && s.StartTime == startTime && s.EndTime == endTime);
    }

    public async Task<AvailableSlot?> FindOverlapAsync(DayOfWeek dayOfWeek, TimeSpan startTime, TimeSpan endTime, Guid? excludeId = null)
    {
        var query = _context.AvailableSlots
            .Where(s => s.DayOfWeek == dayOfWeek && s.StartTime < endTime && s.EndTime > startTime);

        if (excludeId.HasValue)
            query = query.Where(s => s.Id != excludeId.Value);

        return await query.OrderBy(s => s.StartTime).FirstOrDefaultAsync();
    }

    public async Task<AvailableSlot> CreateAsync(AvailableSlot slot)
    {
        _context.AvailableSlots.Add(slot);
        await _context.SaveChangesAsync();
        return slot;
    }

    public async Task<AvailableSlot> UpdateAsync(AvailableSlot slot)
    {
        _context.AvailableSlots.Update(slot);
        await _context.SaveChangesAsync();
        return slot;
    }

    public async Task DeleteAsync(AvailableSlot slot)
    {
        _context.AvailableSlots.Remove(slot);
        await _context.SaveChangesAsync();
    }
}

public class SettingRepository : ISettingRepository
{
    private readonly VittaNexoDbContext _context;

    public SettingRepository(VittaNexoDbContext context)
    {
        _context = context;
    }

    public async Task<string?> GetValueAsync(string key)
    {
        return await _context.SettingParameters
            .Where(s => s.Key == key)
            .Select(s => s.Value)
            .FirstOrDefaultAsync();
    }

    public async Task SetValueAsync(string key, string value)
    {
        var setting = await _context.SettingParameters.FirstOrDefaultAsync(s => s.Key == key);
        if (setting == null)
        {
            _context.SettingParameters.Add(new SettingParameter { Key = key, Value = value });
        }
        else
        {
            setting.Value = value;
            setting.UpdatedAt = DateTime.UtcNow;
        }
        await _context.SaveChangesAsync();
    }
}
