using VittaNexo.Domain.Entities;

namespace VittaNexo.Application.Interfaces;

public interface ITimeBlockRepository
{
    Task<TimeBlock?> GetByIdAsync(Guid id);
    Task<IEnumerable<TimeBlock>> GetAllAsync(bool? isActive = null);
    Task<IEnumerable<TimeBlock>> GetByDayOfWeekAsync(DayOfWeek dayOfWeek, bool? isActive = null);
    /// <summary>
    /// Existe Bloqueio ativo no dia da semana, sobreposto ao intervalo, sem Atividade (estúdio inteiro)
    /// ou com a Atividade informada (6.4).
    /// </summary>
    Task<bool> IsTimeBlockedAsync(DayOfWeek dayOfWeek, TimeSpan startTime, TimeSpan endTime, Guid activityId);
    Task<TimeBlock> CreateAsync(TimeBlock timeBlock);
    Task<TimeBlock> UpdateAsync(TimeBlock timeBlock);
    Task<bool> ExistsAsync(Guid id);
}