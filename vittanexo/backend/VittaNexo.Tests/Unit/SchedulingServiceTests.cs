using Moq;
using VittaNexo.Application.DTOs;
using VittaNexo.Application.Interfaces;
using VittaNexo.Application.Services;
using VittaNexo.Domain.Entities;

namespace VittaNexo.Tests.Unit;

public class SchedulingServiceTests
{
    private readonly Mock<ISchedulingRepository> _schedulingRepoMock;
    private readonly Mock<ISchedulingSeriesRepository> _seriesRepoMock;
    private readonly Mock<IStudentRepository> _studentRepoMock;
    private readonly Mock<ITimeBlockRepository> _timeBlockRepoMock;
    private readonly Mock<IAvailableSlotRepository> _slotRepoMock;
    private readonly Mock<IClientRepository> _clientRepoMock;
    private readonly Mock<IMonthlyPaymentRepository> _paymentRepoMock;
    private readonly Mock<IAuditLogRepository> _auditLogRepoMock;
    private readonly SchedulingService _service;

    private static readonly TimeSpan Ten = new(10, 0, 0);
    private static readonly TimeSpan Eleven = new(11, 0, 0);
    private static readonly Guid ClientId = Guid.NewGuid();

    public SchedulingServiceTests()
    {
        _schedulingRepoMock = new Mock<ISchedulingRepository>();
        _seriesRepoMock = new Mock<ISchedulingSeriesRepository>();
        _studentRepoMock = new Mock<IStudentRepository>();
        _timeBlockRepoMock = new Mock<ITimeBlockRepository>();
        _slotRepoMock = new Mock<IAvailableSlotRepository>();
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
        _clientRepoMock.Object,
        new FixedTenantContext(ClientId),
        _paymentRepoMock.Object,
        _auditLogRepoMock.Object,
        Guid.NewGuid(),
        role == "Client" ? "testclient" : "teststudent",
        role);

    /// <summary>Aluno ativo, sem pendência, com horário 10:00–11:00 liberado e nada ocupado.</summary>
    private Guid ArrangeBookableStudent(int? slotCapacity = null, int booked = 0, int defaultCapacity = SlotCapacity.InitialDefault)
    {
        var studentId = Guid.NewGuid();
        var student = new Student { Id = studentId, Name = "Test", WeeklyFrequency = 2, IsActive = true };
        _studentRepoMock.Setup(r => r.GetByIdAsync(studentId)).ReturnsAsync(student);
        _paymentRepoMock.Setup(r => r.HasOverduePaymentsAsync(studentId)).ReturnsAsync(false);
        _schedulingRepoMock.Setup(r => r.GetWeeklyScheduledCountAsync(studentId, It.IsAny<DateTime>())).ReturnsAsync(0);
        _slotRepoMock.Setup(r => r.FindAsync(It.IsAny<DayOfWeek>(), Ten, Eleven))
            .ReturnsAsync(new AvailableSlot { StartTime = Ten, EndTime = Eleven, Capacity = slotCapacity });
        _clientRepoMock.Setup(r => r.GetByIdAsync(ClientId))
            .ReturnsAsync(new Client { Id = ClientId, DefaultSlotCapacity = defaultCapacity });
        _schedulingRepoMock.Setup(r => r.CountActiveInWindowAsync(It.IsAny<DateTime>(), Ten, Eleven, null)).ReturnsAsync(booked);
        _schedulingRepoMock.Setup(r => r.StudentHasActiveInWindowAsync(studentId, It.IsAny<DateTime>(), Ten, Eleven, null)).ReturnsAsync(false);
        _timeBlockRepoMock.Setup(r => r.IsTimeBlockedAsync(It.IsAny<DayOfWeek>(), It.IsAny<TimeSpan>(), It.IsAny<TimeSpan>())).ReturnsAsync(false);
        _schedulingRepoMock.Setup(r => r.CreateAsync(It.IsAny<Scheduling>())).ReturnsAsync((Scheduling s) => s);
        _auditLogRepoMock.Setup(r => r.CreateAsync(It.IsAny<AuditLog>())).ReturnsAsync(new AuditLog());
        return studentId;
    }

