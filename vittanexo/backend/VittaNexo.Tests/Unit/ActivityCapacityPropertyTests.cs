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
/// Teste de propriedade da lotação e das vagas por Atividade (AvailableSlotService.GetDayAsync com os
/// repositórios reais sobre o EF Core InMemory), comparando com um modelo de referência independente.
/// </summary>
public class ActivityCapacityPropertyTests
{
    // Quarta, 9/12/2026, 12:00 em São Paulo (15:00 UTC)
    private static readonly DateTime UtcNow = new(2026, 12, 9, 15, 0, 0, DateTimeKind.Utc);

    // Data consultada: quarta da semana seguinte, no futuro, para o IsPast não interferir
    private static readonly DateTime TargetDate = new(2026, 12, 16, 0, 0, 0, DateTimeKind.Utc);

    // Datas dos agendamentos: a consultada e outras que não podem contar (véspera, dia seguinte e a
    // mesma quarta da semana seguinte)
    private static readonly DateTime[] BookingDates =
    {
        TargetDate,
        TargetDate.AddDays(-1),
        TargetDate.AddDays(1),
        TargetDate.AddDays(7)
    };

    // Dias da semana dos Horários: o da data consultada (peso maior) e outros dois
    private static readonly DayOfWeek[] SlotDays =
    {
        TargetDate.DayOfWeek, TargetDate.DayOfWeek, DayOfWeek.Tuesday, DayOfWeek.Thursday
    };

    private static readonly SchedulingStatus[] Statuses =
    {
        SchedulingStatus.Scheduled, SchedulingStatus.Scheduled, SchedulingStatus.Completed,
        SchedulingStatus.Transferred, SchedulingStatus.Cancelled, SchedulingStatus.Cancelled
    };

    // ---------- Especificação gerada ----------

    /// <summary>Intervalo em passos de 15 minutos a partir das 6:00.</summary>
    public sealed record Window(int StartStep, int LengthSteps)
    {
        public TimeSpan Start => new TimeSpan(6, 0, 0) + TimeSpan.FromMinutes(15 * StartStep);
        public TimeSpan End => Start + TimeSpan.FromMinutes(15 * LengthSteps);
        public override string ToString() => $@"{Start:hh\:mm}-{End:hh\:mm}";
    }

    /// <param name="Activity">Índice da Atividade.</param>
    /// <param name="Day">Índice em <see cref="SlotDays"/>.</param>
    /// <param name="Capacity">Lotação própria (nula: vale a padrão da Atividade).</param>
    public sealed record SlotSpec(int Activity, int Day, Window Window, int? Capacity)
    {
        public override string ToString() => $"H(a{Activity} {SlotDays[Day]} {Window} cap={Capacity?.ToString() ?? "padrão"})";
    }

    /// <param name="Activity">Índice da Atividade.</param>
    /// <param name="Date">Índice em <see cref="BookingDates"/>.</param>
    /// <param name="Status">Índice em <see cref="Statuses"/>.</param>
    public sealed record BookingSpec(int Activity, int Date, Window Window, int Status)
    {
        public override string ToString() => $"A(a{Activity} {BookingDates[Date]:dd/MM} {Window} {Statuses[Status]})";
    }

    /// <param name="DefaultCapacities">Lotação padrão de cada Atividade.</param>
    /// <param name="Target">Índice da Atividade consultada (A).</param>
    /// <param name="ExtraRandom">Agendamentos extras de outras Atividades, em intervalos quaisquer.</param>
    public sealed record Scenario(
        int[] DefaultCapacities, int Target, SlotSpec[] Slots, BookingSpec[] Bookings, BookingSpec[] ExtraRandom)
    {
        public override string ToString() =>
            $"lotações=[{string.Join(", ", DefaultCapacities)}]; A=a{Target}; " +
            $"horários=[{string.Join(", ", Slots.Select(s => s.ToString()))}]; " +
            $"agendamentos=[{string.Join(", ", Bookings.Select(b => b.ToString()))}]; " +
            $"extras=[{string.Join(", ", ExtraRandom.Select(b => b.ToString()))}]";
    }

    private static readonly Gen<Window> WindowGen =
        from start in Gen.Choose(0, 56)
        from length in Gen.Choose(1, 8)
        select new Window(start, length);

    private static Gen<SlotSpec> SlotGen(int activities) =>
        from activity in Gen.Choose(0, activities - 1)
        from day in Gen.Choose(0, SlotDays.Length - 1)
        from window in WindowGen
        from hasCapacity in Gen.Elements(true, false)
        from capacity in Gen.Choose(1, 6)
        select new SlotSpec(activity, day, window, hasCapacity ? capacity : null);

