using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using VittaNexo.Application.DTOs;
using VittaNexo.Application.Interfaces;
using VittaNexo.Application.Services;
using VittaNexo.Domain.Entities;
using VittaNexo.Infrastructure.Data;
using VittaNexo.Infrastructure.Repositories;

namespace VittaNexo.Tests.Unit;

/// <summary>
/// Casos de exemplo que faltavam nos testes de Atividades, Profissionais, Matrículas e agendamento
/// (tarefa 3.9), com EF InMemory e os repositórios reais: validações na edição, Atividade inativa e
/// reativada de ponta a ponta, histórico do Profissional desativado, Profissional reativado,
/// remoção de Matrícula, dispensas do Cliente e lacunas de auditoria.
/// </summary>
public class ActivitiesCoverageTests
{
    // Quarta, 9/12/2026, 12:00 em São Paulo (15:00 UTC)
    private static readonly DateTime UtcNow = new(2026, 12, 9, 15, 0, 0, DateTimeKind.Utc);
    private static readonly TimeProvider Clock = new FixedTimeProvider(new DateTimeOffset(UtcNow));

    // Segunda-feira seguinte (14/12/2026) e uma segunda-feira passada (30/11/2026)
    private static readonly DateTime NextMonday = new(2026, 12, 14, 0, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime PastMonday = new(2026, 11, 30, 0, 0, 0, DateTimeKind.Utc);

    private static readonly Guid ClientA = Guid.NewGuid();
    private static readonly Guid UserId = Guid.NewGuid();
    private const string Username = "clientedemo";

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }

    private readonly string _databaseName = Guid.NewGuid().ToString();

    private static TimeSpan H(int hour, int minute = 0) => new(hour, minute, 0);

