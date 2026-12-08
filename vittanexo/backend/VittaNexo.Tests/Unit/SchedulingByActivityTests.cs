using Microsoft.EntityFrameworkCore;
using VittaNexo.Application.DTOs;
using VittaNexo.Application.Interfaces;
using VittaNexo.Application.Services;
using VittaNexo.Domain.Entities;
using VittaNexo.Infrastructure.Data;
using VittaNexo.Infrastructure.Repositories;

namespace VittaNexo.Tests.Unit;

/// <summary>
/// Agendamento por Atividade com EF InMemory e os repositórios reais: limite por Matrícula,
/// sobreposição entre Atividades, Responsável gravado, recorrência, transferência, campos do DTO
/// e filtros da agenda geral (Requisitos 7.4, 7.5, 7.7, 7.8, 8.1 a 8.4, 9.1 e 9.4).
/// </summary>
public class SchedulingByActivityTests
{
    // Segunda-feira 7/12/2026; a Semana vai de 7/12 a 13/12
    private static readonly DateTime Monday = new(2026, 12, 7, 0, 0, 0, DateTimeKind.Utc);
    private static readonly Guid ClientA = Guid.NewGuid();

    private readonly string _databaseName = Guid.NewGuid().ToString();

    private static TimeSpan H(int hour, int minute = 0) => new(hour, minute, 0);

