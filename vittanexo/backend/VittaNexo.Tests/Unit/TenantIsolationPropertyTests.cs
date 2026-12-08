using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;
using Microsoft.EntityFrameworkCore;
using VittaNexo.Application.Interfaces;
using VittaNexo.Domain.Entities;
using VittaNexo.Infrastructure.Data;
using VittaNexo.Infrastructure.Repositories;

namespace VittaNexo.Tests.Unit;

/// <summary>
/// Teste de propriedade do isolamento entre Clientes (filtros globais do VittaNexoDbContext
/// e repositórios do estúdio), no EF Core InMemory.
/// </summary>
public class TenantIsolationPropertyTests
{
    // Datas fixas: três dias seguidos a partir de uma segunda-feira
    private static readonly DateTime BaseDate = new(2026, 3, 2, 0, 0, 0, DateTimeKind.Utc);
    private const int Days = 3;
    private static readonly TimeSpan FirstStart = TimeSpan.FromHours(8);
    private static readonly TimeSpan HalfHour = TimeSpan.FromMinutes(30);

    // Janelas consultadas em CountActiveInWindowAsync: 8h00 a 11h30, de 60 minutos
    private static readonly TimeSpan[] WindowStarts =
        Enumerable.Range(0, 8).Select(i => FirstStart + HalfHour * i).ToArray();
    private static readonly TimeSpan WindowLength = TimeSpan.FromHours(1);

    // Horas usadas pelos horários liberados e bloqueios (início de 8h a 11h, duração de 1h)
    private static readonly int[] SlotHours = { 8, 9, 10, 11 };

    // ---------- Especificação gerada ----------

    public sealed record SchedulingSpec(int DayOffset, int StartHalfHours, int DurationHalfHours, SchedulingStatus Status);

    /// <param name="WeeklyFrequency">Frequência_Semanal da Matrícula na Atividade do Cliente; 0 = sem Matrícula.</param>
    public sealed record StudentSpec(bool IsActive, SchedulingSpec[] Schedulings, int Payments, int Series, int WeeklyFrequency);

    public sealed record SlotSpec(DayOfWeek Day, int StartHour);

    public sealed record BlockSpec(DayOfWeek Day, int StartHour, bool IsActive);

