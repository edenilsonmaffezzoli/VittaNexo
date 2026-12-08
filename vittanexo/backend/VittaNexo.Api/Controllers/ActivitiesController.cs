using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VittaNexo.Application.DTOs;
using VittaNexo.Application.Services;

namespace VittaNexo.Api.Controllers;

/// <summary>
/// Atividades do estúdio. O Cliente lista, cadastra, edita, ativa e desativa; o Aluno só consulta
/// as próprias Atividades com Matrícula (<c>GET /api/activities/mine</c>, Requisito 10.4).
/// Não existe rota de exclusão (Requisito 1.11).
/// </summary>
[ApiController]
[Route("api/activities")]
[Authorize(Roles = "Client,Student")]
public class ActivitiesController : ControllerBase
{
    private readonly IActivityService _activityService;

    public ActivitiesController(IActivityService activityService)
    {
        _activityService = activityService;
    }

    /// <summary>Lista as Atividades, com a quantidade de Horários e de Alunos ativos matriculados.</summary>
    [HttpGet]
    [Authorize(Roles = "Client")]
    public async Task<ActionResult<IReadOnlyList<ActivityDto>>> GetList([FromQuery] bool? active) =>
        Ok(await _activityService.GetListAsync(active));

    /// <summary>Atividades ativas em que o Aluno logado tem Matrícula, com as aulas usadas e restantes na semana.</summary>
    [HttpGet("mine")]
    [Authorize(Roles = "Student")]
    public async Task<ActionResult<IReadOnlyList<MyActivityDto>>> GetMine()
    {
        if (!Guid.TryParse(User.FindFirst(AuthClaimTypes.StudentId)?.Value, out var studentId))
            return BadRequest(new { message = "Aluno não encontrado para este usuário" });

        return Ok(await _activityService.GetMineAsync(studentId));
    }

    [HttpGet("{id:guid}")]
    [Authorize(Roles = "Client")]
    public Task<ActionResult<ActivityDto>> GetById(Guid id) =>
        Run(() => _activityService.GetByIdAsync(id));

    [HttpPost]
    [Authorize(Roles = "Client")]
    public async Task<ActionResult<ActivityDto>> Create([FromBody] SaveActivityRequest request)
    {
        try
        {
            var activity = await _activityService.CreateAsync(request);
            return CreatedAtAction(nameof(GetById), new { id = activity.Id }, activity);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    /// <summary>Edita a Atividade. A troca do Responsável padrão passa as Aulas_Futuras para o novo Profissional.</summary>
    [HttpPut("{id:guid}")]
    [Authorize(Roles = "Client")]
    public Task<ActionResult<ActivityDto>> Update(Guid id, [FromBody] SaveActivityRequest request) =>
        Run(() => _activityService.UpdateAsync(id, request));

    /// <summary>Desativa a Atividade; Horários, Matrículas e agendamentos são mantidos.</summary>
    [HttpPost("{id:guid}/deactivate")]
    [Authorize(Roles = "Client")]
    public Task<ActionResult<ActivityDto>> Deactivate(Guid id) =>
        Run(() => _activityService.DeactivateAsync(id));

    [HttpPost("{id:guid}/activate")]
    [Authorize(Roles = "Client")]
    public Task<ActionResult<ActivityDto>> Activate(Guid id) =>
        Run(() => _activityService.ActivateAsync(id));

    /// <summary>Quantas Aulas_Futuras passariam para o Profissional informado (vazio: "A definir").</summary>
    [HttpGet("{id:guid}/professional-change-preview")]
    [Authorize(Roles = "Client")]
    public Task<ActionResult<ProfessionalChangePreviewDto>> PreviewProfessionalChange(Guid id, [FromQuery] Guid? professionalId) =>
        Run(() => _activityService.PreviewProfessionalChangeAsync(id, professionalId == Guid.Empty ? null : professionalId));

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
