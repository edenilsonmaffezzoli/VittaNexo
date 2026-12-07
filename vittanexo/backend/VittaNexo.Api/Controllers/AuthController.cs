using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VittaNexo.Api.Middleware;
using VittaNexo.Application.DTOs;
using VittaNexo.Application.Interfaces;
using VittaNexo.Application.Services;

namespace VittaNexo.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    /// <summary>Código de erro usado pelo Portal e pelo App para encerrar a sessão de Cliente inativo.</summary>
    public const string ClienteInativoCode = AccountStatusErrors.ClienteInativoCode;

    private readonly IAuthService _authService;

    public AuthController(IAuthService authService)
    {
        _authService = authService;
    }

    /// <summary>
    /// Autentica o usuário e retorna um token JWT.
    /// </summary>
    [HttpPost("login")]
    [ProducesResponseType(typeof(LoginResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<LoginResponse>> Login([FromBody] LoginRequest request)
    {
        var result = await _authService.AuthenticateAsync(request);

        return result.Failure switch
        {
            LoginFailureReason.None when result.Response != null => Ok(result.Response),
            LoginFailureReason.ClienteInativo => StatusCode(StatusCodes.Status403Forbidden, new
            {
                code = ClienteInativoCode,
                message = AccountStatusErrors.ClienteInativoClientMessage
            }),
            LoginFailureReason.AlunoDeClienteInativo => StatusCode(StatusCodes.Status403Forbidden, new
            {
                code = ClienteInativoCode,
                message = AccountStatusErrors.ClienteInativoStudentMessage
            }),
            _ => Unauthorized(new { message = "Usuário ou senha inválidos" })
        };
    }

    /// <summary>
    /// Troca a senha do usuário autenticado (obrigatória ou voluntária) e retorna um login novo.
    /// É a única rota liberada enquanto o usuário está com troca obrigatória de senha.
    /// </summary>
    [Authorize]
    [HttpPost("change-password")]
    [ProducesResponseType(typeof(LoginResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<LoginResponse>> ChangePassword([FromBody] ChangePasswordRequest request)
    {
        if (!Guid.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var userId))
            return Unauthorized(new { code = AccountStatusErrors.SessaoInvalidaCode, message = AccountStatusErrors.SessaoInvalidaMessage });

        try
        {
            return Ok(await _authService.ChangePasswordAsync(userId, request));
        }
        catch (UnauthorizedAccessException)
        {
            return Unauthorized(new { code = AccountStatusErrors.SessaoInvalidaCode, message = AccountStatusErrors.SessaoInvalidaMessage });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }
}