using VittaNexo.Domain.Entities;

namespace VittaNexo.Application.Interfaces;

/// <summary>
/// Leitura sem rastreamento dos dados do Painel do ADM. Clientes e mensalidades da plataforma
/// não têm filtro global por Cliente.
/// </summary>
public interface IAdminDashboardReadRepository
{
    Task<IReadOnlyList<Client>> GetAllClientsAsync();
    Task<IReadOnlyList<ClientInvoice>> GetAllInvoicesAsync();
}