    private static Gen<BookingSpec> BookingGen(int activities) =>
        from activity in Gen.Choose(0, activities - 1)
        from date in Gen.Choose(0, BookingDates.Length - 1)
        from window in WindowGen
        from status in Gen.Choose(0, Statuses.Length - 1)
        select new BookingSpec(activity, date, window, status);

    private static readonly Gen<Scenario> ScenarioGen =
        from activities in Gen.Choose(2, 4)
        from capacities in Gen.Choose(1, 6).ArrayOf(activities)
        from target in Gen.Choose(0, activities - 1)
        from slotCount in Gen.Choose(0, 10)
        from slots in SlotGen(activities).ArrayOf(slotCount)
        from bookingCount in Gen.Choose(0, 25)
        from bookings in BookingGen(activities).ArrayOf(bookingCount)
        from extraCount in Gen.Choose(0, 8)
        from extra in BookingGen(activities).ArrayOf(extraCount)
        select new Scenario(capacities, target, slots, bookings, extra);

    // ---------- Banco ----------

    private static VittaNexoDbContext CreateContext(string databaseName, Guid clientId) =>
        new(new DbContextOptionsBuilder<VittaNexoDbContext>().UseInMemoryDatabase(databaseName).Options,
            new FixedTenantContext(clientId));

    private static AvailableSlotService CreateService(VittaNexoDbContext context) =>
        new(new AvailableSlotRepository(context),
            new ActivityRepository(context),
            new ProfessionalRepository(context),
            new SchedulingRepository(context),
            new TimeBlockRepository(context),
            new AuditLogRepository(context),
            Guid.NewGuid(),
            "clientedemo",
            () => UtcNow);

    private static Scheduling NewBooking(Guid activityId, DateTime date, TimeSpan start, TimeSpan end, SchedulingStatus status) =>
        new()
        {
            ActivityId = activityId,
            StudentId = Guid.NewGuid(),
            ScheduledDate = DateTime.SpecifyKind(date, DateTimeKind.Utc),
            StartTime = start,
            EndTime = end,
            Status = status
        };

    private static async Task<IReadOnlyList<DaySlotDto>> GetDayAsync(string databaseName, Guid clientId, Guid activityId)
    {
        // Um contexto por "requisição" do Cliente, como no escopo da API
        await using var context = CreateContext(databaseName, clientId);
        return await CreateService(context).GetDayAsync(TargetDate, activityId, null);
    }

    // ---------- Modelo de referência ----------

    private sealed record Expected(int Capacity, int Booked, int Remaining);

    private static bool Intersects(TimeSpan aStart, TimeSpan aEnd, TimeSpan bStart, TimeSpan bEnd) =>
        aStart < bEnd && bStart < aEnd;

    /// <summary>
    /// Vagas esperadas de cada Horário de A na data: lotação própria ou padrão de A, e ocupação igual
    /// aos agendamentos não cancelados de A, na data, com intervalo sobreposto.
    /// </summary>
    private static Dictionary<Guid, Expected> Reference(
        Scenario scenario, IReadOnlyList<(Guid Id, SlotSpec Spec)> slots,
        IEnumerable<(int Activity, DateTime Date, TimeSpan Start, TimeSpan End, SchedulingStatus Status)> bookings)
    {
        var all = bookings.ToList();
        var result = new Dictionary<Guid, Expected>();
        foreach (var (id, spec) in slots)
        {
            if (spec.Activity != scenario.Target || SlotDays[spec.Day] != TargetDate.DayOfWeek) continue;

            var capacity = spec.Capacity ?? scenario.DefaultCapacities[scenario.Target];
            var booked = all.Count(b =>
                b.Activity == scenario.Target
                && b.Status != SchedulingStatus.Cancelled
                && b.Date == TargetDate
                && Intersects(b.Start, b.End, spec.Window.Start, spec.Window.End));
            result[id] = new Expected(capacity, booked, Math.Max(0, capacity - booked));
        }
        return result;
    }

