using VittaNexo.Domain.Entities;

namespace VittaNexo.Application.Services;

/// <summary>Tipo de conflito encontrado na grade de Horários.</summary>
public enum GridConflictKind
{
    /// <summary>Outro Horário da mesma Atividade se sobrepõe no mesmo dia da semana (4.6).</summary>
    SameActivity = 1,

    /// <summary>Outro Horário, de qualquer Atividade, tem o mesmo Responsável efetivo e se sobrepõe (4.8, 4.9).</summary>
    SameProfessional = 2
}

/// <summary>
/// Horário que se quer gravar na grade. <see cref="Id"/> é preenchido na edição, para que o próprio
/// Horário seja ignorado. <see cref="ProfessionalId"/> é o Responsável efetivo do candidato
/// (o próprio ou, sem ele, o padrão da Atividade).
/// </summary>
public sealed record SlotCandidate(
    Guid? Id,
    Guid ActivityId,
    DayOfWeek DayOfWeek,
    TimeSpan Start,
    TimeSpan End,
    Guid? ProfessionalId);

/// <summary>
/// Conflito de grade. <see cref="Slot"/> é o Horário existente em conflito, <see cref="ActivityName"/>
/// é o nome da Atividade dele e <see cref="ProfessionalId"/> é o Responsável em comum (só no
/// conflito de Responsável). Na troca do Responsável_Padrão, <see cref="AffectedSlot"/> é o Horário
/// da Atividade alterada que passaria a conflitar.
/// </summary>
public sealed record GridConflict(
    GridConflictKind Kind,
    AvailableSlot Slot,
    string ActivityName,
    Guid? ProfessionalId,
    AvailableSlot? AffectedSlot = null);

/// <summary>
/// Regras puras das Atividades: lotação e Responsável efetivos, conflitos da grade, escopo dos
/// Bloqueios, Aulas_Futuras afetadas por troca de Responsável e uso semanal por Matrícula.
/// Não acessam o banco: os serviços carregam os dados e chamam estas funções.
/// </summary>
public static class ActivityRules
{
    /// <summary>Lotação_do_Horário: a lotação própria ou, sem ela, a Lotação_Padrão da Atividade (4.4).</summary>
    public static int EffectiveCapacity(AvailableSlot slot, Activity activity)
    {
        ArgumentNullException.ThrowIfNull(slot);
        ArgumentNullException.ThrowIfNull(activity);
        return slot.Capacity ?? activity.DefaultCapacity;
    }

    /// <summary>Responsável do Horário: o próprio ou, sem ele, o Responsável_Padrão da Atividade (4.5).</summary>
    public static Guid? EffectiveProfessional(AvailableSlot slot, Activity activity)
    {
        ArgumentNullException.ThrowIfNull(slot);
        ArgumentNullException.ThrowIfNull(activity);
        return slot.ProfessionalId ?? activity.DefaultProfessionalId;
    }

    /// <summary>Intervalos semiabertos [início, fim) se sobrepõem. Encostar (fim = início) não é sobreposição.</summary>
    public static bool Overlaps(TimeSpan aStart, TimeSpan aEnd, TimeSpan bStart, TimeSpan bEnd) =>
        aStart < bEnd && aEnd > bStart;

    /// <summary>
    /// Primeiro conflito do candidato com a grade, ou nulo. Há conflito com outro Horário do mesmo
    /// dia da semana e intervalo sobreposto quando ele é da mesma Atividade (4.6) ou quando tem o
    /// mesmo Responsável efetivo não nulo (4.8). Horários de Atividades diferentes sem Responsável
    /// em comum não conflitam (4.7). Na edição, o próprio Horário (mesmo Id) é ignorado.
    /// O conflito de mesma Atividade tem prioridade; entre conflitos do mesmo tipo vale o de início mais cedo.
    /// </summary>
    public static GridConflict? FindGridConflict(
        SlotCandidate candidate,
        IEnumerable<AvailableSlot> slots,
        IReadOnlyDictionary<Guid, Activity> activities)
    {
        ArgumentNullException.ThrowIfNull(candidate);
        ArgumentNullException.ThrowIfNull(slots);
        ArgumentNullException.ThrowIfNull(activities);

        var others = slots
            .Where(s => candidate.Id is null || s.Id != candidate.Id.Value)
            .Where(s => s.DayOfWeek == candidate.DayOfWeek
                && Overlaps(candidate.Start, candidate.End, s.StartTime, s.EndTime))
            .OrderBy(s => s.StartTime)
            .ThenBy(s => s.EndTime)
            .ThenBy(s => s.Id)
            .ToList();

        var sameActivity = others.FirstOrDefault(s => s.ActivityId == candidate.ActivityId);
        if (sameActivity is not null)
        {
            return new GridConflict(
                GridConflictKind.SameActivity,
                sameActivity,
                NameOf(sameActivity.ActivityId, activities),
                null);
        }

        if (candidate.ProfessionalId is null)
            return null;

        var sameProfessional = others.FirstOrDefault(s =>
            EffectiveOf(s, activities) == candidate.ProfessionalId);
        return sameProfessional is null
            ? null
            : new GridConflict(
                GridConflictKind.SameProfessional,
                sameProfessional,
                NameOf(sameProfessional.ActivityId, activities),
                candidate.ProfessionalId);
    }

