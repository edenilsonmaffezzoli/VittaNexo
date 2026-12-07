using VittaNexo.Domain.Entities;

namespace VittaNexo.Application.Interfaces;

public interface IStudentRepository
{
    Task<Student?> GetByIdAsync(Guid id);
    Task<Student?> GetByUserIdAsync(Guid userId);
    Task<IEnumerable<Student>> GetAllAsync(bool? isActive = null);
    Task<IEnumerable<Student>> GetWithPendingPaymentsAsync();
    Task<Student> CreateAsync(Student student);
    Task<Student> UpdateAsync(Student student);
    Task<bool> ExistsAsync(Guid id);
}