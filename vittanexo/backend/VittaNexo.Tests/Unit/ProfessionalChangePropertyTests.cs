using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;
using Microsoft.EntityFrameworkCore;
using VittaNexo.Application.DTOs;
using VittaNexo.Application.Interfaces;
using VittaNexo.Application.Services;
using VittaNexo.Domain.Entities;
using VittaNexo.Infrastructure.Data;
using VittaNexo.Infrastructure.Repositories;

namespace VittaNexo.Tests.Unit;

/// <summary>
/// Teste de propriedade da troca de Responsável (Requisitos 5.1, 5.2 e 5.3): sequências de trocas do
/// Responsável próprio de um Horário (<see cref="AvailableSlotService.UpdateAsync"/>) e do
/// Responsável_Padrão de uma Atividade (<see cref="ActivityService.UpdateAsync"/>), com EF InMemory e
/// os repositórios reais, comparadas com um modelo de referência independente.
/// <para>
/// A grade gerada nunca tem sobreposição: o Horário de índice i fica sempre dentro da hora
/// 06:00 + i, em qualquer dia da semana. Assim toda troca é válida na grade (a recusa por conflito
/// é coberta pela Propriedade 1) e o teste se concentra em quais aulas mudam.
/// </para>
/// <para>
/// Decisão da tarefa 3.2, seguida pelo modelo: uma Aula_Futura que já tem o novo Responsável não
/// conta como alterada na prévia nem na auditoria. Ela fica com o mesmo Responsável, então o
/// resultado final é o mesmo de "todas as Aulas_Futuras passam para o novo Responsável".
/// </para>
/// </summary>
public class ProfessionalChangePropertyTests
{
    // Quarta, 9/12/2026, 12:00 em São Paulo (15:00 UTC); Data_Atual = 9/12/2026
    private static readonly DateTime UtcNow = new(2026, 12, 9, 15, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime Today = new(2026, 12, 9, 0, 0, 0, DateTimeKind.Utc);

    // Índice da Data_Atual em Days (quarta-feira)
    private const int TodayDayIndex = 2;

    private const int FirstHour = 6;
    private static readonly Guid UserId = Guid.NewGuid();
    private const string Username = "clientedemo";

    // Segunda primeiro, como na grade
    private static readonly DayOfWeek[] Days =
    [
        DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday,
        DayOfWeek.Friday, DayOfWeek.Saturday, DayOfWeek.Sunday
    ];

    private static readonly SchedulingStatus[] Statuses =
    [
        SchedulingStatus.Scheduled, SchedulingStatus.Completed, SchedulingStatus.Cancelled, SchedulingStatus.Transferred
    ];

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }

    // ---------------------------------------------------------------- cenário gerado

    /// <summary>Horário gerado; o de índice i fica na hora 06:00 + i. <see cref="Own"/> nulo = sem Responsável próprio.</summary>
    public sealed record SlotSpec(int Activity, int Day, int Offset, int Duration, int? Own);

    /// <summary>Agendamento gerado; <see cref="DateOffset"/> em dias a partir da Data_Atual.</summary>
    public sealed record BookingSpec(
        int Activity, int DateOffset, int StartMinutes, int EndMinutes, SchedulingStatus Status, int? Professional)
    {
        public override string ToString() =>
            $"[A{Activity} d{DateOffset:+0;-0;0} {Fmt(StartMinutes)}-{Fmt(EndMinutes)} {Status} {P(Professional)}]";
    }

    /// <summary>
    /// Troca gerada. Na troca do padrão, <see cref="Target"/> escolhe a Atividade; na troca do
    /// próprio, escolhe o Horário, que pode também mudar de dia e de intervalo (<see cref="Move"/>).
    /// </summary>
    public sealed record OpSpec(bool IsDefaultChange, int Target, int? Professional, bool Move, int Day, int Offset, int Duration)
    {
        public override string ToString() => IsDefaultChange
            ? $"padrão(A?{Target})→{P(Professional)}"
            : $"próprio(H?{Target})→{P(Professional)}" + (Move ? $" movendo para {Days[Day]} +{Offset}min/{Duration}min" : "");
    }

    public sealed record Scenario(int Professionals, int?[] Defaults, SlotSpec[] Slots, BookingSpec[] Bookings, OpSpec[] Ops)
    {
        public override string ToString() =>
            $"profissionais={Professionals}; padrões=[{string.Join(", ", Defaults.Select(P))}]; " +
            $"horários=[{string.Join(" ", Slots.Select((s, i) => $"H{i}:A{s.Activity} {Days[s.Day]} {Fmt(SlotStart(i, s.Offset))}-{Fmt(SlotStart(i, s.Offset) + s.Duration)} {P(s.Own)}"))}]; " +
            $"aulas=[{string.Join(" ", Bookings.Select(b => b.ToString()))}]; " +
            $"trocas=[{string.Join("; ", Ops.Select(o => o.ToString()))}]";
    }

