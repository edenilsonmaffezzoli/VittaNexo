using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;
using System.Globalization;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using VittaNexo.Application.DTOs;
using VittaNexo.Application.Interfaces;
using VittaNexo.Domain.Entities;

namespace VittaNexo.Application.Services;

/// <summary>
/// Nomes das claims próprias do token do VittaNexo (além de NameIdentifier, Name e Role).
/// A claim do Cliente fica em <see cref="TenantClaimTypes.ClientId"/>.
/// </summary>
public static class AuthClaimTypes
{
    public const string StudentId = "studentId";

    /// <summary>Versão dos tokens do usuário (<see cref="User.TokenVersion"/>) no momento da emissão.</summary>
    public const string TokenVersion = "tv";

    /// <summary>
    /// "1" quando o usuário está com troca obrigatória de senha, "0" nos demais casos.
    /// Serve só de dica para o Portal e o App: a regra vale pelo banco.
    /// </summary>
    public const string MustChangePassword = "mcp";
}

public interface IAuthService
{
    Task<LoginResult> AuthenticateAsync(LoginRequest request);
    LoginResponse BuildLoginResponse(User user);
    string GenerateJwtToken(User user);

    /// <summary>
    /// Troca a senha do próprio usuário e devolve um login novo (token com a nova versão e sem troca obrigatória).
    /// Erros de regra saem como <see cref="InvalidOperationException"/> (400); usuário inexistente ou inativo
    /// sai como <see cref="UnauthorizedAccessException"/> (401).
    /// </summary>
    Task<LoginResponse> ChangePasswordAsync(Guid userId, ChangePasswordRequest request);
}

public class AuthService : IAuthService
{
    private readonly IUserRepository _userRepository;
    private readonly IConfiguration _configuration;
    private readonly IAuditLogRepository _auditLogRepository;

    public AuthService(IUserRepository userRepository, IConfiguration configuration, IAuditLogRepository auditLogRepository)
    {
        _userRepository = userRepository;
        _configuration = configuration;
        _auditLogRepository = auditLogRepository;
    }

    public async Task<LoginResponse> ChangePasswordAsync(Guid userId, ChangePasswordRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var user = await _userRepository.GetByIdAsync(userId);
        if (user is not { IsActive: true })
            throw new UnauthorizedAccessException("Sessão inválida");

        var previousMustChange = user.MustChangePassword;

        // Confere a senha atual, valida a nova, grava o hash, desliga a troca obrigatória e invalida os tokens antigos.
        PasswordService.Change(user, request.CurrentPassword, request.NewPassword);
        await _userRepository.UpdateAsync(user);

        // Auditoria sem senha e sem hash: só o autor, o usuário afetado e a data (CreatedAt do log).
        await _auditLogRepository.CreateAsync(new AuditLog
        {
            UserId = user.Id,
            Username = user.Username,
            Operation = AuditOperations.ChangePassword,
            EntityName = nameof(User),
            EntityId = user.Id,
            PreviousValue = JsonSerializer.Serialize(new { MustChangePassword = previousMustChange }),
            NewValue = JsonSerializer.Serialize(new { MustChangePassword = false })
        });

        return BuildLoginResponse(user);
    }

    public async Task<LoginResult> AuthenticateAsync(LoginRequest request)
    {
        var user = await _userRepository.GetByUsernameAsync(request.Username);
        if (user == null || !user.IsActive)
            return LoginResult.Fail(LoginFailureReason.CredenciaisInvalidas);

        if (!PasswordService.Verify(request.Password, user.PasswordHash))
            return LoginResult.Fail(LoginFailureReason.CredenciaisInvalidas);

        // A situação do Cliente só é revelada depois da senha correta.
        // O Client não tem filtro global, então vem carregado mesmo sem Cliente no contexto.
        if (user.ClientId.HasValue && user.Client is not { IsActive: true })
        {
            return LoginResult.Fail(user.Role == UserRole.Student
                ? LoginFailureReason.AlunoDeClienteInativo
                : LoginFailureReason.ClienteInativo);
        }

        return LoginResult.Success(BuildLoginResponse(user));
    }

    public LoginResponse BuildLoginResponse(User user)
    {
        return new LoginResponse
        {
            Token = GenerateJwtToken(user),
            MustChangePassword = user.MustChangePassword,
            ClientId = user.ClientId,
            User = new UserDto
            {
                Id = user.Id,
                Username = user.Username,
                Role = user.Role.ToString(),
                IsActive = user.IsActive,
                CreatedAt = user.CreatedAt,
                StudentId = user.StudentId
            }
        };
    }

    public string GenerateJwtToken(User user)
    {
        var secret = _configuration["Jwt:Secret"];
        if (string.IsNullOrWhiteSpace(secret))
            throw new InvalidOperationException("Jwt:Secret não configurado.");
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new Claim(ClaimTypes.Name, user.Username),
            new Claim(ClaimTypes.Role, user.Role.ToString()),
            new Claim(AuthClaimTypes.StudentId, user.StudentId?.ToString() ?? ""),
            new Claim(TenantClaimTypes.ClientId, user.ClientId?.ToString() ?? ""),
            new Claim(AuthClaimTypes.TokenVersion, user.TokenVersion.ToString(CultureInfo.InvariantCulture)),
            new Claim(AuthClaimTypes.MustChangePassword, user.MustChangePassword ? "1" : "0")
        };

        var token = new JwtSecurityToken(
            issuer: _configuration["Jwt:Issuer"] ?? "VittaNexo",
            audience: _configuration["Jwt:Audience"] ?? "VittaNexo",
            claims: claims,
            expires: DateTime.UtcNow.AddHours(8),
            signingCredentials: credentials
        );

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    /// <summary>Hash BCrypt da senha. Mantido aqui para o seed e o cadastro de alunos.</summary>
    public static string HashPassword(string password) => PasswordService.Hash(password);
}