    private VittaNexoDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<VittaNexoDbContext>().UseInMemoryDatabase(_databaseName).Options,
            new FixedTenantContext(ClientA));

    private static SchedulingService CreateService(VittaNexoDbContext context, string role) =>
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
            role == "Client" ? "clientedemo" : "usuarioteste",
            role);

    private async Task<T> AsAsync<T>(string role, Func<SchedulingService, Task<T>> action)
    {
        await using var context = CreateContext();
        return await action(CreateService(context, role));
    }

    private async Task<Professional> AddProfessionalAsync(string name)
    {
        await using var context = CreateContext();
        var professional = new Professional { Name = name };
        context.Professionals.Add(professional);
        await context.SaveChangesAsync();
        return professional;
    }

    private async Task<Activity> AddActivityAsync(string name, int defaultCapacity = 5, Guid? defaultProfessionalId = null)
    {
        await using var context = CreateContext();
        var activity = new Activity { Name = name, DefaultCapacity = defaultCapacity, DefaultProfessionalId = defaultProfessionalId };
        context.Activities.Add(activity);
        await context.SaveChangesAsync();
        return activity;
    }

    private async Task<AvailableSlot> AddSlotAsync(Guid activityId, DayOfWeek day, TimeSpan start, TimeSpan end, Guid? professionalId = null)
    {
        await using var context = CreateContext();
        var slot = new AvailableSlot
        {
            ActivityId = activityId, DayOfWeek = day, StartTime = start, EndTime = end, ProfessionalId = professionalId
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
        var student = new Student { Name = name, Email = $"{name}@x.com", UserId = user.Id };
        foreach (var (activityId, weeklyFrequency) in enrollments)
            student.Enrollments.Add(new StudentActivity { StudentId = student.Id, ActivityId = activityId, WeeklyFrequency = weeklyFrequency });
        context.Students.Add(student);
        await context.SaveChangesAsync();
        return student;
    }

    private static CreateSchedulingRequest Booking(Guid studentId, Guid activityId, DateTime date, TimeSpan start, int minutes = 60) => new()
    {
        StudentId = studentId,
        ActivityId = activityId,
        ScheduledDate = date,
        StartTime = start,
        DurationInMinutes = minutes
    };

    private async Task<string> RejectionAsync(string role, CreateSchedulingRequest request)
    {
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => AsAsync(role, s => s.CreateAsync(request)));
        return ex.Message;
    }

    [Fact]
    public async Task WeeklyLimits_AreIndependentPerActivity()
    {
        var pilates = await AddActivityAsync("Pilates");
        var massagem = await AddActivityAsync("Massagem");
        await AddSlotAsync(pilates.Id, DayOfWeek.Monday, H(8), H(9));
        await AddSlotAsync(pilates.Id, DayOfWeek.Wednesday, H(8), H(9));
        await AddSlotAsync(massagem.Id, DayOfWeek.Tuesday, H(8), H(9));
        var student = await AddStudentAsync("aluno", (pilates.Id, 1), (massagem.Id, 1));

        await AsAsync("Student", s => s.CreateAsync(Booking(student.Id, pilates.Id, Monday, H(8))));
        // A aula de Pilates não consome o limite da Massagem
        var massage = await AsAsync("Student", s => s.CreateAsync(Booking(student.Id, massagem.Id, Monday.AddDays(1), H(8))));
        Assert.Equal(massagem.Id, massage.ActivityId);

        Assert.Equal("Limite semanal de Pilates (1 aula) atingido",
            await RejectionAsync("Student", Booking(student.Id, pilates.Id, Monday.AddDays(2), H(8))));

        // Na Semana seguinte o limite recomeça
        await AsAsync("Student", s => s.CreateAsync(Booking(student.Id, pilates.Id, Monday.AddDays(9), H(8))));
    }

    [Fact]
    public async Task WeeklyLimit_IgnoresCancelledBookings()
    {
        var pilates = await AddActivityAsync("Pilates");
        await AddSlotAsync(pilates.Id, DayOfWeek.Monday, H(8), H(9));
        await AddSlotAsync(pilates.Id, DayOfWeek.Wednesday, H(8), H(9));
        var student = await AddStudentAsync("aluno", (pilates.Id, 1));

        var first = await AsAsync("Student", s => s.CreateAsync(Booking(student.Id, pilates.Id, Monday, H(8))));
        await AsAsync("Student", s => s.CancelAsync(first.Id));

        var second = await AsAsync("Student", s => s.CreateAsync(Booking(student.Id, pilates.Id, Monday.AddDays(2), H(8))));
        Assert.Equal("Scheduled", second.Status);
    }

    [Theory]
    [InlineData("Student")]
    [InlineData("Client")]
    public async Task Overlap_AcrossActivities_IsRejected(string role)
    {
        var pilates = await AddActivityAsync("Pilates");
        var massagem = await AddActivityAsync("Massagem");
        await AddSlotAsync(pilates.Id, DayOfWeek.Monday, H(10), H(11));
        await AddSlotAsync(massagem.Id, DayOfWeek.Monday, H(10, 30), H(11, 30));
        var student = await AddStudentAsync("aluno", (pilates.Id, 2), (massagem.Id, 2));

        await AsAsync(role, s => s.CreateAsync(Booking(student.Id, pilates.Id, Monday, H(10))));

        Assert.Equal("O aluno já tem aula neste horário",
            await RejectionAsync(role, Booking(student.Id, massagem.Id, Monday, H(10, 30))));
    }

    [Fact]
    public async Task Capacity_CountsOnlyBookingsOfTheSameActivity()
    {
        var pilates = await AddActivityAsync("Pilates", defaultCapacity: 1);
        var massagem = await AddActivityAsync("Massagem", defaultCapacity: 1);
        await AddSlotAsync(pilates.Id, DayOfWeek.Monday, H(10), H(11));
        await AddSlotAsync(massagem.Id, DayOfWeek.Monday, H(10), H(11));
        var ana = await AddStudentAsync("ana", (massagem.Id, 2));
        var bia = await AddStudentAsync("bia", (pilates.Id, 2));
        var caio = await AddStudentAsync("caio", (pilates.Id, 2));

        await AsAsync("Student", s => s.CreateAsync(Booking(ana.Id, massagem.Id, Monday, H(10))));
        await AsAsync("Student", s => s.CreateAsync(Booking(bia.Id, pilates.Id, Monday, H(10))));

        Assert.Equal("Horário lotado", await RejectionAsync("Student", Booking(caio.Id, pilates.Id, Monday, H(10))));
    }

    [Fact]
    public async Task Create_StoresEffectiveProfessional_OwnOverDefault()
    {
        var ana = await AddProfessionalAsync("Ana");
        var bia = await AddProfessionalAsync("Bia");
        var pilates = await AddActivityAsync("Pilates", defaultProfessionalId: ana.Id);
        await AddSlotAsync(pilates.Id, DayOfWeek.Monday, H(8), H(9));
        await AddSlotAsync(pilates.Id, DayOfWeek.Monday, H(10), H(11), bia.Id);
        var student = await AddStudentAsync("aluno", (pilates.Id, 3));

        var byDefault = await AsAsync("Student", s => s.CreateAsync(Booking(student.Id, pilates.Id, Monday, H(8))));
        var byOwn = await AsAsync("Student", s => s.CreateAsync(Booking(student.Id, pilates.Id, Monday, H(10))));

        Assert.Equal(ana.Id, byDefault.ProfessionalId);
        Assert.Equal("Ana", byDefault.ProfessionalName);
        Assert.Equal(bia.Id, byOwn.ProfessionalId);
        Assert.Equal("Bia", byOwn.ProfessionalName);
        Assert.Equal("Pilates", byOwn.ActivityName);
        Assert.Equal("aluno", byOwn.StudentName);

        await using var context = CreateContext();
        var stored = await context.Schedulings.ToDictionaryAsync(b => b.Id);
        Assert.Equal(ana.Id, stored[byDefault.Id].ProfessionalId);
        Assert.Equal(bia.Id, stored[byOwn.Id].ProfessionalId);
        Assert.All(stored.Values, b => Assert.Equal(pilates.Id, b.ActivityId));
    }

    [Fact]
    public async Task Create_WithoutProfessional_LeavesItUndefined()
    {
        var pilates = await AddActivityAsync("Pilates");
        await AddSlotAsync(pilates.Id, DayOfWeek.Monday, H(8), H(9));
        var student = await AddStudentAsync("aluno", (pilates.Id, 1));

        var dto = await AsAsync("Student", s => s.CreateAsync(Booking(student.Id, pilates.Id, Monday, H(8))));

        Assert.Null(dto.ProfessionalId);
        Assert.Null(dto.ProfessionalName);
    }

    [Fact]
    public async Task Recurring_AppliesRulesPerOccurrence_AndStoresActivityAndProfessional()
    {
        var ana = await AddProfessionalAsync("Ana");
        var pilates = await AddActivityAsync("Pilates", defaultProfessionalId: ana.Id);
        await AddSlotAsync(pilates.Id, DayOfWeek.Monday, H(8), H(9));
        await AddSlotAsync(pilates.Id, DayOfWeek.Thursday, H(8), H(9));
        var student = await AddStudentAsync("aluno", (pilates.Id, 1));

        // Na segunda Semana o Aluno já usou a única aula de Pilates (quinta-feira)
        await AsAsync("Student", s => s.CreateAsync(Booking(student.Id, pilates.Id, Monday.AddDays(10), H(8))));

        var result = await AsAsync("Student", s => s.CreateRecurringAsync(new RecurringSchedulingRequest
        {
            StudentId = student.Id,
            ActivityId = pilates.Id,
            DayOfWeek = DayOfWeek.Monday,
            StartTime = H(8),
            DurationInMinutes = 60,
            StartDate = Monday,
            NumberOfWeeks = 3
        }));

        Assert.Equal(2, result.CreatedSchedulings.Count);
        var failed = Assert.Single(result.FailedOccurrences);
        Assert.Equal(Monday.AddDays(7), failed.Date);
        Assert.Equal("Limite semanal de Pilates (1 aula) atingido", failed.Reason);
        Assert.All(result.CreatedSchedulings, d =>
        {
            Assert.Equal(pilates.Id, d.ActivityId);
            Assert.Equal(ana.Id, d.ProfessionalId);
            Assert.Equal("Ana", d.ProfessionalName);
        });

        await using var context = CreateContext();
        Assert.Equal(pilates.Id, (await context.SchedulingSeries.SingleAsync()).ActivityId);
    }

    [Fact]
    public async Task Recurring_ForStudent_WithoutEnrollment_IsRejected()
    {
        var pilates = await AddActivityAsync("Pilates");
        var massagem = await AddActivityAsync("Massagem");
        await AddSlotAsync(massagem.Id, DayOfWeek.Monday, H(8), H(9));
        var student = await AddStudentAsync("aluno", (pilates.Id, 2));

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => AsAsync("Student", s => s.CreateRecurringAsync(
            new RecurringSchedulingRequest
            {
                StudentId = student.Id,
                ActivityId = massagem.Id,
                DayOfWeek = DayOfWeek.Monday,
                StartTime = H(8),
                StartDate = Monday,
                NumberOfWeeks = 2
            })));

        Assert.Equal("Você não está matriculado nesta atividade", ex.Message);
        await using var context = CreateContext();
        Assert.False(await context.SchedulingSeries.AnyAsync());
    }

    [Fact]
    public async Task Transfer_KeepsActivity_AndStoresProfessionalOfNewSlot()
    {
        var ana = await AddProfessionalAsync("Ana");
        var bia = await AddProfessionalAsync("Bia");
        var pilates = await AddActivityAsync("Pilates", defaultProfessionalId: ana.Id);
        await AddSlotAsync(pilates.Id, DayOfWeek.Monday, H(8), H(9));
        await AddSlotAsync(pilates.Id, DayOfWeek.Wednesday, H(18), H(19), bia.Id);
        var student = await AddStudentAsync("aluno", (pilates.Id, 1));
        var booking = await AsAsync("Student", s => s.CreateAsync(Booking(student.Id, pilates.Id, Monday, H(8))));

        var moved = await AsAsync("Student", s => s.TransferAsync(new TransferSchedulingRequest
        {
            SchedulingId = booking.Id, NewDate = Monday.AddDays(2), NewStartTime = H(18)
        }));

        Assert.NotNull(moved);
        Assert.Equal(pilates.Id, moved!.ActivityId);
        Assert.Equal(bia.Id, moved.ProfessionalId);
        Assert.Equal("Bia", moved.ProfessionalName);

        await using var context = CreateContext();
        var stored = await context.Schedulings.SingleAsync();
        Assert.Equal(pilates.Id, stored.ActivityId);
        Assert.Equal(bia.Id, stored.ProfessionalId);
        Assert.Equal(H(18), stored.StartTime);
    }

    [Fact]
    public async Task Transfer_ToSlotOfAnotherActivity_IsRejected()
    {
        var pilates = await AddActivityAsync("Pilates");
        var massagem = await AddActivityAsync("Massagem");
        await AddSlotAsync(pilates.Id, DayOfWeek.Monday, H(8), H(9));
        await AddSlotAsync(massagem.Id, DayOfWeek.Tuesday, H(8), H(9));
        var student = await AddStudentAsync("aluno", (pilates.Id, 2), (massagem.Id, 2));
        var booking = await AsAsync("Client", s => s.CreateAsync(Booking(student.Id, pilates.Id, Monday, H(8))));

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => AsAsync("Client", s => s.TransferAsync(
            new TransferSchedulingRequest { SchedulingId = booking.Id, NewDate = Monday.AddDays(1), NewStartTime = H(8) })));

        Assert.Equal("Este horário não está liberado na agenda", ex.Message);
    }

    [Fact]
    public async Task Transfer_ToAnotherWeek_ForStudent_AppliesLimitOfActivity()
    {
        var pilates = await AddActivityAsync("Pilates");
        await AddSlotAsync(pilates.Id, DayOfWeek.Monday, H(8), H(9));
        await AddSlotAsync(pilates.Id, DayOfWeek.Wednesday, H(8), H(9));
        var student = await AddStudentAsync("aluno", (pilates.Id, 1));
        var thisWeek = await AsAsync("Student", s => s.CreateAsync(Booking(student.Id, pilates.Id, Monday, H(8))));
        await AsAsync("Student", s => s.CreateAsync(Booking(student.Id, pilates.Id, Monday.AddDays(7), H(8))));

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => AsAsync("Student", s => s.TransferAsync(
            new TransferSchedulingRequest { SchedulingId = thisWeek.Id, NewDate = Monday.AddDays(9), NewStartTime = H(8) })));
        Assert.Equal("Limite semanal de Pilates (1 aula) atingido", ex.Message);

        // Na mesma Semana o limite não muda; o estúdio também pode passar dele
        var sameWeek = await AsAsync("Student", s => s.TransferAsync(
            new TransferSchedulingRequest { SchedulingId = thisWeek.Id, NewDate = Monday.AddDays(2), NewStartTime = H(8) }));
        Assert.Equal(Monday.AddDays(2), sameWeek!.ScheduledDate);
        var byStudio = await AsAsync("Client", s => s.TransferAsync(
            new TransferSchedulingRequest { SchedulingId = thisWeek.Id, NewDate = Monday.AddDays(9), NewStartTime = H(8) }));
        Assert.Equal(Monday.AddDays(9), byStudio!.ScheduledDate);
    }

    [Fact]
    public async Task Agenda_ReturnsActivityAndProfessional_AndFilters()
    {
        var ana = await AddProfessionalAsync("Ana");
        var bia = await AddProfessionalAsync("Bia");
        var pilates = await AddActivityAsync("Pilates", defaultProfessionalId: ana.Id);
        var massagem = await AddActivityAsync("Massagem", defaultProfessionalId: bia.Id);
        await AddSlotAsync(pilates.Id, DayOfWeek.Monday, H(8), H(9));
        await AddSlotAsync(pilates.Id, DayOfWeek.Monday, H(10), H(11), bia.Id);
        await AddSlotAsync(massagem.Id, DayOfWeek.Monday, H(14), H(15));
        await AddSlotAsync(massagem.Id, DayOfWeek.Monday, H(16), H(17));
        var student = await AddStudentAsync("aluno", (pilates.Id, 5), (massagem.Id, 5));

        var pilatesAna = await AsAsync("Client", s => s.CreateAsync(Booking(student.Id, pilates.Id, Monday, H(8))));
        var pilatesBia = await AsAsync("Client", s => s.CreateAsync(Booking(student.Id, pilates.Id, Monday, H(10))));
        var massagemBia = await AsAsync("Client", s => s.CreateAsync(Booking(student.Id, massagem.Id, Monday, H(14))));

        var all = (await AsAsync("Client", s => s.GetAllAsync(Monday, Monday))).ToList();
        Assert.Equal(3, all.Count);
        var first = all.Single(d => d.Id == pilatesAna.Id);
        Assert.Equal(pilates.Id, first.ActivityId);
        Assert.Equal("Pilates", first.ActivityName);
        Assert.Equal(ana.Id, first.ProfessionalId);
        Assert.Equal("Ana", first.ProfessionalName);

        var byActivity = await AsAsync("Client", s => s.GetAllAsync(Monday, Monday, activityId: pilates.Id));
        Assert.Equal(new[] { pilatesAna.Id, pilatesBia.Id }.OrderBy(i => i), byActivity.Select(d => d.Id).OrderBy(i => i));

        var byProfessional = await AsAsync("Client", s => s.GetAllAsync(Monday, Monday, professionalId: bia.Id));
        Assert.Equal(new[] { pilatesBia.Id, massagemBia.Id }.OrderBy(i => i), byProfessional.Select(d => d.Id).OrderBy(i => i));

        var both = await AsAsync("Client", s => s.GetAllAsync(Monday, Monday, activityId: massagem.Id, professionalId: bia.Id));
        Assert.Equal(massagemBia.Id, Assert.Single(both).Id);

        // Os agendamentos do Aluno também trazem a Atividade e o Responsável
        var mine = (await AsAsync("Student", s => s.GetByStudentAsync(student.Id))).Single(d => d.Id == massagemBia.Id);
        Assert.Equal("Massagem", mine.ActivityName);
        Assert.Equal("Bia", mine.ProfessionalName);
    }
}
