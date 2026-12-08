using Microsoft.EntityFrameworkCore;
using VittaNexo.Application.Interfaces;
using VittaNexo.Domain.Entities;
using VittaNexo.Infrastructure.Data;

namespace VittaNexo.Infrastructure.Repositories;

public class ProfessionalRepository : IProfessionalRepository
{
    private readonly VittaNexoDbContext _context;

    public ProfessionalRepository(VittaNexoDbContext context)
    {
        _context = context;
    }

    public async Task<IReadOnlyList<Professional>> GetAllAsync(bool? isActive = null)
    {
        var query = _context.Professionals.AsQueryable();
        if (isActive.HasValue)
            query = query.Where(p => p.IsActive == isActive.Value);
        return await query.ToListAsync();
    }

    public async Task<Professional?> GetByIdAsync(Guid id)
    {
        return await _context.Professionals.FirstOrDefaultAsync(p => p.Id == id);
    }

    public async Task<Professional> CreateAsync(Professional professional)
    {
        _context.Professionals.Add(professional);
        await _context.SaveChangesAsync();
        return professional;
    }

    public async Task<Professional> UpdateAsync(Professional professional)
    {
        _context.Professionals.Update(professional);
        await _context.SaveChangesAsync();
        return professional;
    }

    public async Task<IReadOnlyList<Activity>> GetActiveActivitiesWithDefaultAsync(IReadOnlyCollection<Guid> professionalIds)
    {
        if (professionalIds.Count == 0)
            return [];

        return await _context.Activities
            .Where(a => a.IsActive
                && a.DefaultProfessionalId != null
                && professionalIds.Contains(a.DefaultProfessionalId.Value))
            .ToListAsync();
    }

    public async Task<IReadOnlyList<AvailableSlot>> GetActiveSlotsWithOwnProfessionalAsync(IReadOnlyCollection<Guid> professionalIds)
    {
        if (professionalIds.Count == 0)
            return [];

        return await _context.AvailableSlots
            .Include(s => s.Activity)
            .Where(s => s.ProfessionalId != null
                && professionalIds.Contains(s.ProfessionalId.Value)
                && s.Activity!.IsActive)
            .ToListAsync();
    }
}
