using VittaNexo.Domain.Entities;

namespace VittaNexo.Application.Interfaces;

public interface IStudentRepository
{
    Task<Student?> GetByIdAsync(Guid id);
    Task<Student?> GetByUserIdAsync(Guid userId);
    Task<IEnumerable<Student>> GetAllAsync(bool? isActive = null);
    Task<IEnumerable<Student>> GetWithPendingPaymentsAsync();
    Task<Student> CreateAsync(Student student);
    Task<Student> UpdateAsync(Student student);
    Task<bool> ExistsAsync(Guid id);

    // Consultas agregadas do ADM: ignoram o filtro por Cliente e retornam só contagens,
    // sem expor registros de Alunos.

    /// <summary>Alunos ativos por Cliente. Clientes sem Aluno ativo não aparecem.</summary>
    Task<IReadOnlyDictionary<Guid, int>> CountActiveByClientAsync();

    /// <summary>Alunos ativos de um Cliente.</summary>
    Task<int> CountActiveForClientAsync(Guid clientId);
}