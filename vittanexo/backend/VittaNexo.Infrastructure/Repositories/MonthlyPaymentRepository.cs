using Microsoft.EntityFrameworkCore;
using VittaNexo.Application.Interfaces;
using VittaNexo.Domain.Entities;
using VittaNexo.Infrastructure.Data;

namespace VittaNexo.Infrastructure.Repositories;

public class MonthlyPaymentRepository : IMonthlyPaymentRepository
{
    private readonly VittaNexoDbContext _context;

    public MonthlyPaymentRepository(VittaNexoDbContext context)
    {
        _context = context;
    }

    public async Task<MonthlyPayment?> GetByIdAsync(Guid id)
    {
        return await _context.MonthlyPayments
            .Include(p => p.Student)
            .FirstOrDefaultAsync(p => p.Id == id);
    }

    public async Task<MonthlyPayment?> GetByStudentYearMonthAsync(Guid studentId, int year, int month)
    {
        return await _context.MonthlyPayments
            .Include(p => p.Student)
            .FirstOrDefaultAsync(p => p.StudentId == studentId && p.Year == year && p.Month == month);
    }

    public async Task<IEnumerable<MonthlyPayment>> GetByStudentIdAsync(Guid studentId)
    {
        return await _context.MonthlyPayments
            .Where(p => p.StudentId == studentId)
            .OrderByDescending(p => p.Year)
            .ThenByDescending(p => p.Month)
            .ToListAsync();
    }

    public async Task<IEnumerable<MonthlyPayment>> GetAllAsync(int? year = null, int? month = null, PaymentStatus? status = null)
    {
        var query = _context.MonthlyPayments.Include(p => p.Student).AsQueryable();

        if (year.HasValue)
            query = query.Where(p => p.Year == year.Value);
        if (month.HasValue)
            query = query.Where(p => p.Month == month.Value);
        if (status.HasValue)
            query = query.Where(p => p.Status == status.Value);

        return await query.OrderByDescending(p => p.Year).ThenByDescending(p => p.Month).ToListAsync();
    }

    public async Task<IEnumerable<MonthlyPayment>> GetPendingAsync()
    {
        return await _context.MonthlyPayments
            .Include(p => p.Student)
            .Where(p => p.Status == PaymentStatus.Pending || p.Status == PaymentStatus.Overdue)
            .OrderBy(p => p.DueDate)
            .ToListAsync();
    }

    public async Task<IEnumerable<MonthlyPayment>> GetOverdueAsync()
    {
        return await _context.MonthlyPayments
            .Include(p => p.Student)
            .Where(p => p.Status == PaymentStatus.Overdue)
            .OrderBy(p => p.DueDate)
            .ToListAsync();
    }

    public async Task<MonthlyPayment> CreateAsync(MonthlyPayment payment)
    {
        _context.MonthlyPayments.Add(payment);
        await _context.SaveChangesAsync();
        return payment;
    }

    public async Task<MonthlyPayment> UpdateAsync(MonthlyPayment payment)
    {
        _context.MonthlyPayments.Update(payment);
        await _context.SaveChangesAsync();
        return payment;
    }

    public async Task<bool> HasOverduePaymentsAsync(Guid studentId)
    {
        var now = DateTime.UtcNow;
        return await _context.MonthlyPayments
            .AnyAsync(p => p.StudentId == studentId
                && p.Status == PaymentStatus.Overdue
                && p.DueDate < now.Date);
    }

    public async Task GenerateMonthlyPaymentsAsync(Guid studentId, int year, int month)
    {
        var exists = await _context.MonthlyPayments
            .AnyAsync(p => p.StudentId == studentId && p.Year == year && p.Month == month);

        if (!exists)
        {
            var student = await _context.Students.FindAsync(studentId);
            if (student == null) return;

            var dueDate = new DateTime(year, month, student.DueDay);
            if (dueDate.Month != month)
                dueDate = new DateTime(year, month, DateTime.DaysInMonth(year, month));

            var payment = new MonthlyPayment
            {
                StudentId = studentId,
                Year = year,
                Month = month,
                Amount = student.MonthlyAmount,
                DueDay = student.DueDay,
                DueDate = dueDate,
                Status = PaymentStatus.Pending
            };

            // Verificar se está atrasado
            if (dueDate < DateTime.UtcNow.Date)
                payment.Status = PaymentStatus.Overdue;

            _context.MonthlyPayments.Add(payment);
            await _context.SaveChangesAsync();
        }
    }
}