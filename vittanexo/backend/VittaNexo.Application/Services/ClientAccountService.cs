using VittaNexo.Application.DTOs;
using VittaNexo.Application.Interfaces;

namespace VittaNexo.Application.Services;

/// <summary>
/// Conta do próprio Cliente: situação financeira com o VittaNexo, mensalidades em aberto ou atrasadas
/// e uso do limite de alunos. Usado só pelo perfil Client; os Alunos nunca recebem esses dados.
/// </summary>
public interface IClientAccountService
{
    /// <summary>Retorna null quando o Cliente não existe.</summary>
    Task<ClientAccountDto?> GetAsync(Guid clientId);
}

public class ClientAccountService : IClientAccountService
{
    private readonly IClientRepository _clientRepository;
    private readonly IStudentRepository _studentRepository;
    private readonly TimeProvider _timeProvider;

    public ClientAccountService(
        IClientRepository clientRepository,
        IStudentRepository studentRepository,
        TimeProvider timeProvider)
    {
        _clientRepository = clientRepository;
        _studentRepository = studentRepository;
        _timeProvider = timeProvider;
    }

    public async Task<ClientAccountDto?> GetAsync(Guid clientId)
    {
        var client = await _clientRepository.GetByIdAsync(clientId);
        if (client == null) return null;

        var today = BillingRules.Today(_timeProvider);
        var invoices = await _clientRepository.GetInvoicesAsync(clientId);
        var activeStudents = await _studentRepository.CountActiveForClientAsync(clientId);

        return new ClientAccountDto
        {
            TradeName = client.TradeName,
            Situation = BillingRules.ClientSituation(invoices, today).ToString(),
            ActiveStudents = activeStudents,
            MaxStudents = client.MaxStudents,
            Invoices = invoices
                .OrderBy(i => i.Year).ThenBy(i => i.Month)
                .Select(i => ClientInvoiceDto.From(i, today))
                .Where(dto => dto.Status != nameof(ClientInvoiceStatus.Paga))
                .ToList()
        };
    }
}
