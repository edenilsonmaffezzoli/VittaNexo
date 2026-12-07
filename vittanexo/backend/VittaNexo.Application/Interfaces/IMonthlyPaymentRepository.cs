using VittaNexo.Domain.Entities;

namespace VittaNexo.Application.Interfaces;

public interface IMonthlyPaymentRepository
{
    Task<MonthlyPayment?> GetByIdAsync(Guid id);
    Task<MonthlyPayment?> GetByStudentYearMonthAsync(Guid studentId, int year, int month);
    Task<IEnumerable<MonthlyPayment>> GetByStudentIdAsync(Guid studentId);
    Task<IEnumerable<MonthlyPayment>> GetAllAsync(int? year = null, int? month = null, PaymentStatus? status = null);
    Task<IEnumerable<MonthlyPayment>> GetPendingAsync();
    Task<IEnumerable<MonthlyPayment>> GetOverdueAsync();
    Task<MonthlyPayment> CreateAsync(MonthlyPayment payment);
    Task<MonthlyPayment> UpdateAsync(MonthlyPayment payment);
    Task<bool> HasOverduePaymentsAsync(Guid studentId);
    Task GenerateMonthlyPaymentsAsync(Guid studentId, int year, int month);
}