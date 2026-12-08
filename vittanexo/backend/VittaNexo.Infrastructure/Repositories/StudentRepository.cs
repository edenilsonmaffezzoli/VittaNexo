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
            .Include(s => s.User).Include(s => s.Enrollments).ThenInclude(e => e.Activity)
            .FirstOrDefaultAsync(s => s.Id == id);
    }

    public async Task<Student?> GetByUserIdAsync(Guid userId)
    {
        return await _context.Students
            .Include(s => s.User).Include(s => s.Enrollments).ThenInclude(e => e.Activity)
            .FirstOrDefaultAsync(s => s.UserId == userId);
    }

    public async Task<IEnumerable<Student>> GetAllAsync(bool? isActive = null)
    {
        var query = _context.Students.Include(s => s.User).Include(s => s.Enrollments).ThenInclude(e => e.Activity).AsQueryable();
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
            .Include(s => s.User).Include(s => s.Enrollments).ThenInclude(e => e.Activity)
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

    public async Task<Student> UpdateWithEnrollmentsAsync(
        Student student,
        IReadOnlyCollection<StudentActivity> added,
        IReadOnlyCollection<StudentActivity> removed)
    {
        _context.StudentActivities.RemoveRange(removed);
        _context.StudentActivities.AddRange(added);

        // O Aluno lido neste contexto já é rastreado: as alterações são detectadas no SaveChanges.
        // O Update só entra para um Aluno desanexado, porque ele marcaria como alteradas as
        // Matrículas novas (Id já preenchido) em vez de incluídas.
        if (_context.Entry(student).State == EntityState.Detached)
            _context.Students.Update(student);

        await _context.SaveChangesAsync();
        return student;
    }

    public async Task<IReadOnlyList<Activity>> GetActivitiesByIdsAsync(IReadOnlyCollection<Guid> activityIds)
    {
        if (activityIds.Count == 0)
            return Array.Empty<Activity>();

        return await _context.Activities
            .Where(a => activityIds.Contains(a.Id))
            .ToListAsync();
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