    private static string P(int? professional) => professional is null ? "—" : $"P{professional}";

    private static string Fmt(int minutes) => $"{minutes / 60:00}:{minutes % 60:00}";

    private static int SlotStart(int slotIndex, int offset) => (FirstHour + slotIndex) * 60 + offset;

    // Intervalo dentro da hora: começa na hora cheia ou 15 minutos depois e termina até a hora seguinte
    private static readonly Gen<(int Offset, int Duration)> WindowGen =
        from offset in Gen.Elements(0, 15)
        from duration in offset == 0 ? Gen.Elements(30, 45, 60) : Gen.Elements(30, 45)
        select (offset, duration);

    private static Gen<int?> ProfessionalGen(int count) =>
        Gen.Choose(-1, count - 1).Select(i => i < 0 ? (int?)null : i);

    private static Gen<SlotSpec> SlotGen(int activities, int professionals) =>
        from activity in Gen.Choose(0, activities - 1)
        from day in Gen.Choose(0, Days.Length - 1)
        from window in WindowGen
        from own in ProfessionalGen(professionals)
        select new SlotSpec(activity, day, window.Offset, window.Duration, own);

    // Agendamentos com viés para cair na janela de um Horário: na mesma Atividade e no dia certo,
    // em outra Atividade, com o intervalo deslocado ou numa data qualquer
    private static Gen<BookingSpec> BookingGen(int activities, int professionals, SlotSpec[] slots) =>
        from slotIndex in Gen.Choose(0, slots.Length - 1)
        from kind in Gen.Choose(0, 3)
        from week in Gen.Choose(-2, 2)
        from randomOffset in Gen.Choose(-21, 21)
        from otherActivity in Gen.Choose(0, activities - 1)
        from status in Gen.Elements(Statuses)
        from professional in ProfessionalGen(professionals)
        select BuildBooking(slots, slotIndex, kind, week, randomOffset, otherActivity, status, professional);

    private static BookingSpec BuildBooking(
        SlotSpec[] slots, int slotIndex, int kind, int week, int randomOffset, int otherActivity,
        SchedulingStatus status, int? professional)
    {
        var slot = slots[slotIndex];
        var start = SlotStart(slotIndex, slot.Offset);
        var end = start + slot.Duration;
        // Data no dia da semana do Horário, na semana week (0 = Semana atual)
        var matchingOffset = 7 * week + slot.Day - TodayDayIndex;

        return kind switch
        {
            0 => new BookingSpec(slot.Activity, matchingOffset, start, end, status, professional),
            1 => new BookingSpec(otherActivity, matchingOffset, start, end, status, professional),
            2 => new BookingSpec(slot.Activity, matchingOffset, start + 15, end + 15, status, professional),
            _ => new BookingSpec(slot.Activity, randomOffset, start, end, status, professional)
        };
    }

    private static Gen<OpSpec> OpGen(int professionals) =>
        from isDefault in Gen.Elements(true, false)
        from target in Gen.Choose(0, 99)
        from professional in ProfessionalGen(professionals)
        from move in Gen.Elements(true, false)
        from day in Gen.Choose(0, Days.Length - 1)
        from window in WindowGen
        select new OpSpec(isDefault, target, professional, move, day, window.Offset, window.Duration);

    private static readonly Gen<Scenario> ScenarioGen =
        from professionals in Gen.Choose(2, 4)
        from activities in Gen.Choose(1, 3)
        from defaults in ProfessionalGen(professionals).ArrayOf(activities)
        from slotCount in Gen.Choose(1, 6)
        from slots in SlotGen(activities, professionals).ArrayOf(slotCount)
        from bookingCount in Gen.Choose(0, 20)
        from bookings in BookingGen(activities, professionals, slots).ArrayOf(bookingCount)
        from opCount in Gen.Choose(1, 3)
        from ops in OpGen(professionals).ArrayOf(opCount)
        select new Scenario(professionals, defaults, slots, bookings, ops);

    // ---------------------------------------------------------------- modelo de referência

    private sealed class ModelSlot
    {
        public required int Activity { get; init; }
        public required int Day { get; set; }
        public required int Start { get; set; }
        public required int End { get; set; }
        public required int? Own { get; set; }
    }

    private sealed class ModelBooking
    {
        public required BookingSpec Spec { get; init; }
        public required int? Professional { get; set; }
    }

