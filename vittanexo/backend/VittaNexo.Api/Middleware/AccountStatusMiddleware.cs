using System.Globalization;
using System.Security.Claims;
using VittaNexo.Application.Interfaces;
using VittaNexo.Application.Services;
using VittaNexo.Domain.Entities;

namespace VittaNexo.Api.Middleware;

/// <summary>
/// Confere no banco, a cada requisição autenticada, se a conta ainda pode usar o sistema.
/// Roda depois de <c>UseAuthentication</c> e antes de <c>UseAuthorization</c>.
/// <list type="bullet">
/// <item>401 <c>SESSAO_INVALIDA</c>: usuário removido ou inativo, ou versão do token (<c>tv</c>) diferente da do banco.</item>
/// <item>403 <c>CLIENTE_INATIVO</c>: o Cliente do usuário (Cliente ou Aluno) está desativado.</item>
/// <item>403 <c>TROCA_DE_SENHA_OBRIGATORIA</c>: troca obrigatória pendente, fora de <c>POST /api/auth/change-password</c>.</item>
/// </list>
/// Requisições sem autenticação, <c>/health</c> e <c>/swagger</c> passam direto.
/// </summary>
public sealed class AccountStatusMiddleware
{
    /// <summary>Única rota liberada enquanto o usuário está com troca obrigatória de senha.</summary>
    public const string ChangePasswordPath = "/api/auth/change-password";

    private static readonly PathString[] IgnoredPrefixes = ["/health", "/swagger"];

    private readonly RequestDelegate _next;

    public AccountStatusMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    // O repositório é scoped: entra pelo InvokeAsync, não pelo construtor.
    public async Task InvokeAsync(HttpContext context, IUserRepository userRepository)
    {
        var principal = context.User;
        if (principal.Identity?.IsAuthenticated != true || IsIgnoredPath(context.Request.Path))
        {
            await _next(context);
            return;
        }

        if (!Guid.TryParse(principal.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var userId))
        {
            await WriteErrorAsync(context, StatusCodes.Status401Unauthorized,
                AccountStatusErrors.SessaoInvalidaCode, AccountStatusErrors.SessaoInvalidaMessage);
            return;
        }

        var user = await userRepository.GetByIdAsync(userId);
        if (user is not { IsActive: true } || !HasCurrentTokenVersion(principal, user))
        {
            await WriteErrorAsync(context, StatusCodes.Status401Unauthorized,
                AccountStatusErrors.SessaoInvalidaCode, AccountStatusErrors.SessaoInvalidaMessage);
            return;
        }

        // Mesma regra do login: Cliente não carregado conta como inativo.
        if (user.ClientId.HasValue && user.Client is not { IsActive: true })
        {
            var message = user.Role == UserRole.Student
                ? AccountStatusErrors.ClienteInativoStudentMessage
                : AccountStatusErrors.ClienteInativoClientMessage;
            await WriteErrorAsync(context, StatusCodes.Status403Forbidden,
                AccountStatusErrors.ClienteInativoCode, message);
            return;
        }

        // A troca obrigatória vale pelo banco; a claim "mcp" é só dica para o Portal e o App.
        if (user.MustChangePassword && !IsChangePasswordRequest(context.Request))
        {
            await WriteErrorAsync(context, StatusCodes.Status403Forbidden,
                AccountStatusErrors.TrocaDeSenhaObrigatoriaCode, AccountStatusErrors.TrocaDeSenhaObrigatoriaMessage);
            return;
        }

        await _next(context);
    }

    private static bool IsIgnoredPath(PathString path) =>
        IgnoredPrefixes.Any(prefix => path.StartsWithSegments(prefix, StringComparison.OrdinalIgnoreCase));

    private static bool HasCurrentTokenVersion(ClaimsPrincipal principal, User user)
    {
        var value = principal.FindFirst(AuthClaimTypes.TokenVersion)?.Value;
        return int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var tokenVersion)
            && tokenVersion == user.TokenVersion;
    }

    private static bool IsChangePasswordRequest(HttpRequest request) =>
        HttpMethods.IsPost(request.Method)
        && string.Equals(request.Path.Value?.TrimEnd('/'), ChangePasswordPath, StringComparison.OrdinalIgnoreCase);

    private static Task WriteErrorAsync(HttpContext context, int statusCode, string code, string message)
    {
        context.Response.StatusCode = statusCode;
        return context.Response.WriteAsJsonAsync(new { code, message });
    }
}
