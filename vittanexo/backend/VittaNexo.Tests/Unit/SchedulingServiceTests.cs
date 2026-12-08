using Moq;
using VittaNexo.Application.DTOs;
using VittaNexo.Application.Interfaces;
using VittaNexo.Application.Services;
using VittaNexo.Domain.Entities;

namespace VittaNexo.Tests.Unit;

/// <summary>
/// Regras da reserva por Atividade com repositórios simulados: mensagens e ordem das validações
/// (1.9, 7.4 a 7.9). Os cenários com banco ficam em <see cref="SchedulingByActivityTests"/>.
/// </summary>
public class SchedulingServiceTests
{
    private readonly Mock<ISchedulingRepository> _schedulingRepoMock;
    private readonly Mock<ISchedulingSeriesRepository> _seriesRepoMock;
    private readonly Mock<IStudentRepository> _studentRepoMock;
    private readonly Mock<ITimeBlockRepository> _timeBlockRepoMock;
    private readonly Mock<IAvailableSlotRepository> _slotRepoMock;
    private readonly Mock<IActivityRepository> _activityRepoMock;
    private readonly Mock<IClientRepository> _clientRepoMock;
    private readonly Mock<IMonthlyPaymentRepository> _paymentRepoMock;
    private readonly Mock<IAuditLogRepository> _auditLogRepoMock;
    private readonly SchedulingService _service;

    private static readonly TimeSpan Ten = new(10, 0, 0);
    private static readonly TimeSpan Eleven = new(11, 0, 0);
    private static readonly Guid ClientId = Guid.NewGuid();

    /// <summary>Atividade do horário 10:00–11:00 montado por <see cref="ArrangeBookableStudent"/>.</summary>
    private Activity _activity = new() { Name = "Pilates" };

    public SchedulingServiceTests()
    {
        _schedulingRepoMock = new Mock<ISchedulingRepository>();
        _seriesRepoMock = new Mock<ISchedulingSeriesRepository>();
        _studentRepoMock = new Mock<IStudentRepository>();
        _timeBlockRepoMock = new Mock<ITimeBlockRepository>();
        _slotRepoMock = new Mock<IAvailableSlotRepository>();
        _activityRepoMock = new Mock<IActivityRepository>();
        _clientRepoMock = new Mock<IClientRepository>();
        _paymentRepoMock = new Mock<IMonthlyPaymentRepository>();
        _auditLogRepoMock = new Mock<IAuditLogRepository>();

        _service = CreateService("Client");
    }

    private SchedulingService CreateService(string role) => new(
        _schedulingRepoMock.Object,
        _seriesRepoMock.Object,
        _studentRepoMock.Object,
        _timeBlockRepoMock.Object,
        _slotRepoMock.Object,
        _activityRepoMock.Object,
        _clientRepoMock.Object,
        new FixedTenantContext(ClientId),
        _paymentRepoMock.Object,
        _auditLogRepoMock.Object,
        Guid.NewGuid(),
        role == "Client" ? "testclient" : "teststudent",
        role);

