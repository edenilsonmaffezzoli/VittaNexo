namespace VittaNexo.Domain.Entities;

/// <summary>
/// Registro que pertence a um único Cliente (estúdio). As consultas do estúdio
/// enxergam somente os registros do Cliente do token.
/// </summary>
public interface ITenantOwned
{
    Guid ClientId { get; set; }
}
