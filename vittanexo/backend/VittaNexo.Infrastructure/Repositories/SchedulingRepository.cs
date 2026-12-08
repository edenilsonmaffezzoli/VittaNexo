using Microsoft.EntityFrameworkCore;
using VittaNexo.Application.Interfaces;
using VittaNexo.Domain.Entities;
using VittaNexo.Infrastructure.Data;

namespace VittaNexo.Infrastructure.Repositories;

public class SchedulingRepository : ISchedulingRepository
{
    private readonly VittaNexoDbContext _context;

    public SchedulingRepository(VittaNexoDbContext context)
    {
        _context = context;
    }

    // Agendamentos lidos para exibição trazem o Aluno, a Atividade e o Responsável (9.1), sem N+1
    private IQueryable<Scheduling> WithDetails() =>
        _context.Schedulings
            .Include(s => s.Student)
            .Include(s => s.Activity)
            .Include(s => s.Professional);

    public async Task<Scheduling?> GetByIdAsync(Guid id)
    {
        return await WithDetails().FirstOrDefaultAsync(s => s.Id == id);
    }

    public async Task<IEnumerable<Scheduling>> GetByStudentIdAsync(Guid studentId, DateTime? startDate = null, DateTime? endDate = null)
    {
        var query = WithDetails().Where(s => s.StudentId == studentId);

        if (startDate.HasValue)
            query = query.Where(s => s.ScheduledDate >= startDate.Value);
        if (endDate.HasValue)
            query = query.Where(s => s.ScheduledDate <= endDate.Value);

        return await query.OrderBy(s => s.ScheduledDate).ThenBy(s => s.StartTime).ToListAsync();
    }

    public async Task<IEnumerable<Scheduling>> GetAllAsync(
        DateTime? startDate = null,
        DateTime? endDate = null,
        Guid? studentId = null,
        Guid? activityId = null,
        Guid? professionalId = null)
    {
        var query = WithDetails();

        if (startDate.HasValue)
            query = query.Where(s => s.ScheduledDate >= startDate.Value);
        if (endDate.HasValue)
            query = query.Where(s => s.ScheduledDate <= endDate.Value);
        if (studentId.HasValue)
            query = query.Where(s => s.StudentId == studentId.Value);
        if (activityId.HasValue)
            query = query.Where(s => s.ActivityId == activityId.Value);
        if (professionalId.HasValue)
            query = query.Where(s => s.ProfessionalId == professionalId.Value);

        return await query.OrderBy(s => s.ScheduledDate).ThenBy(s => s.StartTime).ToListAsync();
    }

    public async Task<IEnumerable<Scheduling>> GetByDateRangeAsync(DateTime startDate, DateTime endDate)
    {
        return await WithDetails()
            .Where(s => s.ScheduledDate >= startDate && s.ScheduledDate <= endDate)
            .OrderBy(s => s.ScheduledDate)
            .ThenBy(s => s.StartTime)
            .ToListAsync();
    }

    public async Task<IEnumerable<Scheduling>> GetBySeriesIdAsync(Guid seriesId)
    {
        return await _context.Schedulings
            .Where(s => s.SeriesId == seriesId)
            .OrderBy(s => s.ScheduledDate)
            .ToListAsync();
    }

    private IQueryable<Scheduling> ActiveInWindow(DateTime date, TimeSpan startTime, TimeSpan endTime, Guid? excludeId)
    {
        var day = date.Date;
        var query = _context.Schedulings
            .Where(s => s.ScheduledDate == day
                && s.Status != SchedulingStatus.Cancelled
                && s.StartTime < endTime
                && s.EndTime > startTime);

        if (excludeId.HasValue)
            query = query.Where(s => s.Id != excludeId.Value);

        return query;
    }

    public async Task<int> CountActiveInWindowAsync(DateTime date, TimeSpan startTime, TimeSpan endTime, Guid activityId, Guid? excludeId = null)
    {
        return await ActiveInWindow(date, startTime, endTime, excludeId)
            .CountAsync(s => s.ActivityId == activityId);
    }

    public async Task<bool> StudentHasActiveInWindowAsync(Guid studentId, DateTime date, TimeSpan startTime, TimeSpan endTime, Guid? excludeId = null)
    {
        return await ActiveInWindow(date, startTime, endTime, excludeId).AnyAsync(s => s.StudentId == studentId);
    }

    public async Task<IReadOnlyList<Scheduling>> GetActiveBetweenAsync(DateTime fromDate, DateTime? toDate = null)
    {
        var from = fromDate.Date;
        var query = _context.Schedulings
            .AsNoTracking()
            .Where(s => s.Status != SchedulingStatus.Cancelled && s.ScheduledDate >= from);

        if (toDate.HasValue)
        {
            var to = toDate.Value.Date;
            query = query.Where(s => s.ScheduledDate <= to);
        }

        return await query.ToListAsync();
    }

    public async Task<Scheduling> CreateAsync(Scheduling scheduling)
    {
        _context.Schedulings.Add(scheduling);
        await _context.SaveChangesAsync();
        return scheduling;
    }

    public async Task<Scheduling> UpdateAsync(Scheduling scheduling)
    {
        // Agendamento já rastreado (lido por este contexto): as mudanças são detectadas no
        // SaveChanges, sem marcar o Aluno, a Atividade e o Responsável carregados como alterados.
        if (_context.Entry(scheduling).State == EntityState.Detached)
            _context.Schedulings.Update(scheduling);

        await _context.SaveChangesAsync();
        return scheduling;
    }

    public async Task<int> GetWeeklyActiveCountAsync(Guid studentId, Guid activityId, DateTime weekStart)
    {
        var from = weekStart.Date;
        var weekEnd = from.AddDays(7);
        return await _context.Schedulings
            .CountAsync(s => s.StudentId == studentId
                && s.ActivityId == activityId
                && s.ScheduledDate >= from
                && s.ScheduledDate < weekEnd
                && s.Status != SchedulingStatus.Cancelled);
    }

    public async Task<int> GetWeeklyCancelledCountAsync(Guid studentId, DateTime weekStart)
    {
        var weekEnd = weekStart.AddDays(7);
        return await _context.Schedulings
            .CountAsync(s => s.StudentId == studentId
                && s.ScheduledDate >= weekStart
                && s.ScheduledDate < weekEnd
                && s.Status == SchedulingStatus.Cancelled);
    }
}
