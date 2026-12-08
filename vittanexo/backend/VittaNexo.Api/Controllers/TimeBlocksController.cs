using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VittaNexo.Application.DTOs;
using VittaNexo.Application.Interfaces;
using VittaNexo.Domain.Entities;

namespace VittaNexo.Api.Controllers;

/// <summary>
/// Bloqueios de horário. Sem Atividade, o Bloqueio vale para o estúdio inteiro (6.1); com Atividade,
/// só para ela (6.2).
/// </summary>
[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = "Client")]
public class TimeBlocksController : ControllerBase
{
    public const string ForeignActivityMessage = "Escolha uma atividade do estúdio";
    private const string NotFoundMessage = "Bloqueio não encontrado";

    private readonly ITimeBlockRepository _timeBlockRepository;
    private readonly IActivityRepository _activityRepository;

    public TimeBlocksController(ITimeBlockRepository timeBlockRepository, IActivityRepository activityRepository)
    {
        _timeBlockRepository = timeBlockRepository;
        _activityRepository = activityRepository;
    }

    /// <summary>
    /// Lista todos os bloqueios de horário.
    /// </summary>
    [HttpGet]
    public async Task<ActionResult<IEnumerable<TimeBlockDto>>> GetAll([FromQuery] bool? isActive = null)
    {
        var timeBlocks = await _timeBlockRepository.GetAllAsync(isActive);
        var activityNames = (await _activityRepository.GetAllAsync()).ToDictionary(a => a.Id, a => a.Name);
        return Ok(timeBlocks.Select(t => ToDto(t, activityNames)).ToList());
    }

    /// <summary>
    /// Obtém um bloqueio pelo ID.
    /// </summary>
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<TimeBlockDto>> GetById(Guid id)
    {
        var timeBlock = await _timeBlockRepository.GetByIdAsync(id);
        if (timeBlock == null)
            return NotFound(new { message = NotFoundMessage });

        return Ok(await ToDtoAsync(timeBlock));
    }

    /// <summary>
    /// Cria um novo bloqueio de horário, do estúdio inteiro ou de uma Atividade.
    /// </summary>
    [HttpPost]
    public async Task<ActionResult<TimeBlockDto>> Create([FromBody] CreateTimeBlockRequest request)
    {
        var activityId = NormalizeActivityId(request.ActivityId);
        if (!await BelongsToStudioAsync(activityId))
            return BadRequest(new { message = ForeignActivityMessage });

        var timeBlock = new TimeBlock
        {
            ActivityId = activityId,
            DayOfWeek = request.DayOfWeek,
            StartTime = request.StartTime,
            EndTime = request.EndTime,
            Reason = request.Reason,
            IsActive = true
        };

        timeBlock = await _timeBlockRepository.CreateAsync(timeBlock);

        return CreatedAtAction(nameof(GetById), new { id = timeBlock.Id }, await ToDtoAsync(timeBlock));
    }

    /// <summary>
    /// Atualiza um bloqueio de horário.
    /// </summary>
    [HttpPut("{id:guid}")]
    public async Task<ActionResult<TimeBlockDto>> Update(Guid id, [FromBody] CreateTimeBlockRequest request)
    {
        var timeBlock = await _timeBlockRepository.GetByIdAsync(id);
        if (timeBlock == null)
            return NotFound(new { message = NotFoundMessage });

        var activityId = NormalizeActivityId(request.ActivityId);
        if (!await BelongsToStudioAsync(activityId))
            return BadRequest(new { message = ForeignActivityMessage });

        timeBlock.ActivityId = activityId;
        timeBlock.DayOfWeek = request.DayOfWeek;
        timeBlock.StartTime = request.StartTime;
        timeBlock.EndTime = request.EndTime;
        timeBlock.Reason = request.Reason;
        timeBlock.UpdatedAt = DateTime.UtcNow;

        timeBlock = await _timeBlockRepository.UpdateAsync(timeBlock);

        return Ok(await ToDtoAsync(timeBlock));
    }

    /// <summary>
    /// Desativa um bloqueio de horário.
    /// </summary>
    [HttpDelete("{id:guid}")]
    public async Task<ActionResult> Deactivate(Guid id)
    {
        var timeBlock = await _timeBlockRepository.GetByIdAsync(id);
        if (timeBlock == null)
            return NotFound(new { message = NotFoundMessage });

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
            return NotFound(new { message = NotFoundMessage });

        timeBlock.IsActive = true;
        timeBlock.UpdatedAt = DateTime.UtcNow;
        await _timeBlockRepository.UpdateAsync(timeBlock);

        return NoContent();
    }

    private static Guid? NormalizeActivityId(Guid? activityId) =>
        activityId == Guid.Empty ? null : activityId;

    /// <summary>
    /// Requisito 6.3: a Atividade do Bloqueio tem de ser do Cliente. O filtro global faz a
    /// Atividade de outro Cliente não ser encontrada. Sem Atividade, o Bloqueio é do estúdio inteiro.
    /// </summary>
    private async Task<bool> BelongsToStudioAsync(Guid? activityId) =>
        activityId is null || await _activityRepository.GetByIdAsync(activityId.Value) is not null;

    private async Task<TimeBlockDto> ToDtoAsync(TimeBlock timeBlock)
    {
        var names = new Dictionary<Guid, string>();
        if (timeBlock.ActivityId is { } activityId && await _activityRepository.GetByIdAsync(activityId) is { } activity)
            names[activity.Id] = activity.Name;
        return ToDto(timeBlock, names);
    }

    private static TimeBlockDto ToDto(TimeBlock timeBlock, IReadOnlyDictionary<Guid, string> activityNames) => new()
    {
        Id = timeBlock.Id,
        ActivityId = timeBlock.ActivityId,
        ActivityName = timeBlock.ActivityId is { } id && activityNames.TryGetValue(id, out var name) ? name : null,
        DayOfWeek = timeBlock.DayOfWeek,
        StartTime = timeBlock.StartTime,
        EndTime = timeBlock.EndTime,
        Reason = timeBlock.Reason,
        IsActive = timeBlock.IsActive
    };
}
