using Microsoft.EntityFrameworkCore;
using VittaNexo.Application.Interfaces;
using VittaNexo.Domain.Entities;
using VittaNexo.Infrastructure.Data;

namespace VittaNexo.Infrastructure.Repositories;

public class SchedulingSeriesRepository : ISchedulingSeriesRepository
{
    private readonly VittaNexoDbContext _context;

    public SchedulingSeriesRepository(VittaNexoDbContext context)
    {
        _context = context;
    }

    public async Task<SchedulingSeries?> GetByIdAsync(Guid id)
    {
        return await _context.SchedulingSeries
            .Include(s => s.Student)
            .FirstOrDefaultAsync(s => s.Id == id);
    }

    public async Task<IEnumerable<SchedulingSeries>> GetByStudentIdAsync(Guid studentId)
    {
        return await _context.SchedulingSeries
            .Where(s => s.StudentId == studentId)
            .OrderByDescending(s => s.CreatedAt)
            .ToListAsync();
    }

    public async Task<SchedulingSeries> CreateAsync(SchedulingSeries series)
    {
        _context.SchedulingSeries.Add(series);
        await _context.SaveChangesAsync();
        return series;
    }

    public async Task<SchedulingSeries> UpdateAsync(SchedulingSeries series)
    {
        _context.SchedulingSeries.Update(series);
        await _context.SaveChangesAsync();
        return series;
    }

    public async Task<bool> ExistsAsync(Guid id)
    {
        return await _context.SchedulingSeries.AnyAsync(s => s.Id == id);
    }
}