using Microsoft.AspNetCore.Mvc;
using VittaNexo.Application.DTOs;
using VittaNexo.Application.Interfaces;
using VittaNexo.Application.Services;

namespace VittaNexo.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    private readonly IAuthService _authService;

    public AuthController(IAuthService authService)
    {
        _authService = authService;
    }

    /// <summary>
    /// Autentica o usuário e retorna um token JWT.
    /// </summary>
    [HttpPost("login")]
    public async Task<ActionResult<LoginResponse>> Login([FromBody] LoginRequest request)
    {
        var result = await _authService.AuthenticateAsync(request);
        if (result == null)
            return Unauthorized(new { message = "Usuário ou senha inválidos" });

        return Ok(result);
    }
}