    /// <summary>
    /// Aluno ativo, sem pendência, matriculado no Pilates (<paramref name="weeklyFrequency"/> por
    /// semana), com horário 10:00–11:00 do Pilates liberado e nada ocupado.
    /// </summary>
    private Guid ArrangeBookableStudent(int? slotCapacity = null, int booked = 0, int defaultCapacity = 1, int weeklyFrequency = 2)
    {
        var studentId = Guid.NewGuid();
        _activity = new Activity { Id = Guid.NewGuid(), ClientId = ClientId, Name = "Pilates", DefaultCapacity = defaultCapacity };
        var student = new Student { Id = studentId, Name = "Test", IsActive = true };
        student.Enrollments.Add(new StudentActivity
        {
            StudentId = studentId, ActivityId = _activity.Id, Activity = _activity, WeeklyFrequency = weeklyFrequency
        });
        _studentRepoMock.Setup(r => r.GetByIdAsync(studentId)).ReturnsAsync(student);
        _activityRepoMock.Setup(r => r.GetByIdAsync(_activity.Id)).ReturnsAsync(_activity);
        _paymentRepoMock.Setup(r => r.HasOverduePaymentsAsync(studentId)).ReturnsAsync(false);
        _schedulingRepoMock.Setup(r => r.GetWeeklyActiveCountAsync(studentId, It.IsAny<Guid>(), It.IsAny<DateTime>())).ReturnsAsync(0);
        _slotRepoMock.Setup(r => r.FindAsync(_activity.Id, It.IsAny<DayOfWeek>(), Ten, Eleven))
            .ReturnsAsync(new AvailableSlot
            {
                ActivityId = _activity.Id, Activity = _activity, StartTime = Ten, EndTime = Eleven, Capacity = slotCapacity
            });
        _schedulingRepoMock.Setup(r => r.CountActiveInWindowAsync(It.IsAny<DateTime>(), Ten, Eleven, _activity.Id, null)).ReturnsAsync(booked);
        _schedulingRepoMock.Setup(r => r.StudentHasActiveInWindowAsync(studentId, It.IsAny<DateTime>(), Ten, Eleven, null)).ReturnsAsync(false);
        _timeBlockRepoMock.Setup(r => r.IsTimeBlockedAsync(It.IsAny<DayOfWeek>(), It.IsAny<TimeSpan>(), It.IsAny<TimeSpan>(), It.IsAny<Guid>())).ReturnsAsync(false);
        _schedulingRepoMock.Setup(r => r.CreateAsync(It.IsAny<Scheduling>())).ReturnsAsync((Scheduling s) => s);
        _auditLogRepoMock.Setup(r => r.CreateAsync(It.IsAny<AuditLog>())).ReturnsAsync(new AuditLog());
        return studentId;
    }

    private CreateSchedulingRequest Request(Guid studentId, Guid? activityId = null) => new()
    {
        StudentId = studentId,
        ActivityId = activityId ?? _activity.Id,
        ScheduledDate = DateTime.Today.AddDays(1),
        StartTime = Ten,
        DurationInMinutes = 60
    };

