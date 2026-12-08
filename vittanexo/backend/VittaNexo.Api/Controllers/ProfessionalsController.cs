using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VittaNexo.Application.DTOs;
using VittaNexo.Application.Services;

namespace VittaNexo.Api.Controllers;

/// <summary>
/// Profissionais do estúdio (somente Cliente): lista, detalhe, cadastro, edição, ativação e desativação.
/// Não existe rota de exclusão (Requisito 2.8).
/// </summary>
[ApiController]
[Route("api/professionals")]
[Authorize(Roles = "Client")]
public class ProfessionalsController : ControllerBase
{
    private readonly IProfessionalService _professionalService;

    public ProfessionalsController(IProfessionalService professionalService)
    {
        _professionalService = professionalService;
    }

    /// <summary>Lista os Profissionais, com as Atividades em que são Responsável padrão.</summary>
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<ProfessionalDto>>> GetList([FromQuery] bool? active) =>
        Ok(await _professionalService.GetListAsync(active));

    [HttpGet("{id:guid}")]
    public Task<ActionResult<ProfessionalDto>> GetById(Guid id) =>
        Run(() => _professionalService.GetByIdAsync(id));

    [HttpPost]
    public async Task<ActionResult<ProfessionalDto>> Create([FromBody] SaveProfessionalRequest request)
    {
        try
        {
            var professional = await _professionalService.CreateAsync(request);
            return CreatedAtAction(nameof(GetById), new { id = professional.Id }, professional);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpPut("{id:guid}")]
    public Task<ActionResult<ProfessionalDto>> Update(Guid id, [FromBody] SaveProfessionalRequest request) =>
        Run(() => _professionalService.UpdateAsync(id, request));

    /// <summary>Desativa o Profissional; recusa com a lista de vínculos se ele ainda for Responsável em Atividade ativa.</summary>
    [HttpPost("{id:guid}/deactivate")]
    public Task<ActionResult<ProfessionalDto>> Deactivate(Guid id) =>
        Run(() => _professionalService.DeactivateAsync(id));

    [HttpPost("{id:guid}/activate")]
    public Task<ActionResult<ProfessionalDto>> Activate(Guid id) =>
        Run(() => _professionalService.ActivateAsync(id));

    private async Task<ActionResult<ProfessionalDto>> Run(Func<Task<ProfessionalDto>> action)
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
