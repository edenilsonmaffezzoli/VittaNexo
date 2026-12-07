using VittaNexo.Application.Interfaces;

namespace VittaNexo.Api.Tenancy;

/// <summary>
/// Lê o Cliente da claim "clientId" do usuário autenticado. Sem requisição, sem usuário
/// autenticado ou com claim vazia ou inválida, o Cliente fica nulo.
/// </summary>
public sealed class ClaimsTenantContext : ITenantContext
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    public ClaimsTenantContext(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    public Guid? ClientId
    {
        get
        {
            var user = _httpContextAccessor.HttpContext?.User;
            if (user?.Identity?.IsAuthenticated != true)
                return null;

            var value = user.FindFirst(TenantClaimTypes.ClientId)?.Value;
            return Guid.TryParse(value, out var clientId) && clientId != Guid.Empty ? clientId : null;
        }
    }
}
