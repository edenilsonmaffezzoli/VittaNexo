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
/// Teste de propriedade do limite semanal por Matrícula: pedidos do próprio Aluno
/// (SchedulingService.CreateAsync com perfil Student) sobre o EF Core InMemory e os repositórios reais,
/// comparados com um modelo de referência que conta as aulas aceitas por Atividade e Semana.
/// </summary>
public class WeeklyLimitPropertyTests
{
    // Segunda-feira 7/12/2026: a Semana 0 vai de 7/12 a 13/12, a Semana 1 de 14/12 a 20/12 e assim por diante
    private static readonly DateTime FirstMonday = new(2026, 12, 7, 0, 0, 0, DateTimeKind.Utc);
    private static readonly Guid ClientA = Guid.NewGuid();
    private static readonly string[] ActivityNames = ["Pilates", "Massagem", "Yoga"];

    // Horas de início possíveis (aulas de 60 minutos, de 06:00 a 22:00)
    private const int FirstHour = 6;
    private const int LastHour = 21;

    // ---------- Especificação gerada ----------

    /// <summary>Atividade do Cliente; <paramref name="WeeklyFrequency"/> nulo = Aluno sem Matrícula nela.</summary>
    public sealed record ActivitySpec(int? WeeklyFrequency)
    {
        public override string ToString() => WeeklyFrequency is int f ? $"{f}x" : "sem matrícula";
    }

    /// <summary>Pedido de agendamento do Aluno na Atividade, na Semana, no dia (0 = segunda) e na hora.</summary>
    public sealed record RequestSpec(int Activity, int Week, int Day, int Hour)
    {
        public override string ToString() => $"A{Activity} S{Week} D{Day} {Hour:00}h";
    }

    public sealed record Scenario(ActivitySpec[] Activities, RequestSpec[] Requests)
    {
        public override string ToString() =>
            $"atividades=[{string.Join(", ", Activities.Select((a, i) => $"A{i} {a}"))}]; " +
            $"pedidos=[{string.Join(", ", Requests.Select(r => r.ToString()))}]";
    }

    // Frequência pequena na maior parte das vezes, para atingir o limite; às vezes até 14
    private static readonly Gen<int> FrequencyGen =
        from pick in Gen.Choose(0, 8)
        from small in Gen.Choose(1, 4)
        from large in Gen.Choose(5, 14)
        select pick < 8 ? small : large;

    private static readonly Gen<ActivitySpec> ActivityGen =
        from enrolled in Gen.Elements(true, true, true, false)
        from frequency in FrequencyGen
        select new ActivitySpec(enrolled ? frequency : null);

    private static Gen<RequestSpec> RequestGen(int activityCount, int weekCount) =>
        from activity in Gen.Choose(0, activityCount - 1)
        from week in Gen.Choose(0, weekCount - 1)
        from day in Gen.Choose(0, 6)
        from hour in Gen.Choose(FirstHour, LastHour)
        select new RequestSpec(activity, week, day, hour);

    // Cada pedido ocupa uma data e hora só dele, para não haver sobreposição do Aluno
    private static readonly Gen<Scenario> ScenarioGen =
        from activityCount in Gen.Choose(1, ActivityNames.Length)
        from activities in ActivityGen.ArrayOf(activityCount)
        from weekCount in Gen.Choose(1, 3)
        from requestCount in Gen.Choose(1, 20)
        from requests in RequestGen(activityCount, weekCount).ArrayOf(requestCount)
        let distinct = requests.DistinctBy(r => (r.Week, r.Day, r.Hour)).ToArray()
        select new Scenario(activities, distinct);

    // ---------- Execução ----------

    private static VittaNexoDbContext CreateContext(string databaseName) =>
        new(new DbContextOptionsBuilder<VittaNexoDbContext>().UseInMemoryDatabase(databaseName).Options,
            new FixedTenantContext(ClientA));

    private static SchedulingService CreateStudentService(VittaNexoDbContext context) =>
        new(new SchedulingRepository(context),
            new SchedulingSeriesRepository(context),
            new StudentRepository(context),
            new TimeBlockRepository(context),
            new AvailableSlotRepository(context),
            new ActivityRepository(context),
            new ClientRepository(context),
            new FixedTenantContext(ClientA),
            new MonthlyPaymentRepository(context),
            new AuditLogRepository(context),
            Guid.NewGuid(),
            "usuarioteste",
            "Student");

    private static DateTime DateOf(RequestSpec request) => FirstMonday.AddDays(request.Week * 7 + request.Day);

    private enum Outcome { Aceito, SemMatricula, Limite, Outro }