    /// <summary>
    /// Aula_Futura do Horário segundo os requisitos, calculada pelos números do cenário: não
    /// cancelada, da Atividade, com data a partir da Data_Atual, no mesmo dia da semana e com o
    /// mesmo início e fim. O dia da semana sai do deslocamento em dias, sem usar DateTime.
    /// </summary>
    private static bool IsFutureClassOf(ModelBooking booking, int activity, int day, int start, int end)
    {
        var b = booking.Spec;
        var bookingDay = ((TodayDayIndex + b.DateOffset) % 7 + 7) % 7;
        return b.Status != SchedulingStatus.Cancelled
            && b.Activity == activity
            && b.DateOffset >= 0
            && bookingDay == day
            && b.StartMinutes == start
            && b.EndMinutes == end;
    }

    // ---------------------------------------------------------------- execução

    private static VittaNexoDbContext CreateContext(string databaseName, Guid clientId) =>
        new(new DbContextOptionsBuilder<VittaNexoDbContext>().UseInMemoryDatabase(databaseName).Options,
            new FixedTenantContext(clientId));

    private static AvailableSlotService CreateSlotService(VittaNexoDbContext context) =>
        new(new AvailableSlotRepository(context),
            new ActivityRepository(context),
            new ProfessionalRepository(context),
            new SchedulingRepository(context),
            new TimeBlockRepository(context),
            new AuditLogRepository(context),
            UserId,
            Username,
            () => UtcNow);

    private static ActivityService CreateActivityService(VittaNexoDbContext context) =>
        new(new ActivityRepository(context),
            new ProfessionalRepository(context),
            new AuditLogRepository(context),
            new FixedTimeProvider(new DateTimeOffset(UtcNow)),
            UserId,
            Username);

    private static TimeSpan Time(int minutes) => TimeSpan.FromMinutes(minutes);

