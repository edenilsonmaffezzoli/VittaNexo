using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VittaNexo.Application.DTOs;
using VittaNexo.Application.Interfaces;
using VittaNexo.Domain.Entities;

namespace VittaNexo.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = "Client")]
public class TimeBlocksController : ControllerBase
{
    private readonly ITimeBlockRepository _timeBlockRepository;

    public TimeBlocksController(ITimeBlockRepository timeBlockRepository)
    {
        _timeBlockRepository = timeBlockRepository;
    }

    /// <summary>
    /// Lista todos os bloqueios de horário.
    /// </summary>
    [HttpGet]
    public async Task<ActionResult<IEnumerable<TimeBlockDto>>> GetAll([FromQuery] bool? isActive = null)
    {
        var timeBlocks = await _timeBlockRepository.GetAllAsync(isActive);
        return Ok(timeBlocks.Select(t => new TimeBlockDto
        {
            Id = t.Id,
            DayOfWeek = t.DayOfWeek,
            StartTime = t.StartTime,
            EndTime = t.EndTime,
            Reason = t.Reason,
            IsActive = t.IsActive
        }));
    }

    /// <summary>
    /// Obtém um bloqueio pelo ID.
    /// </summary>
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<TimeBlockDto>> GetById(Guid id)
    {
        var timeBlock = await _timeBlockRepository.GetByIdAsync(id);
        if (timeBlock == null)
            return NotFound(new { message = "Bloqueio não encontrado" });

        return Ok(new TimeBlockDto
        {
            Id = timeBlock.Id,
            DayOfWeek = timeBlock.DayOfWeek,
            StartTime = timeBlock.StartTime,
            EndTime = timeBlock.EndTime,
            Reason = timeBlock.Reason,
            IsActive = timeBlock.IsActive
        });
    }

    /// <summary>
    /// Cria um novo bloqueio de horário.
    /// </summary>
    [HttpPost]
    public async Task<ActionResult<TimeBlockDto>> Create([FromBody] CreateTimeBlockRequest request)
    {
        var timeBlock = new TimeBlock
        {
            DayOfWeek = request.DayOfWeek,
            StartTime = request.StartTime,
            EndTime = request.EndTime,
            Reason = request.Reason,
            IsActive = true
        };

        timeBlock = await _timeBlockRepository.CreateAsync(timeBlock);

        return CreatedAtAction(nameof(GetById), new { id = timeBlock.Id }, new TimeBlockDto
        {
            Id = timeBlock.Id,
            DayOfWeek = timeBlock.DayOfWeek,
            StartTime = timeBlock.StartTime,
            EndTime = timeBlock.EndTime,
            Reason = timeBlock.Reason,
            IsActive = timeBlock.IsActive
        });
    }

    /// <summary>
    /// Atualiza um bloqueio de horário.
    /// </summary>
    [HttpPut("{id:guid}")]
    public async Task<ActionResult<TimeBlockDto>> Update(Guid id, [FromBody] CreateTimeBlockRequest request)
    {
        var timeBlock = await _timeBlockRepository.GetByIdAsync(id);
        if (timeBlock == null)
            return NotFound(new { message = "Bloqueio não encontrado" });

        timeBlock.DayOfWeek = request.DayOfWeek;
        timeBlock.StartTime = request.StartTime;
        timeBlock.EndTime = request.EndTime;
        timeBlock.Reason = request.Reason;
        timeBlock.UpdatedAt = DateTime.UtcNow;

        timeBlock = await _timeBlockRepository.UpdateAsync(timeBlock);

        return Ok(new TimeBlockDto
        {
            Id = timeBlock.Id,
            DayOfWeek = timeBlock.DayOfWeek,
            StartTime = timeBlock.StartTime,
            EndTime = timeBlock.EndTime,
            Reason = timeBlock.Reason,
            IsActive = timeBlock.IsActive
        });
    }

    /// <summary>
    /// Desativa um bloqueio de horário.
    /// </summary>
    [HttpDelete("{id:guid}")]
    public async Task<ActionResult> Deactivate(Guid id)
    {
        var timeBlock = await _timeBlockRepository.GetByIdAsync(id);
        if (timeBlock == null)
            return NotFound(new { message = "Bloqueio não encontrado" });

        timeBlock.IsActive = false;
        timeBlock.UpdatedAt = DateTime.UtcNow;
        await _timeBlockRepository.UpdateAsync(timeBlock);

        return NoContent();
    }

    /// <summary>
    /// Ativa um bloqueio de horário.
    /// </summary>
    [HttpPost("{id:guid}/activate")]
    public async Task<ActionResult> Activate(Guid id)
    {
        var timeBlock = await _timeBlockRepository.GetByIdAsync(id);
        if (timeBlock == null)
            return NotFound(new { message = "Bloqueio não encontrado" });

        timeBlock.IsActive = true;
        timeBlock.UpdatedAt = DateTime.UtcNow;
        await _timeBlockRepository.UpdateAsync(timeBlock);

        return NoContent();
    }
}