    private static async Task<Property> CheckAsync(Scenario scenario)
    {
        var databaseName = Guid.NewGuid().ToString();
        var activityIds = new Guid[scenario.Activities.Length];
        Guid studentId;

        // Estado inicial: Atividades com lotação folgada, os Horários dos pedidos e o Aluno com as Matrículas
        await using (var context = CreateContext(databaseName))
        {
            for (var index = 0; index < scenario.Activities.Length; index++)
            {
                var activity = new Activity { Name = ActivityNames[index], DefaultCapacity = 50 };
                context.Activities.Add(activity);
                activityIds[index] = activity.Id;
            }

            foreach (var (activity, day, hour) in scenario.Requests.Select(r => (r.Activity, DateOf(r).DayOfWeek, r.Hour)).Distinct())
            {
                context.AvailableSlots.Add(new AvailableSlot
                {
                    ActivityId = activityIds[activity],
                    DayOfWeek = day,
                    StartTime = new TimeSpan(hour, 0, 0),
                    EndTime = new TimeSpan(hour + 1, 0, 0)
                });
            }

            var user = new User { Username = "usuarioteste", Role = UserRole.Student, ClientId = ClientA };
            context.Users.Add(user);
            var student = new Student { Name = "usuarioteste", Email = "usuarioteste@x.com", UserId = user.Id };
            for (var index = 0; index < scenario.Activities.Length; index++)
            {
                if (scenario.Activities[index].WeeklyFrequency is int frequency)
                    student.Enrollments.Add(new StudentActivity
                    {
                        StudentId = student.Id, ActivityId = activityIds[index], WeeklyFrequency = frequency
                    });
            }
            context.Students.Add(student);
            await context.SaveChangesAsync();
            studentId = student.Id;
        }

        // Modelo de referência: aulas aceitas por (Atividade, Semana), contadas a partir dos próprios pedidos
        var acceptedByModel = new Dictionary<(int Activity, int Week), int>();
        var failures = new List<string>();

        foreach (var request in scenario.Requests)
        {
            var frequency = scenario.Activities[request.Activity].WeeklyFrequency;
            var key = (request.Activity, request.Week);
            var used = acceptedByModel.GetValueOrDefault(key);
            var expected = frequency is null ? Outcome.SemMatricula
                : used >= frequency ? Outcome.Limite
                : Outcome.Aceito;

            // Cada pedido num contexto novo, como requisições separadas
            Outcome actual;
            string detail;
            try
            {
                await using var context = CreateContext(databaseName);
                await CreateStudentService(context).CreateAsync(new CreateSchedulingRequest
                {
                    StudentId = studentId,
                    ActivityId = activityIds[request.Activity],
                    ScheduledDate = DateOf(request),
                    StartTime = new TimeSpan(request.Hour, 0, 0),
                    DurationInMinutes = 60
                });
                actual = Outcome.Aceito;
                detail = "aceito";
            }
            catch (InvalidOperationException ex)
            {
                detail = ex.Message;
                actual = ex.Message == SchedulingService.NotEnrolledMessage ? Outcome.SemMatricula
                    : frequency is int f && ex.Message == SchedulingService.WeeklyLimitMessage(ActivityNames[request.Activity], f)
                        ? Outcome.Limite
                    : Outcome.Outro;
            }

            if (actual != expected)
                failures.Add($"{request}: esperado {expected} (usadas {used}), obtido \"{detail}\"");

            if (expected == Outcome.Aceito)
                acceptedByModel[key] = used + 1;
        }

        // Estado final: aulas gravadas por (Atividade, Semana) iguais ao modelo e nunca acima da Frequência_Semanal
        List<Scheduling> stored;
        await using (var context = CreateContext(databaseName))
        {
            stored = await context.Schedulings.AsNoTracking().ToListAsync();
        }

        var storedByKey = stored
            .GroupBy(b => (Activity: Array.IndexOf(activityIds, b.ActivityId), Week: (b.ScheduledDate.Date - FirstMonday).Days / 7))
            .ToDictionary(g => g.Key, g => g.Count());

        var storedMatchesModel = storedByKey.Count == acceptedByModel.Count
            && storedByKey.All(kv => acceptedByModel.GetValueOrDefault(kv.Key) == kv.Value);

        var neverAboveFrequency = storedByKey.All(kv =>
            scenario.Activities[kv.Key.Activity].WeeklyFrequency is int f && kv.Value <= f);

        return (failures.Count == 0).Label($"resultados dos pedidos: {string.Join("; ", failures)}")
            .And(storedMatchesModel.Label(
                $"aulas gravadas por Atividade e Semana [{string.Join(", ", storedByKey.Select(kv => $"{kv.Key}={kv.Value}"))}] " +
                $"iguais ao modelo [{string.Join(", ", acceptedByModel.Select(kv => $"{kv.Key}={kv.Value}"))}]"))
            .And(neverAboveFrequency.Label("nenhuma Atividade acima da Frequência_Semanal nem sem Matrícula"));
    }

    // Property 3: Limite semanal por Matrícula
    // **Validates: Requirements 7.4, 7.5**
    [Property(MaxTest = 200)]
    public Property Property3_LimiteSemanalPorMatricula()
    {
        return Prop.ForAll(Arb.From(ScenarioGen),
            scenario => CheckAsync(scenario).GetAwaiter().GetResult());
    }
}
