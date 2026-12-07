using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VittaNexo.Application.DTOs;
using VittaNexo.Application.Interfaces;
using VittaNexo.Application.Services;

namespace VittaNexo.Api.Controllers;

/// <summary>
/// Conta do Cliente logado. Somente o perfil Client: Alunos e ADM recebem 403.
/// </summary>
[ApiController]
[Route("api/client")]
[Authorize(Roles = "Client")]
public class ClientAccountController : ControllerBase
{
    private readonly IClientAccountService _accountService;
    private readonly ITenantContext _tenant;

    public ClientAccountController(IClientAccountService accountService, ITenantContext tenant)
    {
        _accountService = accountService;
        _tenant = tenant;
    }

    /// <summary>
    /// Situação financeira com o VittaNexo, mensalidades em aberto ou atrasadas e uso do limite de alunos.
    /// </summary>
    [HttpGet("me")]
    public async Task<ActionResult<ClientAccountDto>> GetMe()
    {
        if (_tenant.ClientId is not Guid clientId)
            return NotFound(new { message = "Cliente não encontrado" });

        var account = await _accountService.GetAsync(clientId);
        if (account == null)
            return NotFound(new { message = "Cliente não encontrado" });

        return Ok(account);
    }
}
