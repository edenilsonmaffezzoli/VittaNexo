using VittaNexo.Domain.Entities;

namespace VittaNexo.Application.Interfaces;

public interface IAuditLogRepository
{
    Task<AuditLog?> GetByIdAsync(Guid id);
    Task<IEnumerable<AuditLog>> GetAllAsync(int page = 1, int pageSize = 50);
    Task<IEnumerable<AuditLog>> GetByEntityAsync(string entityName, Guid entityId);
    Task<IEnumerable<AuditLog>> GetByUserAsync(Guid userId, int page = 1, int pageSize = 50);
    Task<IEnumerable<AuditLog>> GetByDateRangeAsync(DateTime startDate, DateTime endDate, int page = 1, int pageSize = 50);
    Task<AuditLog> CreateAsync(AuditLog auditLog);
    Task<int> GetTotalCountAsync();
}