    private static void AssertMatches(Dictionary<Guid, Expected> expected, IReadOnlyList<DaySlotDto> actual, string stage)
    {
        var actualIds = actual.Select(s => s.Id).OrderBy(id => id).ToList();
        Assert.True(expected.Keys.OrderBy(id => id).SequenceEqual(actualIds),
            $"{stage}: esperava {expected.Count} horários de A no dia, obtidos {actual.Count}");

        foreach (var slot in actual)
        {
            var e = expected[slot.Id];
            var where = $@"{stage}, horário {slot.StartTime:hh\:mm}-{slot.EndTime:hh\:mm}";
            Assert.True(e.Capacity == slot.Capacity, $"{where}: capacidade {slot.Capacity}, esperada {e.Capacity}");
            Assert.True(e.Booked == slot.Booked, $"{where}: ocupação {slot.Booked}, esperada {e.Booked}");
            Assert.True(e.Remaining == slot.Remaining, $"{where}: vagas {slot.Remaining}, esperadas {e.Remaining}");
            Assert.False(slot.IsPast, $"{where}: data futura marcada como passada");
            Assert.True(slot.Available == (e.Remaining > 0), $"{where}: disponível={slot.Available} com {e.Remaining} vagas");
        }
    }

    // ---------- Propriedade ----------

    private static async Task CheckAsync(Scenario scenario)
    {
        var databaseName = Guid.NewGuid().ToString();
        var clientId = Guid.NewGuid();

        var activityIds = new Guid[scenario.DefaultCapacities.Length];
        var slots = new List<(Guid Id, SlotSpec Spec)>();
        var bookings = new List<(int Activity, DateTime Date, TimeSpan Start, TimeSpan End, SchedulingStatus Status)>();

        await using (var context = CreateContext(databaseName, clientId))
        {
            for (var i = 0; i < activityIds.Length; i++)
            {
                var activity = new Activity
                {
                    Name = $"Atividade {i}",
                    DefaultDurationMinutes = 60,
                    DefaultCapacity = scenario.DefaultCapacities[i],
                    IsActive = true
                };
                context.Activities.Add(activity);
                activityIds[i] = activity.Id;
            }

            foreach (var spec in scenario.Slots)
            {
                var slot = new AvailableSlot
                {
                    ActivityId = activityIds[spec.Activity],
                    DayOfWeek = SlotDays[spec.Day],
                    StartTime = spec.Window.Start,
                    EndTime = spec.Window.End,
                    Capacity = spec.Capacity
                };
                context.AvailableSlots.Add(slot);
                slots.Add((slot.Id, spec));
            }

            foreach (var spec in scenario.Bookings)
            {
                var b = (spec.Activity, BookingDates[spec.Date], spec.Window.Start, spec.Window.End, Statuses[spec.Status]);
                context.Schedulings.Add(NewBooking(activityIds[b.Activity], b.Item2, b.Start, b.End, b.Item5));
                bookings.Add(b);
            }

            await context.SaveChangesAsync();
        }

        var target = activityIds[scenario.Target];
        var before = await GetDayAsync(databaseName, clientId, target);
        var expected = Reference(scenario, slots, bookings);
        AssertMatches(expected, before, "antes");

        // Metamórfica: agendamentos de outras Atividades, inclusive exatamente nos intervalos dos
        // Horários de A na data, não mudam nenhuma vaga de A
        var others = Enumerable.Range(0, activityIds.Length).Where(i => i != scenario.Target).ToArray();
        await using (var context = CreateContext(databaseName, clientId))
        {
            var n = 0;
            foreach (var (_, spec) in slots.Where(s => expected.ContainsKey(s.Id)))
            {
                var other = others[n++ % others.Length];
                context.Schedulings.Add(NewBooking(activityIds[other], TargetDate, spec.Window.Start, spec.Window.End,
                    SchedulingStatus.Scheduled));
            }
            foreach (var spec in scenario.ExtraRandom)
            {
                var other = spec.Activity == scenario.Target ? others[0] : spec.Activity;
                context.Schedulings.Add(NewBooking(activityIds[other], BookingDates[spec.Date], spec.Window.Start,
                    spec.Window.End, Statuses[spec.Status]));
            }
            await context.SaveChangesAsync();
        }

        var after = await GetDayAsync(databaseName, clientId, target);
        AssertMatches(expected, after, "depois dos agendamentos de outras Atividades");
    }

    // Property 2: Lotação e vagas contadas só dentro da Atividade
    // **Validates: Requirements 4.4, 7.2, 7.3**
    [Property(MaxTest = 200)]
    public Property Property2_LotacaoEVagasContadasSoDentroDaAtividade()
    {
        return Prop.ForAll(Arb.From(ScenarioGen),
            scenario => CheckAsync(scenario).GetAwaiter().GetResult());
    }
}
