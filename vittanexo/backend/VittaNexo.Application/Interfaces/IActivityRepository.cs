using VittaNexo.Domain.Entities;

namespace VittaNexo.Application.Interfaces;

/// <summary>
/// Atividades do Cliente do token (filtro global). Não há exclusão: a Atividade é desativada.
/// </summary>
public interface IActivityRepository
{
    /// <param name="isActive">true para ativas, false para inativas, nulo para todas.</param>
    Task<IReadOnlyList<Activity>> GetAllAsync(bool? isActive = null);

    Task<Activity?> GetByIdAsync(Guid id);
    Task<Activity> CreateAsync(Activity activity);

    /// <summary>
    /// Grava a Atividade e, na mesma gravação, os agendamentos alterados pela troca do
    /// Responsável_Padrão (carregados por <see cref="GetFutureBookingsAsync"/>).
    /// </summary>
    Task<Activity> UpdateAsync(Activity activity, IReadOnlyCollection<Scheduling>? changedBookings = null);

    /// <summary>Quantidade de Horários da grade por Atividade.</summary>
    Task<IReadOnlyDictionary<Guid, int>> CountSlotsByActivityAsync();

    /// <summary>Quantidade de Alunos ativos com Matrícula, por Atividade.</summary>
    Task<IReadOnlyDictionary<Guid, int>> CountActiveEnrolledStudentsByActivityAsync();

    /// <summary>Todos os Horários do Cliente, de todas as Atividades.</summary>
    Task<IReadOnlyList<AvailableSlot>> GetAllSlotsAsync();

    /// <summary>Agendamentos não cancelados da Atividade com data igual ou posterior a <paramref name="fromDate"/>.</summary>
    Task<IReadOnlyList<Scheduling>> GetFutureBookingsAsync(Guid activityId, DateTime fromDate);

    /// <summary>Matrículas do Aluno, com a Atividade carregada.</summary>
    Task<IReadOnlyList<StudentActivity>> GetEnrollmentsWithActivityAsync(Guid studentId);

    /// <summary>Agendamentos do Aluno com data em [<paramref name="fromDate"/>, <paramref name="toDateExclusive"/>).</summary>
    Task<IReadOnlyList<Scheduling>> GetStudentBookingsAsync(Guid studentId, DateTime fromDate, DateTime toDateExclusive);
}
