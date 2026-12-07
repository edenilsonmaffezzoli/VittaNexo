using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VittaNexo.Application.DTOs;
using VittaNexo.Application.Services;

namespace VittaNexo.Api.Controllers;

/// <summary>
/// Grade semanal de horários liberados para agendamento e lotação de cada horário.
/// </summary>
[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = "Client,Student")]
public class AvailableSlotsController : ControllerBase
{
    private readonly IAvailableSlotService _slotService;

    public AvailableSlotsController(IAvailableSlotService slotService)
    {
        _slotService = slotService;
    }

    /// <summary>
    /// Grade semanal com a lotação padrão e a ocupação futura de cada horário.
    /// </summary>
    [HttpGet]
    [Authorize(Roles = "Client")]
    public async Task<ActionResult<AvailableSlotGridDto>> GetGrid()
    {
        return Ok(await _slotService.GetGridAsync());
    }

    /// <summary>
    /// Libera um novo horário na grade semanal.
    /// </summary>
    [HttpPost]
    [Authorize(Roles = "Client")]
    public async Task<ActionResult<AvailableSlotDto>> Create([FromBody] SaveAvailableSlotRequest request)
    {
        try
        {
            return Ok(await _slotService.CreateAsync(request));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    /// <summary>
    /// Altera um horário. Os agendamentos já marcados são mantidos.
    /// </summary>
    [HttpPut("{id:guid}")]
    [Authorize(Roles = "Client")]
    public async Task<ActionResult<AvailableSlotDto>> Update(Guid id, [FromBody] SaveAvailableSlotRequest request)
    {
        try
        {
            var slot = await _slotService.UpdateAsync(id, request);
            return slot == null ? NotFound(new { message = "Horário não encontrado" }) : Ok(slot);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    /// <summary>
    /// Remove um horário da grade. Os agendamentos já marcados são mantidos.
    /// </summary>
    [HttpDelete("{id:guid}")]
    [Authorize(Roles = "Client")]
    public async Task<ActionResult> Delete(Guid id)
    {
        return await _slotService.DeleteAsync(id) ? NoContent() : NotFound(new { message = "Horário não encontrado" });
    }

    /// <summary>
    /// Define a lotação padrão, usada pelos horários sem lotação própria.
    /// </summary>
    [HttpPut("default-capacity")]
    [Authorize(Roles = "Client")]
    public async Task<ActionResult<DefaultCapacityRequest>> SetDefaultCapacity([FromBody] DefaultCapacityRequest request)
    {
        try
        {
            return Ok(new DefaultCapacityRequest { DefaultCapacity = await _slotService.SetDefaultCapacityAsync(request.DefaultCapacity) });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    /// <summary>
    /// Horários liberados de uma data, com as vagas restantes (sem os nomes de quem marcou).
    /// </summary>
    [HttpGet("day")]
    [Authorize(Roles = "Client,Student")]
    public async Task<ActionResult<IReadOnlyList<DaySlotDto>>> GetDay([FromQuery] DateTime date)
    {
        Guid? studentId = Guid.TryParse(User.FindFirst("studentId")?.Value, out var id) ? id : null;
        return Ok(await _slotService.GetDayAsync(date, studentId));
    }
}
