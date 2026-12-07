namespace VittaNexo.Application.Interfaces;

/// <summary>
/// Cliente (estúdio) da requisição atual, lido da claim <see cref="TenantClaimTypes.ClientId"/> do token.
/// Fica nulo para o ADM, para requisições anônimas e para rotinas sem usuário (seed, design-time).
/// Com ClientId nulo, as consultas das tabelas do estúdio não retornam nenhum registro.
/// </summary>
public interface ITenantContext
{
    Guid? ClientId { get; }
}

/// <summary>
/// Nomes das claims do token ligadas ao Cliente.
/// </summary>
public static class TenantClaimTypes
{
    public const string ClientId = "clientId";
}

/// <summary>
/// Contexto com Cliente fixo, para testes e rotinas fora de uma requisição HTTP.
/// </summary>
public sealed class FixedTenantContext : ITenantContext
{
    public static readonly FixedTenantContext None = new(null);

    public FixedTenantContext(Guid? clientId)
    {
        ClientId = clientId;
    }

    public Guid? ClientId { get; }
}