    /// <summary>
    /// Primeiro conflito de Responsável que surgiria ao trocar o Responsável_Padrão da Atividade (4.9).
    /// Os Horários da Atividade sem Responsável próprio passam a ter o novo padrão, e cada um é
    /// comparado com os demais Horários (de qualquer Atividade), já com o novo padrão aplicado.
    /// Sem novo padrão (nulo) não há conflito de Responsável.
    /// </summary>
    public static GridConflict? FindDefaultProfessionalConflict(
        Guid activityId,
        Guid? newDefaultProfessionalId,
        IEnumerable<AvailableSlot> slots,
        IReadOnlyDictionary<Guid, Activity> activities)
    {
        ArgumentNullException.ThrowIfNull(slots);
        ArgumentNullException.ThrowIfNull(activities);

        if (newDefaultProfessionalId is null)
            return null;

        var all = slots.ToList();

        // Responsável efetivo de cada Horário com o novo padrão já aplicado à Atividade alterada.
        Guid? EffectiveAfterChange(AvailableSlot s) =>
            s.ActivityId == activityId
                ? s.ProfessionalId ?? newDefaultProfessionalId
                : EffectiveOf(s, activities);

        var affected = all
            .Where(s => s.ActivityId == activityId && s.ProfessionalId is null)
            .OrderBy(s => s.DayOfWeek)
            .ThenBy(s => s.StartTime)
            .ThenBy(s => s.Id);

        foreach (var slot in affected)
        {
            var conflict = all
                .Where(o => o.Id != slot.Id
                    && o.DayOfWeek == slot.DayOfWeek
                    && Overlaps(slot.StartTime, slot.EndTime, o.StartTime, o.EndTime)
                    && EffectiveAfterChange(o) == newDefaultProfessionalId)
                .OrderBy(o => o.StartTime)
                .ThenBy(o => o.EndTime)
                .ThenBy(o => o.Id)
                .FirstOrDefault();

            if (conflict is not null)
            {
                return new GridConflict(
                    GridConflictKind.SameProfessional,
                    conflict,
                    NameOf(conflict.ActivityId, activities),
                    newDefaultProfessionalId,
                    slot);
            }
        }

        return null;
    }

    /// <summary>
    /// O intervalo está bloqueado quando existe Bloqueio ativo no mesmo dia da semana, sobreposto,
    /// sem Atividade (estúdio inteiro) ou com a mesma Atividade (6.1, 6.2, 6.4).
    /// </summary>
    public static bool IsBlocked(
        DayOfWeek dayOfWeek,
        TimeSpan start,
        TimeSpan end,
        Guid activityId,
        IEnumerable<TimeBlock> blocks)
    {
        ArgumentNullException.ThrowIfNull(blocks);
        return blocks.Any(b =>
            b.IsActive
            && b.DayOfWeek == dayOfWeek
            && (b.ActivityId is null || b.ActivityId == activityId)
            && Overlaps(start, end, b.StartTime, b.EndTime));
    }

    /// <summary>Atalho de <see cref="IsBlocked(DayOfWeek, TimeSpan, TimeSpan, Guid, IEnumerable{TimeBlock})"/> para um Horário da grade.</summary>
    public static bool IsBlocked(AvailableSlot slot, IEnumerable<TimeBlock> blocks)
    {
        ArgumentNullException.ThrowIfNull(slot);
        return IsBlocked(slot.DayOfWeek, slot.StartTime, slot.EndTime, slot.ActivityId, blocks);
    }

    /// <summary>
    /// Aulas_Futuras de um Horário: agendamentos não cancelados da Atividade, no dia da semana do
    /// Horário, com data igual ou posterior a <paramref name="today"/> (Data_Atual) e com o mesmo
    /// intervalo do Horário (5.1, 5.2, 5.3). O agendamento pertence ao Horário pela janela exata,
    /// a mesma regra usada na reserva, que exige início e fim iguais aos de um Horário liberado.
    /// </summary>
    public static IReadOnlyList<Scheduling> AffectedFutureBookings(
        IEnumerable<Scheduling> bookings,
        Guid activityId,
        DayOfWeek dayOfWeek,
        TimeSpan start,
        TimeSpan end,
        DateTime today)
    {
        ArgumentNullException.ThrowIfNull(bookings);
        var todayDate = today.Date;
        return bookings
            .Where(b => b.Status != SchedulingStatus.Cancelled
                && b.ActivityId == activityId
                && b.ScheduledDate.DayOfWeek == dayOfWeek
                && b.StartTime == start
                && b.EndTime == end
                && b.ScheduledDate.Date >= todayDate)
            .ToList();
    }

    /// <summary>
    /// Aulas do Aluno na Atividade dentro da Semana que começa em <paramref name="weekStart"/>
    /// (segunda-feira, ver <see cref="WeekCalendar.StartOfWeek"/>), sem contar as canceladas (7.5).
    /// </summary>
    public static int WeeklyUsage(
        IEnumerable<Scheduling> bookings,
        Guid studentId,
        Guid activityId,
        DateTime weekStart)
    {
        ArgumentNullException.ThrowIfNull(bookings);
        var from = weekStart.Date;
        var to = from.AddDays(7);
        return bookings.Count(b =>
            b.Status != SchedulingStatus.Cancelled
            && b.StudentId == studentId
            && b.ActivityId == activityId
            && b.ScheduledDate.Date >= from
            && b.ScheduledDate.Date < to);
    }

    private static Guid? EffectiveOf(AvailableSlot slot, IReadOnlyDictionary<Guid, Activity> activities) =>
        slot.ProfessionalId
        ?? (activities.TryGetValue(slot.ActivityId, out var activity) ? activity.DefaultProfessionalId : null);

    private static string NameOf(Guid activityId, IReadOnlyDictionary<Guid, Activity> activities) =>
        activities.TryGetValue(activityId, out var activity) ? activity.Name : string.Empty;
}