    private static async Task<bool> CheckAsync(Scenario s)
    {
        var databaseName = Guid.NewGuid().ToString();
        var clientId = Guid.NewGuid();

        // Cadastros iniciais
        var professionalIds = new Guid[s.Professionals];
        var activityIds = new Guid[s.Defaults.Length];
        var slotIds = new Guid[s.Slots.Length];
        var bookingIds = new Guid[s.Bookings.Length];
        Guid? ToId(int? professional) => professional is null ? null : professionalIds[professional.Value];

        await using (var context = CreateContext(databaseName, clientId))
        {
            for (var i = 0; i < s.Professionals; i++)
            {
                var professional = new Professional { Name = $"Profissional {i + 1}", IsActive = true };
                context.Professionals.Add(professional);
                professionalIds[i] = professional.Id;
            }
            await context.SaveChangesAsync();

            for (var i = 0; i < s.Defaults.Length; i++)
            {
                var activity = new Activity
                {
                    Name = $"Atividade {i + 1}",
                    DefaultDurationMinutes = 60,
                    DefaultCapacity = 5,
                    DefaultProfessionalId = ToId(s.Defaults[i]),
                    IsActive = true
                };
                context.Activities.Add(activity);
                activityIds[i] = activity.Id;
            }

            for (var i = 0; i < s.Slots.Length; i++)
            {
                var spec = s.Slots[i];
                var start = SlotStart(i, spec.Offset);
                var slot = new AvailableSlot
                {
                    ActivityId = activityIds[spec.Activity],
                    DayOfWeek = Days[spec.Day],
                    StartTime = Time(start),
                    EndTime = Time(start + spec.Duration),
                    ProfessionalId = ToId(spec.Own)
                };
                context.AvailableSlots.Add(slot);
                slotIds[i] = slot.Id;
            }

            for (var i = 0; i < s.Bookings.Length; i++)
            {
                var spec = s.Bookings[i];
                var booking = new Scheduling
                {
                    ActivityId = activityIds[spec.Activity],
                    ProfessionalId = ToId(spec.Professional),
                    StudentId = Guid.NewGuid(),
                    ScheduledDate = Today.AddDays(spec.DateOffset),
                    StartTime = Time(spec.StartMinutes),
                    EndTime = Time(spec.EndMinutes),
                    Status = spec.Status
                };
                context.Schedulings.Add(booking);
                bookingIds[i] = booking.Id;
            }
            await context.SaveChangesAsync();
        }

        // Estado do modelo
        var defaults = s.Defaults.ToArray();
        var slots = s.Slots.Select((spec, i) => new ModelSlot
        {
            Activity = spec.Activity,
            Day = spec.Day,
            Start = SlotStart(i, spec.Offset),
            End = SlotStart(i, spec.Offset) + spec.Duration,
            Own = spec.Own
        }).ToArray();
        var bookings = s.Bookings.Select(spec => new ModelBooking { Spec = spec, Professional = spec.Professional }).ToArray();

        async Task<Dictionary<Guid, Guid?>> StoredProfessionalsAsync()
        {
            await using var context = CreateContext(databaseName, clientId);
            return await context.Schedulings.AsNoTracking().ToDictionaryAsync(x => x.Id, x => x.ProfessionalId);
        }

        foreach (var op in s.Ops)
        {
            var storedBefore = await StoredProfessionalsAsync();

            // Modelo: quais aulas mudam e para quem
            var expectedChanged = new List<int>();
            int? newProfessional = null;

            if (op.IsDefaultChange)
            {
                var activity = op.Target % defaults.Length;
                if (defaults[activity] != op.Professional)
                {
                    newProfessional = op.Professional;
                    // 5.2: só os Horários da Atividade sem Responsável próprio
                    foreach (var slot in slots.Where(x => x.Activity == activity && x.Own is null))
                    {
                        for (var b = 0; b < bookings.Length; b++)
                        {
                            if (IsFutureClassOf(bookings[b], activity, slot.Day, slot.Start, slot.End)
                                && bookings[b].Professional != newProfessional
                                && !expectedChanged.Contains(b))
                                expectedChanged.Add(b);
                        }
                    }
                }

                await using (var context = CreateContext(databaseName, clientId))
                {
                    var preview = await CreateActivityService(context)
                        .PreviewProfessionalChangeAsync(activityIds[activity], ToId(op.Professional));
                    Assert.Equal(expectedChanged.Count, preview.AffectedBookings);
                }

                await using (var context = CreateContext(databaseName, clientId))
                {
                    await CreateActivityService(context).UpdateAsync(activityIds[activity], new SaveActivityRequest
                    {
                        Name = $"Atividade {activity + 1}",
                        DefaultDurationMinutes = 60,
                        DefaultCapacity = 5,
                        DefaultProfessionalId = ToId(op.Professional)
                    });
                }

                defaults[activity] = op.Professional;
            }
            else
            {
                var slotIndex = op.Target % slots.Length;
                var slot = slots[slotIndex];
                if (slot.Own != op.Professional)
                {
                    // 5.1: Responsável efetivo novo; as aulas pertencem à janela anterior à edição
                    newProfessional = op.Professional ?? defaults[slot.Activity];
                    for (var b = 0; b < bookings.Length; b++)
                    {
                        if (IsFutureClassOf(bookings[b], slot.Activity, slot.Day, slot.Start, slot.End)
                            && bookings[b].Professional != newProfessional)
                            expectedChanged.Add(b);
                    }
                }

                await using (var context = CreateContext(databaseName, clientId))
                {
                    var preview = await CreateSlotService(context)
                        .PreviewProfessionalChangeAsync(slotIds[slotIndex], ToId(op.Professional));
                    Assert.NotNull(preview);
                    Assert.Equal(expectedChanged.Count, preview!.AffectedBookings);
                }

                var day = op.Move ? op.Day : slot.Day;
                var start = op.Move ? SlotStart(slotIndex, op.Offset) : slot.Start;
                var end = op.Move ? start + op.Duration : slot.End;

                await using (var context = CreateContext(databaseName, clientId))
                {
                    var updated = await CreateSlotService(context).UpdateAsync(slotIds[slotIndex], new SaveAvailableSlotRequest
                    {
                        ActivityId = activityIds[slot.Activity],
                        DayOfWeek = Days[day],
                        StartTime = Time(start),
                        EndTime = Time(end),
                        Capacity = null,
                        ProfessionalId = ToId(op.Professional)
                    });
                    Assert.NotNull(updated);
                }

                slot.Own = op.Professional;
                slot.Day = day;
                slot.Start = start;
                slot.End = end;
            }

            foreach (var b in expectedChanged)
                bookings[b].Professional = newProfessional;

            // Aulas atualizadas e mantidas: cada agendamento no banco igual ao modelo
            var stored = await StoredProfessionalsAsync();
            for (var b = 0; b < bookings.Length; b++)
                Assert.Equal(ToId(bookings[b].Professional), stored[bookingIds[b]]);

            // Contagem: a prévia (já igual ao modelo) é a quantidade de agendamentos que mudaram no banco
            var actuallyChanged = stored.Count(kv => storedBefore[kv.Key] != kv.Value);
            Assert.Equal(expectedChanged.Count, actuallyChanged);
        }

        return true;
    }

    // Property 5: Troca de Responsável altera exatamente as Aulas_Futuras do Horário
    // **Validates: Requirements 5.1, 5.2, 5.3**
    [Property(MaxTest = 200)]
    public Property Property5_TrocaDeResponsavelAlteraExatamenteAsAulasFuturasDoHorario()
    {
        return Prop.ForAll(Arb.From(ScenarioGen),
            scenario => CheckAsync(scenario).GetAwaiter().GetResult());
    }
}
