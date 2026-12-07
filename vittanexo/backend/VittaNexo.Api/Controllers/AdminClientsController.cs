using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VittaNexo.Application.DTOs;
using VittaNexo.Application.Services;

namespace VittaNexo.Api.Controllers;

/// <summary>
/// Gestão dos Clientes (somente ADM): lista, detalhe, cadastro, edição, ativação e redefinição de senha.
/// </summary>
[ApiController]
[Route("api/admin/clients")]
[Authorize(Roles = "Admin")]
public class AdminClientsController : ControllerBase
{
    private readonly IClientService _clientService;

    public AdminClientsController(IClientService clientService)
    {
        _clientService = clientService;
    }

    /// <summary>
    /// Lista os Clientes. <paramref name="search"/> procura no nome fantasia, responsável, e-mail ou
    /// nome de usuário; <paramref name="situation"/> aceita EmDia, EmAberto ou Atrasado.
    /// </summary>
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<ClientListItemDto>>> GetList(
        [FromQuery] string? search, [FromQuery] string? situation, [FromQuery] bool? active)
    {
        try
        {
            return Ok(await _clientService.GetListAsync(search, situation, active));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    /// <summary>Detalhe do Cliente com o histórico de mensalidades, do mais recente para o mais antigo.</summary>
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ClientDetailDto>> GetById(Guid id)
    {
        try
        {
            return Ok(await _clientService.GetDetailAsync(id));
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { message = ex.Message });
        }
    }

    /// <summary>Cadastra o Cliente, o Usuário de acesso com senha provisória e a mensalidade do mês.</summary>
    [HttpPost]
    public async Task<ActionResult<ClientDetailDto>> Create([FromBody] CreateClientRequest request)
    {
        try
        {
            var client = await _clientService.CreateAsync(request);
            return CreatedAtAction(nameof(GetById), new { id = client.Id }, client);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    /// <summary>Edita os Dados_do_Cliente, sem alterar o Usuário nem a senha.</summary>
    [HttpPut("{id:guid}")]
    public Task<ActionResult<ClientDetailDto>> Update(Guid id, [FromBody] UpdateClientRequest request) =>
        Run(() => _clientService.UpdateAsync(id, request));

    /// <summary>Desativa o Cliente: ele e os Alunos dele perdem o acesso; os registros são mantidos.</summary>
    [HttpPost("{id:guid}/deactivate")]
    public Task<ActionResult<ClientDetailDto>> Deactivate(Guid id) =>
        Run(() => _clientService.DeactivateAsync(id));

    /// <summary>Reativa o Cliente e gera a mensalidade do mês atual, se ainda não existir.</summary>
    [HttpPost("{id:guid}/activate")]
    public Task<ActionResult<ClientDetailDto>> Activate(Guid id) =>
        Run(() => _clientService.ActivateAsync(id));

    /// <summary>Redefine a senha do Cliente com uma senha provisória; os tokens anteriores deixam de valer.</summary>
    [HttpPut("{id:guid}/password")]
    public async Task<IActionResult> ResetPassword(Guid id, [FromBody] ResetClientPasswordRequest request)
    {
        try
        {
            await _clientService.ResetPasswordAsync(id, request?.TemporaryPassword);
            return NoContent();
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

    private async Task<ActionResult<ClientDetailDto>> Run(Func<Task<ClientDetailDto>> action)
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
