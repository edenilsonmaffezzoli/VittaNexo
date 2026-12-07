using VittaNexo.Application.DTOs;
using VittaNexo.Application.Interfaces;

namespace VittaNexo.Application.Services;

public interface IAdminDashboardService
{
    /// <summary>Painel do ADM para o período de 6 ou 12 meses terminando no mês da Data_Atual.</summary>
    Task<AdminDashboardDto> GetAsync(int months);
}

/// <summary>Carrega os dados do Painel do ADM e delega as contas ao <see cref="DashboardCalculator"/>.</summary>
public class AdminDashboardService : IAdminDashboardService
{
    private readonly IAdminDashboardReadRepository _readRepository;
    private readonly IStudentRepository _studentRepository;
    private readonly TimeProvider _timeProvider;

    public AdminDashboardService(
        IAdminDashboardReadRepository readRepository,
        IStudentRepository studentRepository,
        TimeProvider timeProvider)
    {
        _readRepository = readRepository;
        _studentRepository = studentRepository;
        _timeProvider = timeProvider;
    }

    public async Task<AdminDashboardDto> GetAsync(int months)
    {
        if (!DashboardCalculator.IsValidPeriod(months))
            throw new ArgumentOutOfRangeException(nameof(months), months, "Período inválido. Use 6 ou 12 meses");

        // Consultas em sequência: o DbContext não aceita operações simultâneas
        var clients = await _readRepository.GetAllClientsAsync();
        var invoices = await _readRepository.GetAllInvoicesAsync();
        var activeStudents = await _studentRepository.CountActiveByClientAsync();

        return DashboardCalculator.Build(clients, invoices, activeStudents, BillingRules.Today(_timeProvider), months);
    }
}
