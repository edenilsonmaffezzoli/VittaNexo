using VittaNexo.Domain.Entities;

namespace VittaNexo.Application.Interfaces;

public interface ISchedulingRepository
{
    Task<Scheduling?> GetByIdAsync(Guid id);
    Task<IEnumerable<Scheduling>> GetByStudentIdAsync(Guid studentId, DateTime? startDate = null, DateTime? endDate = null);
    /// <summary>
    /// Agenda geral do Cliente, com o Aluno, a Atividade e o Responsável carregados. Os filtros de
    /// Atividade e de Profissional (Responsável gravado na aula) são opcionais (9.4).
    /// </summary>
    Task<IEnumerable<Scheduling>> GetAllAsync(
        DateTime? startDate = null,
        DateTime? endDate = null,
        Guid? studentId = null,
        Guid? activityId = null,
        Guid? professionalId = null);
    Task<IEnumerable<Scheduling>> GetByDateRangeAsync(DateTime startDate, DateTime endDate);
    Task<IEnumerable<Scheduling>> GetBySeriesIdAsync(Guid seriesId);
    /// <summary>
    /// Agendamentos não cancelados da Atividade na data que se sobrepõem ao intervalo (ocupação do
    /// horário, 7.3). Agendamentos de outras Atividades não ocupam vaga.
    /// </summary>
    Task<int> CountActiveInWindowAsync(DateTime date, TimeSpan startTime, TimeSpan endTime, Guid activityId, Guid? excludeId = null);

    /// <summary>O aluno já tem agendamento não cancelado na data que se sobrepõe ao intervalo.</summary>
    Task<bool> StudentHasActiveInWindowAsync(Guid studentId, DateTime date, TimeSpan startTime, TimeSpan endTime, Guid? excludeId = null);

    /// <summary>Agendamentos não cancelados de <paramref name="fromDate"/> em diante (até <paramref name="toDate"/>, se informado).</summary>
    Task<IReadOnlyList<Scheduling>> GetActiveBetweenAsync(DateTime fromDate, DateTime? toDate = null);
    Task<Scheduling> CreateAsync(Scheduling scheduling);
    Task<Scheduling> UpdateAsync(Scheduling scheduling);
    /// <summary>
    /// Agendamentos não cancelados do Aluno na Atividade dentro da Semana que começa em
    /// <paramref name="weekStart"/> (limite semanal da Matrícula, 7.5).
    /// </summary>
    Task<int> GetWeeklyActiveCountAsync(Guid studentId, Guid activityId, DateTime weekStart);
    Task<int> GetWeeklyCancelledCountAsync(Guid studentId, DateTime weekStart);
}