    private static CreateSchedulingRequest Request(Guid studentId) => new()
    {
        StudentId = studentId,
        ScheduledDate = DateTime.Today.AddDays(1),
        StartTime = Ten,
        DurationInMinutes = 60
    };

    [Fact]
    public async Task CreateAsync_ThrowsException_WhenStudentNotFound()
    {
        _studentRepoMock.Setup(r => r.GetByIdAsync(It.IsAny<Guid>())).ReturnsAsync((Student?)null);

        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.CreateAsync(Request(Guid.NewGuid())));
    }

    [Fact]
    public async Task CreateAsync_ThrowsException_WhenTimeBlocked()
    {
        var studentId = ArrangeBookableStudent();
        _timeBlockRepoMock.Setup(r => r.IsTimeBlockedAsync(It.IsAny<DayOfWeek>(), It.IsAny<TimeSpan>(), It.IsAny<TimeSpan>())).ReturnsAsync(true);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => _service.CreateAsync(Request(studentId)));
        Assert.Contains("bloqueado", ex.Message);
    }

    [Fact]
    public async Task CreateAsync_Rejects_WhenTimeIsNotReleasedInWeeklyGrid()
    {
        var studentId = ArrangeBookableStudent();
        _slotRepoMock.Setup(r => r.FindAsync(It.IsAny<DayOfWeek>(), Ten, Eleven)).ReturnsAsync((AvailableSlot?)null);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => CreateService("Student").CreateAsync(Request(studentId)));
        Assert.Equal("Este horário não está liberado na agenda", ex.Message);
        _schedulingRepoMock.Verify(r => r.CreateAsync(It.IsAny<Scheduling>()), Times.Never);
    }

    [Fact]
    public async Task CreateAsync_ForStudent_Rejects_WhenSlotCapacityIsReached()
    {
        var studentId = ArrangeBookableStudent(slotCapacity: 3, booked: 3, defaultCapacity: 10);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => CreateService("Student").CreateAsync(Request(studentId)));
        Assert.Equal("Horário lotado", ex.Message);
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

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => CreateService("Student").CreateAsync(Request(studentId)));
        Assert.Equal("Horário lotado", ex.Message);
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
    public async Task CreateAsync_ForAdmin_NoLongerExceedsCapacity()
    {
        // O ADM não opera a agenda do estúdio: a exceção de lotação passou para o perfil Client.
        var studentId = ArrangeBookableStudent(slotCapacity: 1, booked: 1);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => CreateService("Admin").CreateAsync(Request(studentId)));
        Assert.Equal("Horário lotado", ex.Message);
    }

    [Fact]
    public async Task CreateAsync_Rejects_WhenStudentAlreadyHasClassInSlot()
    {
        var studentId = ArrangeBookableStudent(slotCapacity: 5, booked: 1);
        _schedulingRepoMock.Setup(r => r.StudentHasActiveInWindowAsync(studentId, It.IsAny<DateTime>(), Ten, Eleven, null)).ReturnsAsync(true);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => _service.CreateAsync(Request(studentId)));
        Assert.Equal("O aluno já tem aula neste horário", ex.Message);
    }

    [Fact]
    public async Task CreateAsync_ForStudent_RejectsThirdClass_WhenLimitIsTwo_EvenWithCancelledClassInWeek()
    {
        // Regressão: canceladas eram descontadas duas vezes e liberavam aulas além do limite.
        var studentId = ArrangeBookableStudent(slotCapacity: 5);
        _schedulingRepoMock.Setup(r => r.GetWeeklyScheduledCountAsync(studentId, It.IsAny<DateTime>())).ReturnsAsync(2);
        _schedulingRepoMock.Setup(r => r.GetWeeklyCancelledCountAsync(studentId, It.IsAny<DateTime>())).ReturnsAsync(1);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => CreateService("Student").CreateAsync(Request(studentId)));
        Assert.Contains("Limite de aulas semanais", ex.Message);
        _schedulingRepoMock.Verify(r => r.CreateAsync(It.IsAny<Scheduling>()), Times.Never);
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
