using VittaNexo.Domain.Entities;

namespace VittaNexo.Application.Interfaces;

/// <summary>
/// Profissionais do Cliente do token (filtro global). Não há exclusão: o Profissional é desativado.
/// </summary>
public interface IProfessionalRepository
{
    /// <param name="isActive">true para ativos, false para inativos, nulo para todos.</param>
    Task<IReadOnlyList<Professional>> GetAllAsync(bool? isActive = null);

    Task<Professional?> GetByIdAsync(Guid id);
    Task<Professional> CreateAsync(Professional professional);
    Task<Professional> UpdateAsync(Professional professional);

    /// <summary>Atividades ativas cujo Responsável_Padrão está entre <paramref name="professionalIds"/>.</summary>
    Task<IReadOnlyList<Activity>> GetActiveActivitiesWithDefaultAsync(IReadOnlyCollection<Guid> professionalIds);

    /// <summary>
    /// Horários de Atividades ativas cujo Responsável próprio está entre <paramref name="professionalIds"/>,
    /// com a Atividade carregada.
    /// </summary>
    Task<IReadOnlyList<AvailableSlot>> GetActiveSlotsWithOwnProfessionalAsync(IReadOnlyCollection<Guid> professionalIds);
}