    /// <param name="Professionals">Profissionais do Cliente; o primeiro, se houver, é o Responsável_Padrão da Atividade.</param>
    /// <param name="BlockOfActivity">Os Bloqueios valem só para a Atividade do Cliente (senão, para o estúdio inteiro).</param>
    public sealed record ClientSpec(StudentSpec[] Students, SlotSpec[] Slots, BlockSpec[] Blocks, int Professionals, bool BlockOfActivity)
    {
        public override string ToString() =>
            $"{{alunos=[{string.Join(", ", Students.Select(s =>
                $"{(s.IsActive ? "ativo" : "inativo")}(ag={string.Join("|", s.Schedulings.Select(a =>
                    $"d{a.DayOffset}+{a.StartHalfHours}x{a.DurationHalfHours}:{a.Status}"))}; mens={s.Payments}; series={s.Series}; freq={s.WeeklyFrequency})"))}], " +
            $"horarios=[{string.Join(", ", Slots.Select(h => $"{h.Day}@{h.StartHour}"))}], " +
            $"bloqueios=[{string.Join(", ", Blocks.Select(b => $"{b.Day}@{b.StartHour}{(b.IsActive ? "" : "(inativo)")}"))}]" +
            $"{(BlockOfActivity ? "(da atividade)" : "")}, profissionais={Professionals}}}";
    }

    /// <param name="Clients">Clientes iniciais.</param>
    /// <param name="TokenClient">Índice do Cliente X do token.</param>
    /// <param name="Extra">Dados acrescentados depois a outros Clientes (os demais e um Cliente novo).</param>
    public sealed record Scenario(ClientSpec[] Clients, int TokenClient, ClientSpec[] Extra)
    {
        public override string ToString() =>
            $"X={TokenClient}; Clientes=[{string.Join("; ", Clients.Select((c, i) => $"C{i}{c}"))}]; " +
            $"Extra=[{string.Join("; ", Extra.Select(c => c.ToString()))}]";
    }

    private static Gen<T[]> ArrayUpTo<T>(Gen<T> generator, int max) =>
        Gen.Choose(0, max).SelectMany(n => generator.ArrayOf(n));

    private static readonly Gen<SchedulingStatus> StatusGen =
        Gen.Elements(SchedulingStatus.Scheduled, SchedulingStatus.Completed,
                     SchedulingStatus.Cancelled, SchedulingStatus.Transferred);

    private static readonly Gen<DayOfWeek> DayGen = Gen.Elements(Enum.GetValues<DayOfWeek>());

    private static readonly Gen<SchedulingSpec> SchedulingGen =
        from day in Gen.Choose(0, Days - 1)
        from start in Gen.Choose(0, 7)
        from duration in Gen.Choose(1, 3)
        from status in StatusGen
        select new SchedulingSpec(day, start, duration, status);

    private static readonly Gen<StudentSpec> StudentGen =
        from active in Gen.Elements(true, false)
        from schedulings in ArrayUpTo(SchedulingGen, 4)
        from payments in Gen.Choose(0, 3)
        from series in Gen.Choose(0, 2)
        from frequency in Gen.OneOf(Gen.Constant(0), Gen.Choose(StudentActivity.MinWeeklyFrequency, StudentActivity.MaxWeeklyFrequency))
        select new StudentSpec(active, schedulings, payments, series, frequency);

    private static readonly Gen<ClientSpec> ClientGen =
        from students in ArrayUpTo(StudentGen, 4)
        from slots in ArrayUpTo(from d in DayGen from h in Gen.Elements(SlotHours) select new SlotSpec(d, h), 3)
        from blocks in ArrayUpTo(from d in DayGen from h in Gen.Elements(SlotHours) from a in Gen.Elements(true, false)
                                 select new BlockSpec(d, h, a), 3)
        from professionals in Gen.Choose(0, 2)
        from blockOfActivity in Gen.Elements(true, false)
        select new ClientSpec(students, slots, blocks, professionals, blockOfActivity);

    private static readonly Gen<Scenario> ScenarioGen =
        from count in Gen.Choose(2, 4)
        from clients in ClientGen.ArrayOf(count)
        from token in Gen.Choose(0, count - 1)
        from extraCount in Gen.Choose(1, 3)
        from extra in ClientGen.ArrayOf(extraCount)
        select new Scenario(clients, token, extra);

    // ---------- Registros materializados ----------

    private sealed class Dataset
    {
        public List<Client> Clients { get; } = new();
        public List<User> Users { get; } = new();
        public List<Student> Students { get; } = new();
        public List<Scheduling> Schedulings { get; } = new();
        public List<SchedulingSeries> Series { get; } = new();
        public List<MonthlyPayment> Payments { get; } = new();
        public List<AvailableSlot> Slots { get; } = new();
        public List<TimeBlock> Blocks { get; } = new();
        public List<Activity> Activities { get; } = new();
        public List<Professional> Professionals { get; } = new();
        public List<StudentActivity> Enrollments { get; } = new();

        public void Add(Dataset other)
        {
            Clients.AddRange(other.Clients);
            Activities.AddRange(other.Activities);
            Professionals.AddRange(other.Professionals);
            Enrollments.AddRange(other.Enrollments);
            Users.AddRange(other.Users);
            Students.AddRange(other.Students);
            Schedulings.AddRange(other.Schedulings);
            Series.AddRange(other.Series);
            Payments.AddRange(other.Payments);
            Slots.AddRange(other.Slots);
            Blocks.AddRange(other.Blocks);
        }
    }

    private static Client NewClient(Guid id) => new()
    {
        Id = id,
        TradeName = $"Estúdio {id:N}",
        ContactName = "Responsável",
        Email = $"{id:N}@teste.local",
        MaxStudents = 100,
        PlanAmount = 100m,
        DueDay = 10
    };

    /// <summary>Cria os registros de um Cliente a partir da especificação, sempre com ClientId explícito.</summary>
    private static Dataset Materialize(Guid clientId, ClientSpec spec, bool includeClientRow)
    {
        var data = new Dataset();
        if (includeClientRow)
            data.Clients.Add(NewClient(clientId));

        for (var i = 0; i < spec.Professionals; i++)
            data.Professionals.Add(new Professional { ClientId = clientId, Name = $"Profissional {Guid.NewGuid():N}" });

        // Horários, agendamentos, séries e Matrículas pertencem a uma Atividade do mesmo Cliente
        var activity = new Activity
        {
            ClientId = clientId,
            Name = $"Atividade {Guid.NewGuid():N}",
            DefaultDurationMinutes = 60,
            DefaultCapacity = 3,
            DefaultProfessionalId = data.Professionals.FirstOrDefault()?.Id
        };
        data.Activities.Add(activity);

        foreach (var studentSpec in spec.Students)
        {
            var student = new Student
            {
                ClientId = clientId,
                Name = $"Aluno {Guid.NewGuid():N}",
                Email = $"{Guid.NewGuid():N}@teste.local",
                IsActive = studentSpec.IsActive,
                MonthlyAmount = 150m,
                DueDay = 10
            };
            var user = new User
            {
                Username = $"u{Guid.NewGuid():N}",
                PasswordHash = "hash",
                Role = UserRole.Student,
                ClientId = clientId,
                StudentId = student.Id
            };
            student.UserId = user.Id;
            data.Users.Add(user);
            data.Students.Add(student);

            if (studentSpec.WeeklyFrequency > 0)
            {
                data.Enrollments.Add(new StudentActivity
                {
                    ClientId = clientId,
                    StudentId = student.Id,
                    ActivityId = activity.Id,
                    WeeklyFrequency = studentSpec.WeeklyFrequency
                });
            }

            foreach (var s in studentSpec.Schedulings)
            {
                var start = FirstStart + HalfHour * s.StartHalfHours;
                data.Schedulings.Add(new Scheduling
                {
                    ClientId = clientId,
                    ActivityId = activity.Id,
                    StudentId = student.Id,
                    ScheduledDate = BaseDate.AddDays(s.DayOffset),
                    StartTime = start,
                    EndTime = start + HalfHour * s.DurationHalfHours,
                    Status = s.Status
                });
            }

            for (var month = 1; month <= studentSpec.Payments; month++)
            {
                data.Payments.Add(new MonthlyPayment
                {
                    ClientId = clientId,
                    StudentId = student.Id,
                    Year = 2026,
                    Month = month,
                    Amount = 150m,
                    DueDay = 10,
                    DueDate = new DateTime(2026, month, 10, 0, 0, 0, DateTimeKind.Utc),
                    Status = PaymentStatus.Pending
                });
            }

            for (var i = 0; i < studentSpec.Series; i++)
            {
                data.Series.Add(new SchedulingSeries
                {
                    ClientId = clientId,
                    ActivityId = activity.Id,
                    StudentId = student.Id,
                    DayOfWeek = (DayOfWeek)(i % 7),
                    StartTime = FirstStart,
                    EndTime = FirstStart + WindowLength,
                    StartDate = BaseDate,
                    EndDate = BaseDate.AddDays(28)
                });
            }
        }

        foreach (var slot in spec.Slots)
        {
            data.Slots.Add(new AvailableSlot
            {
                ClientId = clientId,
                ActivityId = activity.Id,
                DayOfWeek = slot.Day,
                StartTime = TimeSpan.FromHours(slot.StartHour),
                EndTime = TimeSpan.FromHours(slot.StartHour + 1)
            });
        }

        foreach (var block in spec.Blocks)
        {
            data.Blocks.Add(new TimeBlock
            {
                ClientId = clientId,
                ActivityId = spec.BlockOfActivity ? activity.Id : null,
                DayOfWeek = block.Day,
                StartTime = TimeSpan.FromHours(block.StartHour),
                EndTime = TimeSpan.FromHours(block.StartHour + 1),
                IsActive = block.IsActive,
                Reason = "Bloqueio"
            });
        }

        return data;
    }

    private static VittaNexoDbContext CreateContext(string databaseName, Guid? clientId)
    {
        var options = new DbContextOptionsBuilder<VittaNexoDbContext>()
            .UseInMemoryDatabase(databaseName)
            .Options;
        return new VittaNexoDbContext(options, new FixedTenantContext(clientId));
    }

    /// <summary>Grava sem Cliente no token: o ClientId explícito de cada registro é aceito (como no seed).</summary>
    private static async Task SeedAsync(string databaseName, Dataset data)
    {
        await using var context = CreateContext(databaseName, null);
        context.Clients.AddRange(data.Clients);
        context.Professionals.AddRange(data.Professionals);
        context.Activities.AddRange(data.Activities);
        context.StudentActivities.AddRange(data.Enrollments);
        context.Users.AddRange(data.Users);
        context.Students.AddRange(data.Students);
        context.Schedulings.AddRange(data.Schedulings);
        context.SchedulingSeries.AddRange(data.Series);
        context.MonthlyPayments.AddRange(data.Payments);
        context.AvailableSlots.AddRange(data.Slots);
        context.TimeBlocks.AddRange(data.Blocks);
        await context.SaveChangesAsync();
    }

    // ---------- Visão do Cliente X ----------

    private static string Ids(IEnumerable<Guid> ids) => string.Join(",", ids.OrderBy(id => id));

    private static string Found(bool found) => found ? "encontrado" : "vazio";

    /// <summary>Contagens por Atividade, só as maiores que zero, em ordem de identificador.</summary>
    private static string Counts<T>(IEnumerable<IGrouping<Guid, T>> groups) =>
        Counts(groups.ToDictionary(g => g.Key, g => g.Count()));

    private static string Counts(IReadOnlyDictionary<Guid, int> counts) =>
        string.Join(",", counts.Where(c => c.Value > 0).OrderBy(c => c.Key).Select(c => $"{c.Key}={c.Value}"));

    private static bool Overlaps(TimeSpan start, TimeSpan end, TimeSpan otherStart, TimeSpan otherEnd) =>
        start < otherEnd && end > otherStart;

    /// <summary>
    /// Resultado esperado de cada consulta para o Cliente X, calculado direto da especificação:
    /// só os registros com ClientId = X entram.
    /// </summary>
    private static SortedDictionary<string, string> ExpectedView(Dataset all, Guid x)
    {
        var students = all.Students.Where(s => s.ClientId == x).ToList();
        var schedulings = all.Schedulings.Where(s => s.ClientId == x).ToList();
        var series = all.Series.Where(s => s.ClientId == x).ToList();
        var payments = all.Payments.Where(p => p.ClientId == x).ToList();
        var slots = all.Slots.Where(s => s.ClientId == x).ToList();
        var blocks = all.Blocks.Where(b => b.ClientId == x).ToList();
        var activities = all.Activities.Where(a => a.ClientId == x).ToList();
        var professionals = all.Professionals.Where(p => p.ClientId == x).ToList();
        var enrollments = all.Enrollments.Where(e => e.ClientId == x).ToList();
        var rangeEnd = BaseDate.AddDays(1);
        var activeFrom = BaseDate.AddDays(1);

        var view = new SortedDictionary<string, string>
        {
            ["alunos"] = Ids(students.Select(s => s.Id)),
            ["alunos:ativos"] = Ids(students.Where(s => s.IsActive).Select(s => s.Id)),
            ["alunos:inativos"] = Ids(students.Where(s => !s.IsActive).Select(s => s.Id)),
            ["agendamentos"] = Ids(schedulings.Select(s => s.Id)),
            ["agendamentos:periodo"] = Ids(schedulings
                .Where(s => s.ScheduledDate >= BaseDate && s.ScheduledDate <= rangeEnd).Select(s => s.Id)),
            ["agendamentos:ativos"] = Ids(schedulings
                .Where(s => s.Status != SchedulingStatus.Cancelled && s.ScheduledDate >= activeFrom).Select(s => s.Id)),
            ["horarios"] = Ids(slots.Select(s => s.Id)),
            ["bloqueios"] = Ids(blocks.Select(b => b.Id)),
            ["bloqueios:ativos"] = Ids(blocks.Where(b => b.IsActive).Select(b => b.Id)),
            ["mensalidades"] = Ids(payments.Select(p => p.Id)),
            ["mensalidades:pendentes"] = Ids(payments
                .Where(p => p.Status is PaymentStatus.Pending or PaymentStatus.Overdue).Select(p => p.Id)),
            // Atividades, Profissionais e Matrículas (Requisitos 10.1 e 10.2 das Atividades)
            ["atividades"] = Ids(activities.Select(a => a.Id)),
            ["atividades:por-ids"] = Ids(activities.Select(a => a.Id)),
            ["atividades:com-padrao"] = Ids(activities.Where(a => a.IsActive && a.DefaultProfessionalId is not null).Select(a => a.Id)),
            ["horarios:todas-atividades"] = Ids(slots.Select(s => s.Id)),
            ["horarios:por-atividade"] = Counts(slots.GroupBy(s => s.ActivityId)),
            ["matriculados:por-atividade"] = Counts(enrollments
                .Where(e => students.Single(s => s.Id == e.StudentId).IsActive)
                .GroupBy(e => e.ActivityId)),
            ["profissionais"] = Ids(professionals.Select(p => p.Id)),
        };

        for (var d = 0; d < Days; d++)
        {
            var day = BaseDate.AddDays(d);
            foreach (var start in WindowStarts)
            {
                var end = start + WindowLength;
                view[$"lotacao:{d}:{start}"] = schedulings.Count(s => s.ScheduledDate == day
                    && s.Status != SchedulingStatus.Cancelled
                    && Overlaps(s.StartTime, s.EndTime, start, end)).ToString();
            }
        }

        foreach (var dayOfWeek in Enum.GetValues<DayOfWeek>())
        {
            foreach (var hour in SlotHours)
            {
                var start = TimeSpan.FromHours(hour);
                var end = start + WindowLength;
                view[$"bloqueado:{dayOfWeek}:{hour}"] = blocks.Any(b => b.DayOfWeek == dayOfWeek && b.IsActive
                    && Overlaps(b.StartTime, b.EndTime, start, end)).ToString();
                view[$"horario-sobreposto:{dayOfWeek}:{hour}"] = slots.Any(s => s.DayOfWeek == dayOfWeek
                    && Overlaps(s.StartTime, s.EndTime, start, end)) ? "X" : "nenhum";
            }
        }

        // Busca por identificador de todos os registros, de X e dos outros Clientes
        foreach (var s in all.Students)
        {
            var mine = s.ClientId == x;
            view[$"aluno:{s.Id}"] = Found(mine);
            view[$"aluno-existe:{s.Id}"] = Found(mine);
            view[$"aluno-por-usuario:{s.UserId}"] = Found(mine);
            // Consultas do próprio Aluno (Requisito 1.3)
            view[$"aluno-agendamentos:{s.Id}"] = mine ? Ids(schedulings.Where(a => a.StudentId == s.Id).Select(a => a.Id)) : "";
            view[$"aluno-mensalidades:{s.Id}"] = mine ? Ids(payments.Where(p => p.StudentId == s.Id).Select(p => p.Id)) : "";
            view[$"aluno-series:{s.Id}"] = mine ? Ids(series.Where(r => r.StudentId == s.Id).Select(r => r.Id)) : "";
            view[$"aluno-matriculas:{s.Id}"] = mine ? Ids(enrollments.Where(e => e.StudentId == s.Id).Select(e => e.Id)) : "";
        }
        foreach (var a in all.Activities)
            view[$"atividade:{a.Id}"] = Found(a.ClientId == x);
        foreach (var p in all.Professionals)
            view[$"profissional:{p.Id}"] = Found(p.ClientId == x);
        foreach (var s in all.Schedulings)
            view[$"agendamento:{s.Id}"] = Found(s.ClientId == x);
        foreach (var s in all.Series)
        {
            view[$"serie:{s.Id}"] = Found(s.ClientId == x);
            view[$"serie-existe:{s.Id}"] = Found(s.ClientId == x);
        }
        foreach (var p in all.Payments)
            view[$"mensalidade:{p.Id}"] = Found(p.ClientId == x);
        foreach (var s in all.Slots)
            view[$"horario:{s.Id}"] = Found(s.ClientId == x);
        foreach (var b in all.Blocks)
        {
            view[$"bloqueio:{b.Id}"] = Found(b.ClientId == x);
            view[$"bloqueio-existe:{b.Id}"] = Found(b.ClientId == x);
        }

        return view;
    }

    /// <summary>
    /// Resultado real das consultas dos repositórios do estúdio com o Cliente X no token.
    /// <paramref name="probe"/> define os identificadores consultados na busca por id.
    /// </summary>
    private static async Task<SortedDictionary<string, string>> ActualViewAsync(string databaseName, Guid x, Dataset probe)
    {
        await using var context = CreateContext(databaseName, x);
        var studentRepository = new StudentRepository(context);
        var schedulingRepository = new SchedulingRepository(context);
        var seriesRepository = new SchedulingSeriesRepository(context);
        var paymentRepository = new MonthlyPaymentRepository(context);
        var slotRepository = new AvailableSlotRepository(context);
        var blockRepository = new TimeBlockRepository(context);
        var activityRepository = new ActivityRepository(context);
        var professionalRepository = new ProfessionalRepository(context);

        // Cada Cliente tem uma Atividade (Materialize); a de X é a única visível com X no token.
        // A ocupação e o bloqueio são consultados no escopo dela.
        var activityId = await context.Activities.Select(a => a.Id).SingleAsync();

        // Identificadores de todos os Clientes: as consultas por lista não podem devolver os dos outros
        var allActivityIds = await context.Activities.IgnoreQueryFilters().Select(a => a.Id).ToListAsync();
        var allProfessionalIds = await context.Professionals.IgnoreQueryFilters().Select(p => p.Id).ToListAsync();

        var view = new SortedDictionary<string, string>
        {
            ["alunos"] = Ids((await studentRepository.GetAllAsync()).Select(s => s.Id)),
            ["alunos:ativos"] = Ids((await studentRepository.GetAllAsync(true)).Select(s => s.Id)),
            ["alunos:inativos"] = Ids((await studentRepository.GetAllAsync(false)).Select(s => s.Id)),
            ["agendamentos"] = Ids((await schedulingRepository.GetAllAsync()).Select(s => s.Id)),
            ["agendamentos:periodo"] = Ids((await schedulingRepository.GetByDateRangeAsync(BaseDate, BaseDate.AddDays(1))).Select(s => s.Id)),
            ["agendamentos:ativos"] = Ids((await schedulingRepository.GetActiveBetweenAsync(BaseDate.AddDays(1))).Select(s => s.Id)),
            ["horarios"] = Ids((await slotRepository.GetAllAsync()).Select(s => s.Id)),
            ["bloqueios"] = Ids((await blockRepository.GetAllAsync()).Select(b => b.Id)),
            ["bloqueios:ativos"] = Ids((await blockRepository.GetAllAsync(true)).Select(b => b.Id)),
            ["mensalidades"] = Ids((await paymentRepository.GetAllAsync()).Select(p => p.Id)),
            ["mensalidades:pendentes"] = Ids((await paymentRepository.GetPendingAsync()).Select(p => p.Id)),
            ["atividades"] = Ids((await activityRepository.GetAllAsync()).Select(a => a.Id)),
            ["atividades:por-ids"] = Ids((await studentRepository.GetActivitiesByIdsAsync(allActivityIds)).Select(a => a.Id)),
            ["atividades:com-padrao"] = Ids((await professionalRepository.GetActiveActivitiesWithDefaultAsync(allProfessionalIds)).Select(a => a.Id)),
            ["horarios:todas-atividades"] = Ids((await activityRepository.GetAllSlotsAsync()).Select(s => s.Id)),
            ["horarios:por-atividade"] = Counts(await activityRepository.CountSlotsByActivityAsync()),
            ["matriculados:por-atividade"] = Counts(await activityRepository.CountActiveEnrolledStudentsByActivityAsync()),
            ["profissionais"] = Ids((await professionalRepository.GetAllAsync()).Select(p => p.Id)),
        };

        for (var d = 0; d < Days; d++)
        {
            var day = BaseDate.AddDays(d);
            foreach (var start in WindowStarts)
            {
                var count = await schedulingRepository.CountActiveInWindowAsync(day, start, start + WindowLength, activityId);
                view[$"lotacao:{d}:{start}"] = count.ToString();
            }
        }

        foreach (var dayOfWeek in Enum.GetValues<DayOfWeek>())
        {
            foreach (var hour in SlotHours)
            {
                var start = TimeSpan.FromHours(hour);
                var end = start + WindowLength;
                view[$"bloqueado:{dayOfWeek}:{hour}"] =
                    (await blockRepository.IsTimeBlockedAsync(dayOfWeek, start, end, activityId)).ToString();
                var overlap = await slotRepository.FindOverlapAsync(dayOfWeek, start, end);
                view[$"horario-sobreposto:{dayOfWeek}:{hour}"] =
                    overlap is null ? "nenhum" : overlap.ClientId == x ? "X" : "OUTRO";
            }
        }

        foreach (var s in probe.Students)
        {
            view[$"aluno:{s.Id}"] = Found(await studentRepository.GetByIdAsync(s.Id) is not null);
            view[$"aluno-existe:{s.Id}"] = Found(await studentRepository.ExistsAsync(s.Id));
            view[$"aluno-por-usuario:{s.UserId}"] = Found(await studentRepository.GetByUserIdAsync(s.UserId) is not null);
            view[$"aluno-agendamentos:{s.Id}"] = Ids((await schedulingRepository.GetByStudentIdAsync(s.Id)).Select(a => a.Id));
            view[$"aluno-mensalidades:{s.Id}"] = Ids((await paymentRepository.GetByStudentIdAsync(s.Id)).Select(p => p.Id));
            view[$"aluno-series:{s.Id}"] = Ids((await seriesRepository.GetByStudentIdAsync(s.Id)).Select(r => r.Id));
            view[$"aluno-matriculas:{s.Id}"] = Ids((await activityRepository.GetEnrollmentsWithActivityAsync(s.Id)).Select(e => e.Id));
        }
        foreach (var a in probe.Activities)
            view[$"atividade:{a.Id}"] = Found(await activityRepository.GetByIdAsync(a.Id) is not null);
        foreach (var p in probe.Professionals)
            view[$"profissional:{p.Id}"] = Found(await professionalRepository.GetByIdAsync(p.Id) is not null);
        foreach (var s in probe.Schedulings)
            view[$"agendamento:{s.Id}"] = Found(await schedulingRepository.GetByIdAsync(s.Id) is not null);
        foreach (var s in probe.Series)
        {
            view[$"serie:{s.Id}"] = Found(await seriesRepository.GetByIdAsync(s.Id) is not null);
            view[$"serie-existe:{s.Id}"] = Found(await seriesRepository.ExistsAsync(s.Id));
        }
        foreach (var p in probe.Payments)
            view[$"mensalidade:{p.Id}"] = Found(await paymentRepository.GetByIdAsync(p.Id) is not null);
        foreach (var s in probe.Slots)
            view[$"horario:{s.Id}"] = Found(await slotRepository.GetByIdAsync(s.Id) is not null);
        foreach (var b in probe.Blocks)
        {
            view[$"bloqueio:{b.Id}"] = Found(await blockRepository.GetByIdAsync(b.Id) is not null);
            view[$"bloqueio-existe:{b.Id}"] = Found(await blockRepository.ExistsAsync(b.Id));
        }

        return view;
    }

    private static void AssertSameView(SortedDictionary<string, string> expected, SortedDictionary<string, string> actual, string step)
    {
        var differences = expected.Keys.Union(actual.Keys)
            .Where(key => !expected.TryGetValue(key, out var e) || !actual.TryGetValue(key, out var a) || e != a)
            .Take(10)
            .Select(key => $"  {key}: esperado [{expected.GetValueOrDefault(key, "<ausente>")}], obtido [{actual.GetValueOrDefault(key, "<ausente>")}]")
            .ToList();

        if (differences.Count > 0)
            Assert.Fail($"{step}:\n{string.Join("\n", differences)}");
    }

    private static async Task CheckIsolationAsync(Scenario scenario)
    {
        var databaseName = Guid.NewGuid().ToString();
        var clientIds = scenario.Clients.Select(_ => Guid.NewGuid()).ToArray();
        var x = clientIds[scenario.TokenClient];

        var initial = new Dataset();
        for (var i = 0; i < clientIds.Length; i++)
            initial.Add(Materialize(clientIds[i], scenario.Clients[i], includeClientRow: true));
        await SeedAsync(databaseName, initial);

        // 1) Toda consulta de X retorna exatamente os registros com ClientId = X;
        //    a busca por id de registro de outro Cliente retorna vazio
        var before = await ActualViewAsync(databaseName, x, initial);
        AssertSameView(ExpectedView(initial, x), before, "Consultas do Cliente X diferentes do esperado");

        // 2) Acrescentar registros de outros Clientes (os demais e um Cliente novo) não muda nada para X
        var newClientId = Guid.NewGuid();
        var otherClients = clientIds.Where(id => id != x).Append(newClientId).ToArray();
        var extra = new Dataset();
        extra.Clients.Add(NewClient(newClientId));
        for (var i = 0; i < scenario.Extra.Length; i++)
            extra.Add(Materialize(otherClients[i % otherClients.Length], scenario.Extra[i], includeClientRow: false));
        await SeedAsync(databaseName, extra);

        var after = await ActualViewAsync(databaseName, x, initial);
        AssertSameView(before, after, "Dados de outros Clientes mudaram as consultas do Cliente X");

        // Os registros novos dos outros Clientes também não aparecem na busca por id de X
        // (chaves "tipo:{id}"; as listas e contagens já foram conferidas acima)
        var extraView = await ActualViewAsync(databaseName, x, extra);
        var expectedExtra = ExpectedView(extra, x);
        var byIdKeys = expectedExtra.Keys.Where(k => k.Split(':') is [_, var id] && Guid.TryParse(id, out _));
        AssertSameView(
            new SortedDictionary<string, string>(byIdKeys.ToDictionary(k => k, k => expectedExtra[k])),
            new SortedDictionary<string, string>(byIdKeys.ToDictionary(k => k, k => extraView[k])),
            "Registro de outro Cliente visível para X");
    }

    // Property 1: Isolamento entre Clientes (client-management), estendida com Atividades,
    // Profissionais, Matrículas e Bloqueios por Atividade (studio-activities, Requisitos 10.1 e 10.2)
    // **Validates: Requirements 1.2, 1.3, 1.4, 1.5**
    // **Validates: Requirements 10.1, 10.2**
    [Property(MaxTest = 200)]
    public Property Property1_IsolamentoEntreClientes()
    {
        return Prop.ForAll(Arb.From(ScenarioGen),
            scenario => CheckIsolationAsync(scenario).GetAwaiter().GetResult());
    }
}
