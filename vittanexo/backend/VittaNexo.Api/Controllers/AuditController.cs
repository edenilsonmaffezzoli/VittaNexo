using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VittaNexo.Application.Interfaces;
using VittaNexo.Domain.Entities;

namespace VittaNexo.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = "Admin")]
public class AuditController : ControllerBase
{
    private readonly IAuditLogRepository _auditLogRepository;

    public AuditController(IAuditLogRepository auditLogRepository)
    {
        _auditLogRepository = auditLogRepository;
    }

    /// <summary>
    /// Lista todos os logs de auditoria.
    /// </summary>
    [HttpGet]
    public async Task<ActionResult> GetAll(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50)
    {
        var logs = await _auditLogRepository.GetAllAsync(page, pageSize);
        var total = await _auditLogRepository.GetTotalCountAsync();
        
        return Ok(new
        {
            data = logs,
            total,
            page,
            pageSize,
            totalPages = (int)Math.Ceiling(total / (double)pageSize)
        });
    }

    /// <summary>
    /// Obtém os logs de uma entidade específica.
    /// </summary>
    [HttpGet("entity/{entityName}/{entityId:guid}")]
    public async Task<ActionResult> GetByEntity(string entityName, Guid entityId)
    {
        var logs = await _auditLogRepository.GetByEntityAsync(entityName, entityId);
        return Ok(logs);
    }

    /// <summary>
    /// Obtém os logs de um usuário específico.
    /// </summary>
    [HttpGet("user/{userId:guid}")]
    public async Task<ActionResult> GetByUser(
        Guid userId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50)
    {
        var logs = await _auditLogRepository.GetByUserAsync(userId, page, pageSize);
        return Ok(logs);
    }

    /// <summary>
    /// Obtém os logs por período.
    /// </summary>
    [HttpGet("date-range")]
    public async Task<ActionResult> GetByDateRange(
        [FromQuery] DateTime startDate,
        [FromQuery] DateTime endDate,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50)
    {
        var logs = await _auditLogRepository.GetByDateRangeAsync(startDate, endDate, page, pageSize);
        return Ok(logs);
    }
}