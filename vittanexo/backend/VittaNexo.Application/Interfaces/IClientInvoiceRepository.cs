using VittaNexo.Domain.Entities;

namespace VittaNexo.Application.Interfaces;

/// <summary>
/// Acesso às mensalidades da plataforma (ClientInvoices). A tabela não tem filtro global por Cliente:
/// só o ADM usa estas operações.
/// </summary>
public interface IClientInvoiceRepository
{
    Task<ClientInvoice?> GetByIdAsync(Guid id);
    Task<ClientInvoice?> GetByClientYearMonthAsync(Guid clientId, int year, int month);

    /// <summary>Mensalidades de um Cliente, da mais recente para a mais antiga.</summary>
    Task<IReadOnlyList<ClientInvoice>> GetByClientAsync(Guid clientId);

    /// <summary>Clientes ativos que ainda não têm a mensalidade do ano e mês informados.</summary>
    Task<IReadOnlyList<Client>> GetActiveClientsWithoutInvoiceAsync(int year, int month);

    /// <summary>
    /// Grava a mensalidade nova. Retorna false, sem gravar, quando já existe uma do mesmo
    /// Cliente, ano e mês (violação do índice único, por exemplo em duas chamadas simultâneas).
    /// </summary>
    Task<bool> TryAddAsync(ClientInvoice invoice);

    Task<ClientInvoice> UpdateAsync(ClientInvoice invoice);
}
