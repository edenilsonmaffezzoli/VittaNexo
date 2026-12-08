using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VittaNexo.Application.DTOs;
using VittaNexo.Application.Services;

namespace VittaNexo.Api.Controllers;

/// <summary>
/// Grade semanal de horários liberados de cada Atividade, com a lotação e o Responsável de cada horário.
/// </summary>
[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = "Client,Student")]
public class AvailableSlotsController : ControllerBase
{
    public const string ActivityRequiredMessage = "Informe a atividade";
    private const string SlotNotFoundMessage = "Horário não encontrado";

    private readonly IAvailableSlotService _slotService;

    public AvailableSlotsController(IAvailableSlotService slotService)
    {
        _slotService = slotService;
    }

    /// <summary>
    /// Grade semanal de uma Atividade, com os padrões dela e a ocupação futura de cada horário.
    /// </summary>
    [HttpGet]
    [Authorize(Roles = "Client")]
    public async Task<ActionResult<AvailableSlotGridDto>> GetGrid([FromQuery] Guid? activityId)
    {
        if (activityId is null || activityId == Guid.Empty)
            return BadRequest(new { message = ActivityRequiredMessage });

        return await Run(() => _slotService.GetGridAsync(activityId.Value));
    }

    /// <summary>
    /// Libera um novo horário na grade de uma Atividade ativa.
    /// </summary>
    [HttpPost]
    [Authorize(Roles = "Client")]
    public Task<ActionResult<AvailableSlotDto>> Create([FromBody] SaveAvailableSlotRequest request) =>
        Run(() => _slotService.CreateAsync(request));

    /// <summary>
    /// Altera um horário. Os agendamentos já marcados são mantidos; a troca do Responsável
    /// próprio passa as Aulas_Futuras do horário para o novo Responsável.
    /// </summary>
    [HttpPut("{id:guid}")]
    [Authorize(Roles = "Client")]
    public async Task<ActionResult<AvailableSlotDto>> Update(Guid id, [FromBody] SaveAvailableSlotRequest request)
    {
        try
        {
            var slot = await _slotService.UpdateAsync(id, request);
            return slot == null ? NotFound(new { message = SlotNotFoundMessage }) : Ok(slot);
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
        return await _slotService.DeleteAsync(id) ? NoContent() : NotFound(new { message = SlotNotFoundMessage });
    }

    /// <summary>
    /// Quantas Aulas_Futuras passariam para outro Responsável se o Responsável próprio do horário
    /// fosse o Profissional informado (vazio: volta a valer o padrão da Atividade).
    /// </summary>
    [HttpGet("{id:guid}/professional-change-preview")]
    [Authorize(Roles = "Client")]
    public async Task<ActionResult<ProfessionalChangePreviewDto>> PreviewProfessionalChange(Guid id, [FromQuery] Guid? professionalId)
    {
        var preview = await _slotService.PreviewProfessionalChangeAsync(id, professionalId);
        return preview == null ? NotFound(new { message = SlotNotFoundMessage }) : Ok(preview);
    }

    /// <summary>
    /// Horários de uma Atividade numa data, com as vagas restantes (sem os nomes de quem marcou).
    /// O Aluno sem Matrícula na Atividade recebe 400 "Você não está matriculado nesta atividade".
    /// </summary>
    [HttpGet("day")]
    [Authorize(Roles = "Client,Student")]
    public async Task<ActionResult<IReadOnlyList<DaySlotDto>>> GetDay([FromQuery] DateTime date, [FromQuery] Guid? activityId)
    {
        if (activityId is null || activityId == Guid.Empty)
            return BadRequest(new { message = ActivityRequiredMessage });

        Guid? studentId = Guid.TryParse(User.FindFirst(AuthClaimTypes.StudentId)?.Value, out var id) ? id : null;
        // Requisito 10.4: o Aluno só vê os Horários das Atividades em que tem Matrícula
        var requireEnrollment = User.IsInRole("Student");
        return await Run(() => _slotService.GetDayAsync(date, activityId.Value, studentId, requireEnrollment));
    }

    private async Task<ActionResult<T>> Run<T>(Func<Task<T>> action)
    {
        try
        {
            return Ok(await action());
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { message = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }
}
