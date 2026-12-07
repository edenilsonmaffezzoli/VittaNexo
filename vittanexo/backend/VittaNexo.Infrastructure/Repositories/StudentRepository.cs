using Microsoft.EntityFrameworkCore;
using VittaNexo.Application.Interfaces;
using VittaNexo.Domain.Entities;
using VittaNexo.Infrastructure.Data;

namespace VittaNexo.Infrastructure.Repositories;

public class StudentRepository : IStudentRepository
{
    private readonly VittaNexoDbContext _context;

    public StudentRepository(VittaNexoDbContext context)
    {
        _context = context;
    }

    public async Task<Student?> GetByIdAsync(Guid id)
    {
        return await _context.Students
            .Include(s => s.User)
            .FirstOrDefaultAsync(s => s.Id == id);
    }

    public async Task<Student?> GetByUserIdAsync(Guid userId)
    {
        return await _context.Students
            .Include(s => s.User)
            .FirstOrDefaultAsync(s => s.UserId == userId);
    }

    public async Task<IEnumerable<Student>> GetAllAsync(bool? isActive = null)
    {
        var query = _context.Students.Include(s => s.User).AsQueryable();
        if (isActive.HasValue)
            query = query.Where(s => s.IsActive == isActive.Value);
        return await query.ToListAsync();
    }

    public async Task<IEnumerable<Student>> GetWithPendingPaymentsAsync()
    {
        var studentIdsWithOverdue = await _context.MonthlyPayments
            .Where(p => p.Status == Domain.Entities.PaymentStatus.Overdue)
            .Select(p => p.StudentId)
            .Distinct()
            .ToListAsync();

        return await _context.Students
            .Include(s => s.User)
            .Where(s => studentIdsWithOverdue.Contains(s.Id))
            .ToListAsync();
    }

    public async Task<Student> CreateAsync(Student student)
    {
        _context.Students.Add(student);
        await _context.SaveChangesAsync();
        return student;
    }

    public async Task<Student> UpdateAsync(Student student)
    {
        _context.Students.Update(student);
        await _context.SaveChangesAsync();
        return student;
    }

    public async Task<bool> ExistsAsync(Guid id)
    {
        return await _context.Students.AnyAsync(s => s.Id == id);
    }

    public async Task<IReadOnlyDictionary<Guid, int>> CountActiveByClientAsync()
    {
        return await _context.Students
            .IgnoreQueryFilters()
            .Where(s => s.IsActive)
            .GroupBy(s => s.ClientId)
            .Select(g => new { ClientId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.ClientId, x => x.Count);
    }

    public async Task<int> CountActiveForClientAsync(Guid clientId)
    {
        return await _context.Students
            .IgnoreQueryFilters()
            .CountAsync(s => s.ClientId == clientId && s.IsActive);
    }
}