using VittaNexo.Domain.Entities;

namespace VittaNexo.Application.Interfaces;

public interface IAvailableSlotRepository
{
    /// <summary>Horários do Cliente, com a Atividade carregada. Com <paramref name="activityId"/>, só os dessa Atividade.</summary>
    Task<IReadOnlyList<AvailableSlot>> GetAllAsync(Guid? activityId = null);

    /// <summary>Horários de uma Atividade num dia da semana, com a Atividade carregada.</summary>
    Task<IReadOnlyList<AvailableSlot>> GetByDayAsync(DayOfWeek dayOfWeek, Guid activityId);

    Task<AvailableSlot?> GetByIdAsync(Guid id);

    /// <summary>
    /// Horário da Atividade com exatamente este dia, início e fim, com a Atividade (e o
    /// Responsável_Padrão dela) e o Responsável próprio carregados.
    /// </summary>
    Task<AvailableSlot?> FindAsync(Guid activityId, DayOfWeek dayOfWeek, TimeSpan startTime, TimeSpan endTime);

    /// <summary>Primeiro horário do mesmo dia que se sobrepõe ao intervalo informado, de qualquer Atividade.</summary>
    Task<AvailableSlot?> FindOverlapAsync(DayOfWeek dayOfWeek, TimeSpan startTime, TimeSpan endTime, Guid? excludeId = null);

    Task<AvailableSlot> CreateAsync(AvailableSlot slot);

    /// <summary>
    /// Grava o Horário e, na mesma gravação, os agendamentos alterados pela troca do Responsável
    /// próprio (carregados por <see cref="IActivityRepository.GetFutureBookingsAsync"/>).
    /// </summary>
    Task<AvailableSlot> UpdateAsync(AvailableSlot slot, IReadOnlyCollection<Scheduling>? changedBookings = null);

    Task DeleteAsync(AvailableSlot slot);
}

public interface ISettingRepository
{
    Task<string?> GetValueAsync(string key);
    Task SetValueAsync(string key, string value);
}