    private VittaNexoDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<VittaNexoDbContext>().UseInMemoryDatabase(_databaseName).Options,
            new FixedTenantContext(ClientA));

    // ---------------------------------------------------------------- serviços

    private static ActivityService ActivityServiceOf(VittaNexoDbContext context) =>
        new(new ActivityRepository(context), new ProfessionalRepository(context), new AuditLogRepository(context),
            Clock, UserId, Username);

    private static ProfessionalService ProfessionalServiceOf(VittaNexoDbContext context) =>
        new(new ProfessionalRepository(context), new AuditLogRepository(context), Clock, UserId, Username);

    private static AvailableSlotService SlotServiceOf(VittaNexoDbContext context) =>
        new(new AvailableSlotRepository(context),
            new ActivityRepository(context),
            new ProfessionalRepository(context),
            new SchedulingRepository(context),
            new TimeBlockRepository(context),
            new AuditLogRepository(context),
            UserId,
            Username,
            () => UtcNow);

    private static StudentService StudentServiceOf(VittaNexoDbContext context) =>
        new(new StudentRepository(context),
            new UserRepository(context),
            new MonthlyPaymentRepository(context),
            new SchedulingRepository(context),
            new AuditLogRepository(context),
            new ClientRepository(context),
            new FixedTenantContext(ClientA),
            UserId,
            Username);

    private static SchedulingService SchedulingServiceOf(VittaNexoDbContext context, string role) =>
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
            UserId,
            role == "Client" ? Username : "usuarioteste",
            role);

    private async Task<T> WithAsync<T>(Func<VittaNexoDbContext, Task<T>> action)
    {
        await using var context = CreateContext();
        return await action(context);
    }

    // ---------------------------------------------------------------- dados

    private async Task<Activity> AddActivityAsync(
        string name, int defaultCapacity = 5, Guid? defaultProfessionalId = null, bool isActive = true)
    {
        await using var context = CreateContext();
        var activity = new Activity
        {
            Name = name,
            DefaultDurationMinutes = 60,
            DefaultCapacity = defaultCapacity,
            DefaultProfessionalId = defaultProfessionalId,
            IsActive = isActive
        };
        context.Activities.Add(activity);
        await context.SaveChangesAsync();
        return activity;
    }

    private async Task<Professional> AddProfessionalAsync(string name, bool isActive = true)
    {
        await using var context = CreateContext();
        var professional = new Professional { Name = name, IsActive = isActive };
        context.Professionals.Add(professional);
        await context.SaveChangesAsync();
        return professional;
    }

    private async Task<AvailableSlot> AddSlotAsync(
        Guid activityId, DayOfWeek day, TimeSpan start, TimeSpan end, Guid? professionalId = null)
    {
        await using var context = CreateContext();
        var slot = new AvailableSlot
        {
            ActivityId = activityId,
            DayOfWeek = day,
            StartTime = start,
            EndTime = end,
            ProfessionalId = professionalId
        };
        context.AvailableSlots.Add(slot);
        await context.SaveChangesAsync();
        return slot;
    }

    /// <summary>Aluno com Usuário e as Matrículas informadas (Atividade, Frequência_Semanal).</summary>
    private async Task<Student> AddStudentAsync(string name, params (Guid ActivityId, int WeeklyFrequency)[] enrollments)
    {
        await using var context = CreateContext();
        var user = new User { Username = name, Role = UserRole.Student, ClientId = ClientA };
        context.Users.Add(user);
        var student = new Student { Name = name, Email = $"{name}@x.com", UserId = user.Id, IsActive = true, DueDay = 10 };
        foreach (var (activityId, weeklyFrequency) in enrollments)
            student.Enrollments.Add(new StudentActivity
            {
                StudentId = student.Id, ActivityId = activityId, WeeklyFrequency = weeklyFrequency
            });
        context.Students.Add(student);
        await context.SaveChangesAsync();
        return student;
    }

    private async Task<Scheduling> AddBookingAsync(
        Guid activityId, Guid studentId, DateTime date, TimeSpan start, TimeSpan end, Guid? professionalId = null)
    {
        await using var context = CreateContext();
        var booking = new Scheduling
        {
            ActivityId = activityId,
            ProfessionalId = professionalId,
            StudentId = studentId,
            ScheduledDate = date,
            StartTime = start,
            EndTime = end,
            Status = SchedulingStatus.Scheduled
        };
        context.Schedulings.Add(booking);
        await context.SaveChangesAsync();
        return booking;
    }

    private async Task<List<AuditLog>> AuditsAsync(string entityName, Guid entityId)
    {
        await using var context = CreateContext();
        return await context.AuditLogs
            .Where(a => a.EntityName == entityName && a.EntityId == entityId)
            .OrderBy(a => a.CreatedAt)
            .ToListAsync();
    }

    private static SaveActivityRequest ActivityRequest(
        string? name = "Pilates", int? duration = 60, int? capacity = 5, Guid? professionalId = null) =>
        new() { Name = name, DefaultDurationMinutes = duration, DefaultCapacity = capacity, DefaultProfessionalId = professionalId };

    private static CreateSchedulingRequest Booking(Guid studentId, Guid activityId, DateTime date, TimeSpan start) => new()
    {
        StudentId = studentId,
        ActivityId = activityId,
        ScheduledDate = date,
        StartTime = start,
        DurationInMinutes = 60
    };

    private static UpdateStudentRequest StudentUpdate(Student student, params (Guid ActivityId, int WeeklyFrequency)[] enrollments) => new()
    {
        Name = student.Name,
        Email = student.Email,
        DueDay = 10,
        IsActive = true,
        Enrollments = enrollments
            .Select(e => new EnrollmentRequest { ActivityId = e.ActivityId, WeeklyFrequency = e.WeeklyFrequency })
            .ToList()
    };

    private async Task<List<(Guid ActivityId, int WeeklyFrequency)>> EnrollmentsInDbAsync(Guid studentId)
    {
        await using var context = CreateContext();
        return (await context.StudentActivities.Where(e => e.StudentId == studentId).ToListAsync())
            .Select(e => (e.ActivityId, e.WeeklyFrequency))
            .OrderBy(e => e.ActivityId)
            .ToList();
    }

    // ================================================================ Atividades

    public static TheoryData<string?, int?, int?, string> InvalidActivityEdits => new()
    {
        { "", 60, 5, ActivityService.NameMessage },
        { new string('a', 101), 60, 5, ActivityService.NameMessage },
        { "Pilates", 4, 5, ActivityService.DurationMessage },
        { "Pilates", 60, 0, ActivityService.CapacityMessage },
        { "Pilates", 60, 501, ActivityService.CapacityMessage }
    };

    /// <summary>Requisitos 1.2, 1.3, 1.4 e 1.7: a edição aplica os mesmos limites do cadastro, sem alterar nada.</summary>
    [Theory]
    [MemberData(nameof(InvalidActivityEdits))]
    public async Task Atividade_EdicaoForaDosLimites_RecusadaSemAlterar(string? name, int? duration, int? capacity, string message)
    {
        var pilates = await WithAsync(c => ActivityServiceOf(c).CreateAsync(ActivityRequest("Pilates", 50, 8)));

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            WithAsync(c => ActivityServiceOf(c).UpdateAsync(pilates.Id, ActivityRequest(name, duration, capacity))));

        Assert.Equal(message, ex.Message);
        await using var context = CreateContext();
        var stored = await context.Activities.SingleAsync();
        Assert.Equal(("Pilates", 50, 8), (stored.Name, stored.DefaultDurationMinutes, stored.DefaultCapacity));
        Assert.Single(await AuditsAsync(nameof(Activity), pilates.Id));
    }

    /// <summary>
    /// Requisitos 1.9, 1.10 e 8.1: a Atividade desativada recusa reserva (Aluno e Cliente), recorrência
    /// e Horário novo; reativada, volta a aceitar. A reativação é auditada com os valores (13.1).
    /// </summary>
    [Fact]
    public async Task Atividade_DesativadaRecusaReservaRecorrenciaEHorario_ReativadaVoltaAAceitar()
    {
        var pilates = await WithAsync(c => ActivityServiceOf(c).CreateAsync(ActivityRequest("Pilates")));
        await AddSlotAsync(pilates.Id, DayOfWeek.Monday, H(8), H(9));
        var student = await AddStudentAsync("aluno", (pilates.Id, 2));
        var newSlot = new SaveAvailableSlotRequest
        {
            ActivityId = pilates.Id, DayOfWeek = DayOfWeek.Tuesday, StartTime = H(9), EndTime = H(10)
        };
        var recurring = new RecurringSchedulingRequest
        {
            StudentId = student.Id,
            ActivityId = pilates.Id,
            DayOfWeek = DayOfWeek.Monday,
            StartTime = H(8),
            StartDate = NextMonday.AddDays(7),
            NumberOfWeeks = 2
        };

        await WithAsync(c => ActivityServiceOf(c).DeactivateAsync(pilates.Id));

        foreach (var role in new[] { "Student", "Client" })
        {
            var booking = await Assert.ThrowsAsync<InvalidOperationException>(() =>
                WithAsync(c => SchedulingServiceOf(c, role).CreateAsync(Booking(student.Id, pilates.Id, NextMonday, H(8)))));
            Assert.Equal("Esta atividade está inativa", booking.Message);
        }

        var series = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            WithAsync(c => SchedulingServiceOf(c, "Client").CreateRecurringAsync(recurring)));
        Assert.Equal("Esta atividade está inativa", series.Message);

        var slot = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            WithAsync(c => SlotServiceOf(c).CreateAsync(newSlot)));
        Assert.Equal("Esta atividade está inativa", slot.Message);

        await using (var context = CreateContext())
        {
            Assert.Empty(await context.Schedulings.ToListAsync());
            Assert.Empty(await context.SchedulingSeries.ToListAsync());
            Assert.Single(await context.AvailableSlots.ToListAsync());
        }

        await WithAsync(c => ActivityServiceOf(c).ActivateAsync(pilates.Id));

        var created = await WithAsync(c => SchedulingServiceOf(c, "Student").CreateAsync(Booking(student.Id, pilates.Id, NextMonday, H(8))));
        Assert.Equal(pilates.Id, created.ActivityId);
        var result = await WithAsync(c => SchedulingServiceOf(c, "Client").CreateRecurringAsync(recurring));
        Assert.Equal(2, result.CreatedSchedulings.Count);
        var slotDto = await WithAsync(c => SlotServiceOf(c).CreateAsync(newSlot));
        Assert.Equal(pilates.Id, slotDto.ActivityId);

        var audits = await AuditsAsync(nameof(Activity), pilates.Id);
        Assert.Equal(
            new[] { AuditOperations.Create, AuditOperations.Deactivate, AuditOperations.Activate },
            audits.Select(a => a.Operation));
        var activate = audits[2];
        Assert.Equal((UserId, Username), (activate.UserId, activate.Username));
        Assert.False(JsonDocument.Parse(activate.PreviousValue!).RootElement.GetProperty("IsActive").GetBoolean());
        Assert.True(JsonDocument.Parse(activate.NewValue!).RootElement.GetProperty("IsActive").GetBoolean());
    }

    /// <summary>Requisito 8.1: a recorrência exige a Atividade.</summary>
    [Fact]
    public async Task Recorrencia_SemAtividade_RecusadaSemCriarSerie()
    {
        var pilates = await AddActivityAsync("Pilates");
        await AddSlotAsync(pilates.Id, DayOfWeek.Monday, H(8), H(9));
        var student = await AddStudentAsync("aluno", (pilates.Id, 2));

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            WithAsync(c => SchedulingServiceOf(c, "Client").CreateRecurringAsync(new RecurringSchedulingRequest
            {
                StudentId = student.Id,
                ActivityId = Guid.Empty,
                DayOfWeek = DayOfWeek.Monday,
                StartTime = H(8),
                StartDate = NextMonday,
                NumberOfWeeks = 2
            })));

        Assert.Equal("Atividade não encontrada", ex.Message);
        await using var context = CreateContext();
        Assert.False(await context.SchedulingSeries.AnyAsync());
        Assert.False(await context.Schedulings.AnyAsync());
    }

    /// <summary>Requisito 13.3: troca do Responsável padrão sem Aulas_Futuras afetadas só registra a edição.</summary>
    [Fact]
    public async Task TrocaDoPadraoSemAulasFuturas_NaoRegistraTrocaDeResponsavel()
    {
        var ana = await AddProfessionalAsync("Ana");
        var pilates = await WithAsync(c => ActivityServiceOf(c).CreateAsync(ActivityRequest("Pilates")));
        await AddSlotAsync(pilates.Id, DayOfWeek.Monday, H(8), H(9));

        var updated = await WithAsync(c => ActivityServiceOf(c).UpdateAsync(pilates.Id, ActivityRequest("Pilates", professionalId: ana.Id)));

        Assert.Equal(ana.Id, updated.DefaultProfessionalId);
        var audits = await AuditsAsync(nameof(Activity), pilates.Id);
        Assert.Equal(new[] { AuditOperations.Create, AuditOperations.Update }, audits.Select(a => a.Operation));
        Assert.Null(JsonDocument.Parse(audits[1].PreviousValue!).RootElement.GetProperty("DefaultProfessionalId").GetString());
        Assert.Equal(ana.Id, JsonDocument.Parse(audits[1].NewValue!).RootElement.GetProperty("DefaultProfessionalId").GetGuid());
    }

    // ================================================================ Profissionais

    /// <summary>Requisito 2.2: nome de 1 caractere é o menor aceito.</summary>
    [Fact]
    public async Task Profissional_NomeComUmCaractere_Aceito()
    {
        var created = await WithAsync(c => ProfessionalServiceOf(c).CreateAsync(new SaveProfessionalRequest { Name = "A" }));

        Assert.Equal("A", created.Name);
    }

    /// <summary>Requisito 2.3: formatos válidos de e-mail são aceitos.</summary>
    [Theory]
    [InlineData("ana@estudio.com.br")]
    [InlineData("ana.lima+agenda@estudio.io")]
    [InlineData("A@B.CO")]
    public async Task Profissional_EmailValido_Aceito(string email)
    {
        var created = await WithAsync(c => ProfessionalServiceOf(c).CreateAsync(new SaveProfessionalRequest { Name = "Ana", Email = email }));

        Assert.Equal(email, created.Email);
    }

    /// <summary>Requisito 2.3: e-mail de até 200 caracteres é aceito; acima disso, recusado.</summary>
    [Fact]
    public async Task Profissional_EmailNoLimiteDe200Caracteres()
    {
        var longest = new string('a', 188) + "@estudio.com";   // 200
        var tooLong = new string('a', 189) + "@estudio.com";   // 201

        var created = await WithAsync(c => ProfessionalServiceOf(c).CreateAsync(new SaveProfessionalRequest { Name = "Ana", Email = longest }));
        Assert.Equal(200, created.Email!.Length);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            WithAsync(c => ProfessionalServiceOf(c).CreateAsync(new SaveProfessionalRequest { Name = "Bia", Email = tooLong })));
        Assert.Equal(ProfessionalService.EmailInvalidMessage, ex.Message);
    }

    public static TheoryData<string?, string?, string> InvalidProfessionalEdits => new()
    {
        { "", null, ProfessionalService.NameMessage },
        { new string('a', 201), null, ProfessionalService.NameMessage },
        { "Ana", "ana@", ProfessionalService.EmailInvalidMessage },
        { "Ana", "ana@estudio", ProfessionalService.EmailInvalidMessage }
    };

    /// <summary>Requisitos 2.2 e 2.3 na edição: recusada sem alterar o registro nem auditar.</summary>
    [Theory]
    [MemberData(nameof(InvalidProfessionalEdits))]
    public async Task Profissional_EdicaoInvalida_RecusadaSemAlterar(string? name, string? email, string message)
    {
        var ana = await WithAsync(c => ProfessionalServiceOf(c).CreateAsync(
            new SaveProfessionalRequest { Name = "Ana", Email = "ana@estudio.com" }));

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            WithAsync(c => ProfessionalServiceOf(c).UpdateAsync(ana.Id, new SaveProfessionalRequest { Name = name, Email = email })));

        Assert.Equal(message, ex.Message);
        await using var context = CreateContext();
        var stored = await context.Professionals.SingleAsync();
        Assert.Equal(("Ana", "ana@estudio.com"), (stored.Name, stored.Email));
        Assert.Single(await AuditsAsync(nameof(Professional), ana.Id));
    }

    /// <summary>Requisito 2.5: com exatamente 5 vínculos, a recusa lista todos, sem "e mais".</summary>
    [Fact]
    public async Task Profissional_DesativacaoComCincoVinculos_ListaTodosSemEMais()
    {
        var ana = await AddProfessionalAsync("Ana");
        await AddActivityAsync("Pilates", defaultProfessionalId: ana.Id);
        var massagem = await AddActivityAsync("Massagem");
        foreach (var day in new[] { DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday })
            await AddSlotAsync(massagem.Id, day, H(8), H(9), ana.Id);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            WithAsync(c => ProfessionalServiceOf(c).DeactivateAsync(ana.Id)));

        Assert.Equal(
            "Este profissional é responsável por: Pilates (padrão), Massagem seg 08:00–09:00, " +
            "Massagem ter 08:00–09:00, Massagem qua 08:00–09:00, Massagem qui 08:00–09:00. " +
            "Troque o responsável antes de desativar.",
            ex.Message);
    }

    /// <summary>Requisito 2.6: desativar o Profissional mantém o Responsável gravado nas aulas.</summary>
    [Fact]
    public async Task Profissional_Desativado_MantemOHistoricoDeAulas()
    {
        var ana = await AddProfessionalAsync("Ana");
        var pilates = await AddActivityAsync("Pilates");
        await AddSlotAsync(pilates.Id, DayOfWeek.Monday, H(8), H(9));
        var student = await AddStudentAsync("aluno", (pilates.Id, 2));
        var past = await AddBookingAsync(pilates.Id, student.Id, PastMonday, H(8), H(9), ana.Id);
        var future = await AddBookingAsync(pilates.Id, student.Id, NextMonday, H(8), H(9), ana.Id);

        var deactivated = await WithAsync(c => ProfessionalServiceOf(c).DeactivateAsync(ana.Id));
        Assert.False(deactivated.IsActive);

        await using (var context = CreateContext())
        {
            Assert.Equal(ana.Id, (await context.Schedulings.SingleAsync(s => s.Id == past.Id)).ProfessionalId);
            Assert.Equal(ana.Id, (await context.Schedulings.SingleAsync(s => s.Id == future.Id)).ProfessionalId);
        }

        var agenda = (await WithAsync(c => SchedulingServiceOf(c, "Client").GetAllAsync(PastMonday, NextMonday))).ToList();
        Assert.Equal(2, agenda.Count);
        Assert.All(agenda, d => Assert.Equal((ana.Id, "Ana"), (d.ProfessionalId!.Value, d.ProfessionalName)));
    }

    /// <summary>Requisito 2.7: o Profissional reativado volta a poder ser Responsável padrão e próprio.</summary>
    [Fact]
    public async Task Profissional_Reativado_PodeSerEscolhidoDeNovo()
    {
        var ana = await AddProfessionalAsync("Ana", isActive: false);
        var pilates = await AddActivityAsync("Pilates");
        var ownSlot = new SaveAvailableSlotRequest
        {
            ActivityId = pilates.Id, DayOfWeek = DayOfWeek.Monday, StartTime = H(8), EndTime = H(9), ProfessionalId = ana.Id
        };

        var asDefault = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            WithAsync(c => ActivityServiceOf(c).CreateAsync(ActivityRequest("Massagem", professionalId: ana.Id))));
        Assert.Equal("Escolha um profissional ativo", asDefault.Message);
        var asOwn = await Assert.ThrowsAsync<InvalidOperationException>(() => WithAsync(c => SlotServiceOf(c).CreateAsync(ownSlot)));
        Assert.Equal("Escolha um profissional ativo", asOwn.Message);

        await WithAsync(c => ProfessionalServiceOf(c).ActivateAsync(ana.Id));

        var massagem = await WithAsync(c => ActivityServiceOf(c).CreateAsync(ActivityRequest("Massagem", professionalId: ana.Id)));
        Assert.Equal("Ana", massagem.DefaultProfessionalName);
        var slot = await WithAsync(c => SlotServiceOf(c).CreateAsync(ownSlot));
        Assert.Equal(ana.Id, slot.ProfessionalId);
    }

    // ================================================================ Matrículas

    /// <summary>Requisito 3.2: 1 e 14 são os limites aceitos da Frequência_Semanal.</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(14)]
    public async Task Matricula_FrequenciaNosLimites_Aceita(int frequency)
    {
        var pilates = await AddActivityAsync("Pilates");
        var student = await AddStudentAsync("aluno", (pilates.Id, 2));

        var dto = await WithAsync(c => StudentServiceOf(c).UpdateAsync(student.Id, StudentUpdate(student, (pilates.Id, frequency))));

        Assert.Equal(frequency, Assert.Single(dto.Enrollments).WeeklyFrequency);
        Assert.Equal(new[] { (pilates.Id, frequency) }, await EnrollmentsInDbAsync(student.Id));
    }

    /// <summary>Requisitos 3.2 e 3.3 na edição: recusada sem mudar as Matrículas gravadas nem auditar.</summary>
    [Theory]
    [InlineData(0, false, "A frequência semanal deve ficar entre 1 e 14 aulas")]
    [InlineData(15, false, "A frequência semanal deve ficar entre 1 e 14 aulas")]
    [InlineData(3, true, "A mesma atividade aparece mais de uma vez")]
    public async Task Matricula_EdicaoInvalida_RecusadaSemAlterar(int frequency, bool duplicate, string message)
    {
        var pilates = await AddActivityAsync("Pilates");
        var massagem = await AddActivityAsync("Massagem");
        var student = await AddStudentAsync("aluno", (pilates.Id, 2));
        var request = duplicate
            ? StudentUpdate(student, (massagem.Id, 1), (massagem.Id, frequency))
            : StudentUpdate(student, (pilates.Id, 2), (massagem.Id, frequency));

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            WithAsync(c => StudentServiceOf(c).UpdateAsync(student.Id, request)));

        Assert.Equal(message, ex.Message);
        Assert.Equal(new[] { (pilates.Id, 2) }, await EnrollmentsInDbAsync(student.Id));
        Assert.Empty(await AuditsAsync(nameof(Student), student.Id));
    }

    /// <summary>
    /// Requisitos 3.7 e 13.2: remover a Matrícula mantém as Aulas_Futuras do Aluno nessa Atividade,
    /// e a auditoria traz as Matrículas anteriores e as novas com o nome da Atividade.
    /// </summary>
    [Fact]
    public async Task Matricula_Removida_MantemAsAulasFuturasEAudita()
    {
        var pilates = await AddActivityAsync("Pilates");
        var massagem = await AddActivityAsync("Massagem");
        var student = await AddStudentAsync("aluno", (pilates.Id, 2), (massagem.Id, 1));
        var first = await AddBookingAsync(massagem.Id, student.Id, NextMonday, H(10), H(11));
        var second = await AddBookingAsync(massagem.Id, student.Id, NextMonday.AddDays(7), H(10), H(11));

        var dto = await WithAsync(c => StudentServiceOf(c).UpdateAsync(student.Id, StudentUpdate(student, (pilates.Id, 2))));

        Assert.Equal(new[] { "Pilates" }, dto.Enrollments.Select(e => e.ActivityName));
        Assert.Equal(new[] { (pilates.Id, 2) }, await EnrollmentsInDbAsync(student.Id));
        await using (var context = CreateContext())
        {
            var bookings = await context.Schedulings.Where(s => s.ActivityId == massagem.Id).ToListAsync();
            Assert.Equal(new[] { first.Id, second.Id }.OrderBy(i => i), bookings.Select(b => b.Id).OrderBy(i => i));
            Assert.All(bookings, b => Assert.Equal(SchedulingStatus.Scheduled, b.Status));
        }

        var log = Assert.Single(await AuditsAsync(nameof(Student), student.Id), a => a.Operation == AuditOperations.UpdateEnrollments);
        Assert.Equal((UserId, Username), (log.UserId, log.Username));
        static List<(string, int)> Read(string? json) => JsonDocument.Parse(json!).RootElement.EnumerateArray()
            .Select(e => (e.GetProperty("ActivityName").GetString()!, e.GetProperty("WeeklyFrequency").GetInt32()))
            .ToList();
        Assert.Equal(new[] { ("Massagem", 1), ("Pilates", 2) }, Read(log.PreviousValue));
        Assert.Equal(new[] { ("Pilates", 2) }, Read(log.NewValue));
    }

    // ================================================================ Agendamento pelo Cliente

    /// <summary>
    /// Requisito 7.9 com os repositórios reais: o Cliente agenda sem Matrícula, acima do limite
    /// semanal e acima da lotação, mas continua preso aos Horários da Atividade (7.6).
    /// </summary>
    [Fact]
    public async Task Cliente_DispensaMatriculaLimiteELotacao_MasExigeHorarioDaAtividade()
    {
        var pilates = await AddActivityAsync("Pilates", defaultCapacity: 1);
        var massagem = await AddActivityAsync("Massagem");
        await AddSlotAsync(pilates.Id, DayOfWeek.Monday, H(8), H(9));
        await AddSlotAsync(pilates.Id, DayOfWeek.Wednesday, H(8), H(9));
        await AddSlotAsync(massagem.Id, DayOfWeek.Tuesday, H(10), H(11));
        var ana = await AddStudentAsync("ana", (pilates.Id, 1));
        var bia = await AddStudentAsync("bia", (pilates.Id, 1));

        // Bia ocupa a única vaga de segunda; para outro Aluno o horário está lotado
        await WithAsync(c => SchedulingServiceOf(c, "Student").CreateAsync(Booking(bia.Id, pilates.Id, NextMonday, H(8))));
        var full = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            WithAsync(c => SchedulingServiceOf(c, "Student").CreateAsync(Booking(ana.Id, pilates.Id, NextMonday, H(8)))));
        Assert.Equal("Horário lotado", full.Message);

        var overCapacity = await WithAsync(c => SchedulingServiceOf(c, "Client").CreateAsync(Booking(ana.Id, pilates.Id, NextMonday, H(8))));
        var overLimit = await WithAsync(c => SchedulingServiceOf(c, "Client").CreateAsync(Booking(ana.Id, pilates.Id, NextMonday.AddDays(2), H(8))));
        var notEnrolled = await WithAsync(c => SchedulingServiceOf(c, "Client").CreateAsync(Booking(ana.Id, massagem.Id, NextMonday.AddDays(1), H(10))));

        Assert.Equal(pilates.Id, overCapacity.ActivityId);
        Assert.Equal(pilates.Id, overLimit.ActivityId);
        Assert.Equal(("Massagem", massagem.Id), (notEnrolled.ActivityName, notEnrolled.ActivityId));

        // Terça 08:00 é Horário de nenhuma Atividade; terça 10:00 é da Massagem, não do Pilates
        foreach (var (date, start) in new[] { (NextMonday.AddDays(1), H(8)), (NextMonday.AddDays(1), H(10)) })
        {
            var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
                WithAsync(c => SchedulingServiceOf(c, "Client").CreateAsync(Booking(bia.Id, pilates.Id, date, start))));
            Assert.Equal("Este horário não está liberado na agenda", ex.Message);
        }

        await using var context = CreateContext();
        Assert.Equal(4, await context.Schedulings.CountAsync());
    }
}
