using VittaNexo.Domain.Entities;

namespace VittaNexo.Application.Interfaces;

/// <summary>
/// Acesso aos Clientes (estúdios). A tabela de Clientes não tem filtro global por Cliente.
/// </summary>
public interface IClientRepository
{
    Task<Client?> GetByIdAsync(Guid id);
    Task<Client> UpdateAsync(Client client);

    /// <summary>Mensalidades da plataforma de um Cliente, da mais antiga para a mais recente (somente leitura).</summary>
    Task<IReadOnlyList<ClientInvoice>> GetInvoicesAsync(Guid clientId);

    // Gestão de Clientes pelo ADM

    /// <summary>
    /// Grava o Cliente e o Usuário de acesso dele numa única operação.
    /// Retorna false quando o nome de usuário foi gravado por outra requisição ao mesmo tempo
    /// (violação do índice único); nesse caso nada é gravado.
    /// </summary>
    Task<bool> TryCreateWithUserAsync(Client client, User user);

    /// <summary>Todos os Clientes com as mensalidades da plataforma (somente leitura).</summary>
    Task<IReadOnlyList<Client>> GetAllWithInvoicesAsync();

    /// <summary>Usuário com perfil Client vinculado ao Cliente, ou null.</summary>
    Task<User?> GetClientUserAsync(Guid clientId);

    /// <summary>Nome de usuário do acesso de cada Cliente (perfil Client), por Id do Cliente.</summary>
    Task<IReadOnlyDictionary<Guid, string>> GetClientUsernamesAsync();
}
