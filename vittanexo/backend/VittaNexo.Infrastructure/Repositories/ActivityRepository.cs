using Microsoft.EntityFrameworkCore;
using VittaNexo.Application.Interfaces;
using VittaNexo.Domain.Entities;
using VittaNexo.Infrastructure.Data;

namespace VittaNexo.Infrastructure.Repositories;

public class ActivityRepository : IActivityRepository
{
    private readonly VittaNexoDbContext _context;

    public ActivityRepository(VittaNexoDbContext context)
    {
        _context = context;
    }

    public async Task<IReadOnlyList<Activity>> GetAllAsync(bool? isActive = null)
    {
        var query = _context.Activities.AsQueryable();
        if (isActive.HasValue)
            query = query.Where(a => a.IsActive == isActive.Value);
        return await query.ToListAsync();
    }

    public async Task<Activity?> GetByIdAsync(Guid id)
    {
        return await _context.Activities.FirstOrDefaultAsync(a => a.Id == id);
    }

    public async Task<Activity> CreateAsync(Activity activity)
    {
        _context.Activities.Add(activity);
        await _context.SaveChangesAsync();
        return activity;
    }

    public async Task<Activity> UpdateAsync(Activity activity, IReadOnlyCollection<Scheduling>? changedBookings = null)
    {
        _context.Activities.Update(activity);
        if (changedBookings is not null)
        {
            foreach (var booking in changedBookings)
                _context.Schedulings.Update(booking);
        }

        // Uma gravação só: a Atividade e as Aulas_Futuras mudam juntas ou nenhuma muda
        await _context.SaveChangesAsync();
        return activity;
    }

    public async Task<IReadOnlyDictionary<Guid, int>> CountSlotsByActivityAsync()
    {
        return await _context.AvailableSlots
            .GroupBy(s => s.ActivityId)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count);
    }

    public async Task<IReadOnlyDictionary<Guid, int>> CountActiveEnrolledStudentsByActivityAsync()
    {
        return await _context.StudentActivities
            .Where(e => e.Student!.IsActive)
            .GroupBy(e => e.ActivityId)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count);
    }

    public async Task<IReadOnlyList<AvailableSlot>> GetAllSlotsAsync()
    {
        return await _context.AvailableSlots.AsNoTracking().ToListAsync();
    }

    public async Task<IReadOnlyList<Scheduling>> GetFutureBookingsAsync(Guid activityId, DateTime fromDate)
    {
        var from = fromDate.Date;
        return await _context.Schedulings
            .Where(s => s.ActivityId == activityId
                && s.Status != SchedulingStatus.Cancelled
                && s.ScheduledDate >= from)
            .ToListAsync();
    }

    public async Task<IReadOnlyList<StudentActivity>> GetEnrollmentsWithActivityAsync(Guid studentId)
    {
        return await _context.StudentActivities
            .AsNoTracking()
            .Include(e => e.Activity)
            .Where(e => e.StudentId == studentId)
            .ToListAsync();
    }

    public async Task<IReadOnlyList<Scheduling>> GetStudentBookingsAsync(Guid studentId, DateTime fromDate, DateTime toDateExclusive)
    {
        var from = fromDate.Date;
        var to = toDateExclusive.Date;
        return await _context.Schedulings
            .AsNoTracking()
            .Where(s => s.StudentId == studentId && s.ScheduledDate >= from && s.ScheduledDate < to)
            .ToListAsync();
    }
}
