using VittaNexo.Domain.Entities;

namespace VittaNexo.Application.Interfaces;

public interface ISchedulingRepository
{
    Task<Scheduling?> GetByIdAsync(Guid id);
    Task<IEnumerable<Scheduling>> GetByStudentIdAsync(Guid studentId, DateTime? startDate = null, DateTime? endDate = null);
    Task<IEnumerable<Scheduling>> GetAllAsync(DateTime? startDate = null, DateTime? endDate = null, Guid? studentId = null);
    Task<IEnumerable<Scheduling>> GetByDateRangeAsync(DateTime startDate, DateTime endDate);
    Task<IEnumerable<Scheduling>> GetBySeriesIdAsync(Guid seriesId);
    /// <summary>Agendamentos não cancelados na data que se sobrepõem ao intervalo (ocupação do horário).</summary>
    Task<int> CountActiveInWindowAsync(DateTime date, TimeSpan startTime, TimeSpan endTime, Guid? excludeId = null);

    /// <summary>O aluno já tem agendamento não cancelado na data que se sobrepõe ao intervalo.</summary>
    Task<bool> StudentHasActiveInWindowAsync(Guid studentId, DateTime date, TimeSpan startTime, TimeSpan endTime, Guid? excludeId = null);

    /// <summary>Agendamentos não cancelados de <paramref name="fromDate"/> em diante (até <paramref name="toDate"/>, se informado).</summary>
    Task<IReadOnlyList<Scheduling>> GetActiveBetweenAsync(DateTime fromDate, DateTime? toDate = null);
    Task<Scheduling> CreateAsync(Scheduling scheduling);
    Task<Scheduling> UpdateAsync(Scheduling scheduling);
    Task<int> GetWeeklyScheduledCountAsync(Guid studentId, DateTime weekStart);
    Task<int> GetWeeklyCancelledCountAsync(Guid studentId, DateTime weekStart);
}