    private async Task<string> RejectionAsync(string role, CreateSchedulingRequest request)
    {
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => CreateService(role).CreateAsync(request));
        _schedulingRepoMock.Verify(r => r.CreateAsync(It.IsAny<Scheduling>()), Times.Never);
        return ex.Message;
    }

    [Fact]
    public async Task CreateAsync_ThrowsException_WhenStudentNotFound()
    {
        _studentRepoMock.Setup(r => r.GetByIdAsync(It.IsAny<Guid>())).ReturnsAsync((Student?)null);

        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.CreateAsync(Request(Guid.NewGuid())));
    }

    [Fact]
    public async Task CreateAsync_Rejects_WhenActivityIsUnknown()
    {
        var studentId = ArrangeBookableStudent();

        Assert.Equal("Atividade não encontrada", await RejectionAsync("Student", Request(studentId, Guid.NewGuid())));
    }

    [Theory]
    [InlineData("Student")]
    [InlineData("Client")]
    public async Task CreateAsync_Rejects_WhenActivityIsInactive(string role)
    {
        // A Atividade inativa vem antes de qualquer outra regra, também para o estúdio (1.9)
        var studentId = ArrangeBookableStudent();
        _activity.IsActive = false;

        Assert.Equal("Esta atividade está inativa", await RejectionAsync(role, Request(studentId)));
        _slotRepoMock.Verify(r => r.FindAsync(It.IsAny<Guid>(), It.IsAny<DayOfWeek>(), It.IsAny<TimeSpan>(), It.IsAny<TimeSpan>()), Times.Never);
    }

    [Fact]
    public async Task CreateAsync_ThrowsException_WhenTimeBlocked()
    {
        var studentId = ArrangeBookableStudent();
        _timeBlockRepoMock.Setup(r => r.IsTimeBlockedAsync(It.IsAny<DayOfWeek>(), Ten, Eleven, _activity.Id)).ReturnsAsync(true);

        Assert.Equal("Horário está bloqueado", await RejectionAsync("Client", Request(studentId)));
    }

    [Fact]
    public async Task CreateAsync_Rejects_WhenTimeIsNotReleasedInWeeklyGrid()
    {
        var studentId = ArrangeBookableStudent();
        _slotRepoMock.Setup(r => r.FindAsync(_activity.Id, It.IsAny<DayOfWeek>(), Ten, Eleven)).ReturnsAsync((AvailableSlot?)null);

        Assert.Equal("Este horário não está liberado na agenda", await RejectionAsync("Student", Request(studentId)));
    }

    [Fact]
    public async Task CreateAsync_Rejects_SlotOfAnotherActivity()
    {
        // O horário 10:00–11:00 existe só no Pilates: pedido na Massagem não encontra Horário (7.6)
        var studentId = ArrangeBookableStudent();
        var massagem = new Activity { Id = Guid.NewGuid(), ClientId = ClientId, Name = "Massagem", DefaultCapacity = 5 };
        _activityRepoMock.Setup(r => r.GetByIdAsync(massagem.Id)).ReturnsAsync(massagem);

        Assert.Equal("Este horário não está liberado na agenda", await RejectionAsync("Client", Request(studentId, massagem.Id)));
    }

    [Fact]
    public async Task CreateAsync_ForStudent_Rejects_WhenPaymentIsPending_AfterSlotChecks()
    {
        var studentId = ArrangeBookableStudent();
        _paymentRepoMock.Setup(r => r.HasOverduePaymentsAsync(studentId)).ReturnsAsync(true);

        Assert.Equal("Aluno está com acesso bloqueado devido a pendências", await RejectionAsync("Student", Request(studentId)));
    }

    [Fact]
    public async Task CreateAsync_ForStudent_Rejects_WhenNotEnrolledInActivity()
    {
        var studentId = ArrangeBookableStudent();
        var massagem = new Activity { Id = Guid.NewGuid(), ClientId = ClientId, Name = "Massagem", DefaultCapacity = 5 };
        _activityRepoMock.Setup(r => r.GetByIdAsync(massagem.Id)).ReturnsAsync(massagem);
        _slotRepoMock.Setup(r => r.FindAsync(massagem.Id, It.IsAny<DayOfWeek>(), Ten, Eleven))
            .ReturnsAsync(new AvailableSlot { ActivityId = massagem.Id, Activity = massagem, StartTime = Ten, EndTime = Eleven });

        Assert.Equal("Você não está matriculado nesta atividade", await RejectionAsync("Student", Request(studentId, massagem.Id)));
    }

    [Theory]
    [InlineData(1, "Limite semanal de Pilates (1 aula) atingido")]
    [InlineData(2, "Limite semanal de Pilates (2 aulas) atingido")]
    public async Task CreateAsync_ForStudent_Rejects_WhenWeeklyLimitOfActivityIsReached(int frequency, string message)
    {
        var studentId = ArrangeBookableStudent(slotCapacity: 5, weeklyFrequency: frequency);
        _schedulingRepoMock.Setup(r => r.GetWeeklyActiveCountAsync(studentId, _activity.Id, It.IsAny<DateTime>())).ReturnsAsync(frequency);

        Assert.Equal(message, await RejectionAsync("Student", Request(studentId)));
    }

    [Fact]
    public async Task CreateAsync_ForStudent_Accepts_WhenBelowWeeklyLimit()
    {
        var studentId = ArrangeBookableStudent(slotCapacity: 5, weeklyFrequency: 3);
        _schedulingRepoMock.Setup(r => r.GetWeeklyActiveCountAsync(studentId, _activity.Id, It.IsAny<DateTime>())).ReturnsAsync(2);

        await CreateService("Student").CreateAsync(Request(studentId));

        _schedulingRepoMock.Verify(r => r.CreateAsync(It.IsAny<Scheduling>()), Times.Once);
    }

    [Fact]
    public async Task CreateAsync_ForStudent_LimitIsCheckedBeforeOverlapAndCapacity()
    {
        var studentId = ArrangeBookableStudent(slotCapacity: 1, booked: 1, weeklyFrequency: 1);
        _schedulingRepoMock.Setup(r => r.GetWeeklyActiveCountAsync(studentId, _activity.Id, It.IsAny<DateTime>())).ReturnsAsync(1);
        _schedulingRepoMock.Setup(r => r.StudentHasActiveInWindowAsync(studentId, It.IsAny<DateTime>(), Ten, Eleven, null)).ReturnsAsync(true);

        Assert.Equal("Limite semanal de Pilates (1 aula) atingido", await RejectionAsync("Student", Request(studentId)));
    }

    [Fact]
    public async Task CreateAsync_ForStudent_Rejects_WhenSlotCapacityIsReached()
    {
        var studentId = ArrangeBookableStudent(slotCapacity: 3, booked: 3, defaultCapacity: 10);

        Assert.Equal("Horário lotado", await RejectionAsync("Student", Request(studentId)));
    }

    [Fact]
    public async Task CreateAsync_ForStudent_SlotCapacityHasPriorityOverDefault()
    {
        // Padrão 2 já estaria lotado com 2 alunos; o horário tem lotação própria 3 e ainda tem vaga.
        var studentId = ArrangeBookableStudent(slotCapacity: 3, booked: 2, defaultCapacity: 2);

        var result = await CreateService("Student").CreateAsync(Request(studentId));
        Assert.Equal(Ten, result.StartTime);
    }

    [Fact]
    public async Task CreateAsync_ForStudent_UsesDefaultCapacity_WhenSlotHasNone()
    {
        var studentId = ArrangeBookableStudent(slotCapacity: null, booked: 2, defaultCapacity: 2);

        Assert.Equal("Horário lotado", await RejectionAsync("Student", Request(studentId)));
    }

    [Fact]
    public async Task CreateAsync_ForClient_CanExceedCapacity()
    {
        var studentId = ArrangeBookableStudent(slotCapacity: 1, booked: 1);

        var result = await _service.CreateAsync(Request(studentId));
        Assert.Equal(Eleven, result.EndTime);
        _schedulingRepoMock.Verify(r => r.CreateAsync(It.IsAny<Scheduling>()), Times.Once);
    }

    [Fact]
    public async Task CreateAsync_ForClient_DispensesEnrollmentLimitAndCapacity()
    {
        // Aluno sem Matrícula na Massagem, limite estourado e horário lotado: o estúdio agenda (7.9)
        var studentId = ArrangeBookableStudent();
        var massagem = new Activity { Id = Guid.NewGuid(), ClientId = ClientId, Name = "Massagem", DefaultCapacity = 1 };
        _activityRepoMock.Setup(r => r.GetByIdAsync(massagem.Id)).ReturnsAsync(massagem);
        _slotRepoMock.Setup(r => r.FindAsync(massagem.Id, It.IsAny<DayOfWeek>(), Ten, Eleven))
            .ReturnsAsync(new AvailableSlot { ActivityId = massagem.Id, Activity = massagem, StartTime = Ten, EndTime = Eleven });
        _schedulingRepoMock.Setup(r => r.GetWeeklyActiveCountAsync(studentId, massagem.Id, It.IsAny<DateTime>())).ReturnsAsync(14);
        _schedulingRepoMock.Setup(r => r.CountActiveInWindowAsync(It.IsAny<DateTime>(), Ten, Eleven, massagem.Id, null)).ReturnsAsync(1);

        var result = await _service.CreateAsync(Request(studentId, massagem.Id));

        Assert.Equal(massagem.Id, result.ActivityId);
        Assert.Equal("Massagem", result.ActivityName);
    }

    [Fact]
    public async Task CreateAsync_ForClient_StillRejectsStudentOverlap()
    {
        var studentId = ArrangeBookableStudent(slotCapacity: 5, booked: 1);
        _schedulingRepoMock.Setup(r => r.StudentHasActiveInWindowAsync(studentId, It.IsAny<DateTime>(), Ten, Eleven, null)).ReturnsAsync(true);

        Assert.Equal("O aluno já tem aula neste horário", await RejectionAsync("Client", Request(studentId)));
    }

    [Fact]
    public async Task CreateAsync_SavesActivityAndEffectiveProfessional()
    {
        var studentId = ArrangeBookableStudent();
        var ana = new Professional { Id = Guid.NewGuid(), Name = "Ana" };
        _activity.DefaultProfessionalId = ana.Id;
        _activity.DefaultProfessional = ana;
        Scheduling? created = null;
        _schedulingRepoMock.Setup(r => r.CreateAsync(It.IsAny<Scheduling>()))
            .Callback((Scheduling s) => created = s)
            .ReturnsAsync((Scheduling s) => s);

        var dto = await _service.CreateAsync(Request(studentId));

        Assert.Equal(_activity.Id, created!.ActivityId);
        Assert.Equal(ana.Id, created.ProfessionalId);
        Assert.Equal(ana.Id, dto.ProfessionalId);
        Assert.Equal("Ana", dto.ProfessionalName);
        Assert.Equal("Pilates", dto.ActivityName);
    }

    [Fact]
    public async Task CreateAsync_ForAdmin_NoLongerExceedsCapacity()
    {
        // O ADM não opera a agenda do estúdio: a exceção de lotação passou para o perfil Client.
        var studentId = ArrangeBookableStudent(slotCapacity: 1, booked: 1);

        Assert.Equal("Horário lotado", await RejectionAsync("Admin", Request(studentId)));
    }

    [Fact]
    public async Task CreateAsync_Rejects_WhenStudentAlreadyHasClassInSlot()
    {
        var studentId = ArrangeBookableStudent(slotCapacity: 5, booked: 1);
        _schedulingRepoMock.Setup(r => r.StudentHasActiveInWindowAsync(studentId, It.IsAny<DateTime>(), Ten, Eleven, null)).ReturnsAsync(true);

        Assert.Equal("O aluno já tem aula neste horário", await RejectionAsync("Student", Request(studentId)));
    }

    [Fact]
    public async Task CreateAsync_ForStudent_RejectsThirdClass_WhenLimitIsTwo_EvenWithCancelledClassInWeek()
    {
        // Regressão: canceladas eram descontadas duas vezes e liberavam aulas além do limite.
        var studentId = ArrangeBookableStudent(slotCapacity: 5);
        _schedulingRepoMock.Setup(r => r.GetWeeklyActiveCountAsync(studentId, _activity.Id, It.IsAny<DateTime>())).ReturnsAsync(2);
        _schedulingRepoMock.Setup(r => r.GetWeeklyCancelledCountAsync(studentId, It.IsAny<DateTime>())).ReturnsAsync(1);

        Assert.Equal("Limite semanal de Pilates (2 aulas) atingido", await RejectionAsync("Student", Request(studentId)));
    }

    [Fact]
    public void WeekCalendar_StartsOnMonday()
    {
        Assert.Equal(new DateTime(2026, 12, 7), WeekCalendar.StartOfWeek(new DateTime(2026, 12, 7)));  // segunda
        Assert.Equal(new DateTime(2026, 12, 7), WeekCalendar.StartOfWeek(new DateTime(2026, 12, 11))); // sexta
        Assert.Equal(new DateTime(2026, 12, 7), WeekCalendar.StartOfWeek(new DateTime(2026, 12, 13))); // domingo
    }

    [Fact]
    public async Task CancelAsync_ReturnsTrue_WhenSchedulingExists()
    {
        var schedulingId = Guid.NewGuid();
        var scheduling = new Scheduling
        {
            Id = schedulingId,
            StudentId = Guid.NewGuid(),
            ScheduledDate = DateTime.Today.AddDays(1),
            StartTime = Ten,
            EndTime = Eleven,
            Status = SchedulingStatus.Scheduled
        };
        _schedulingRepoMock.Setup(r => r.GetByIdAsync(schedulingId)).ReturnsAsync(scheduling);
        _schedulingRepoMock.Setup(r => r.UpdateAsync(It.IsAny<Scheduling>())).ReturnsAsync((Scheduling s) => s);
        _auditLogRepoMock.Setup(r => r.CreateAsync(It.IsAny<AuditLog>())).ReturnsAsync(new AuditLog());

        var result = await _service.CancelAsync(schedulingId, "Test cancellation");

        Assert.True(result);
        Assert.Equal(SchedulingStatus.Cancelled, scheduling.Status);
    }

    [Fact]
    public async Task CancelAsync_ReturnsFalse_WhenSchedulingNotFound()
    {
        _schedulingRepoMock.Setup(r => r.GetByIdAsync(It.IsAny<Guid>())).ReturnsAsync((Scheduling?)null);

        var result = await _service.CancelAsync(Guid.NewGuid());

        Assert.False(result);
    }

    [Fact]
    public async Task CanStudentScheduleAsync_ReturnsTrue_ForClient()
    {
        var result = await _service.CanStudentScheduleAsync(Guid.NewGuid());

        Assert.True(result);
    }

    [Fact]
    public async Task CanStudentScheduleAsync_ReturnsFalse_WhenOverdue()
    {
        var studentId = Guid.NewGuid();
        _paymentRepoMock.Setup(r => r.HasOverduePaymentsAsync(studentId)).ReturnsAsync(true);

        // O estúdio (Cliente) nunca é bloqueado, então a regra precisa ser testada com o perfil Student.
        var result = await CreateService("Student").CanStudentScheduleAsync(studentId);

        Assert.False(result);
    }
}
