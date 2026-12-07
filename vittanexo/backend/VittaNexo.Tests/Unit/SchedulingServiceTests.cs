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
    private readonly Mock<IMonthlyPaymentRepository> _paymentRepoMock;
    private readonly Mock<IAuditLogRepository> _auditLogRepoMock;
    private readonly SchedulingService _service;

    public SchedulingServiceTests()
    {
        _schedulingRepoMock = new Mock<ISchedulingRepository>();
        _seriesRepoMock = new Mock<ISchedulingSeriesRepository>();
        _studentRepoMock = new Mock<IStudentRepository>();
        _timeBlockRepoMock = new Mock<ITimeBlockRepository>();
        _paymentRepoMock = new Mock<IMonthlyPaymentRepository>();
        _auditLogRepoMock = new Mock<IAuditLogRepository>();

        _service = new SchedulingService(
            _schedulingRepoMock.Object,
            _seriesRepoMock.Object,
            _studentRepoMock.Object,
            _timeBlockRepoMock.Object,
            _paymentRepoMock.Object,
            _auditLogRepoMock.Object,
            Guid.NewGuid(),
            "testadmin",
            "Admin");
    }

    [Fact]
    public async Task CreateAsync_ThrowsException_WhenStudentNotFound()
    {
        // Arrange
        _studentRepoMock.Setup(r => r.GetByIdAsync(It.IsAny<Guid>())).ReturnsAsync((Student?)null);

        var request = new CreateSchedulingRequest
        {
            StudentId = Guid.NewGuid(),
            ScheduledDate = DateTime.Today.AddDays(1),
            StartTime = new TimeSpan(10, 0, 0)
        };

        // Act & Assert
        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.CreateAsync(request));
    }

    [Fact]
    public async Task CreateAsync_ThrowsException_WhenTimeBlocked()
    {
        // Arrange
        var studentId = Guid.NewGuid();
        var student = new Student { Id = studentId, Name = "Test", WeeklyFrequency = 2, IsActive = true };
        _studentRepoMock.Setup(r => r.GetByIdAsync(studentId)).ReturnsAsync(student);
        _paymentRepoMock.Setup(r => r.HasOverduePaymentsAsync(studentId)).ReturnsAsync(false);
        _schedulingRepoMock.Setup(r => r.GetWeeklyScheduledCountAsync(studentId, It.IsAny<DateTime>())).ReturnsAsync(0);
        _schedulingRepoMock.Setup(r => r.GetWeeklyCancelledCountAsync(studentId, It.IsAny<DateTime>())).ReturnsAsync(0);
        _schedulingRepoMock.Setup(r => r.HasConflictAsync(It.IsAny<DateTime>(), It.IsAny<TimeSpan>(), It.IsAny<TimeSpan>(), null)).ReturnsAsync(false);
        _timeBlockRepoMock.Setup(r => r.IsTimeBlockedAsync(It.IsAny<DayOfWeek>(), It.IsAny<TimeSpan>(), It.IsAny<TimeSpan>())).ReturnsAsync(true);

        var request = new CreateSchedulingRequest
        {
            StudentId = studentId,
            ScheduledDate = DateTime.Today.AddDays(1),
            StartTime = new TimeSpan(10, 0, 0),
            DurationInMinutes = 60
        };

        // Act & Assert
        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.CreateAsync(request));
    }

    [Fact]
    public async Task CreateAsync_ThrowsException_WhenConflictExists()
    {
        // Arrange
        var studentId = Guid.NewGuid();
        var student = new Student { Id = studentId, Name = "Test", WeeklyFrequency = 2, IsActive = true };
        _studentRepoMock.Setup(r => r.GetByIdAsync(studentId)).ReturnsAsync(student);
        _paymentRepoMock.Setup(r => r.HasOverduePaymentsAsync(studentId)).ReturnsAsync(false);
        _schedulingRepoMock.Setup(r => r.GetWeeklyScheduledCountAsync(studentId, It.IsAny<DateTime>())).ReturnsAsync(0);
        _schedulingRepoMock.Setup(r => r.GetWeeklyCancelledCountAsync(studentId, It.IsAny<DateTime>())).ReturnsAsync(0);
        _schedulingRepoMock.Setup(r => r.HasConflictAsync(It.IsAny<DateTime>(), It.IsAny<TimeSpan>(), It.IsAny<TimeSpan>(), null)).ReturnsAsync(true);

        var request = new CreateSchedulingRequest
        {
            StudentId = studentId,
            ScheduledDate = DateTime.Today.AddDays(1),
            StartTime = new TimeSpan(10, 0, 0),
            DurationInMinutes = 60
        };

        // Act & Assert
        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.CreateAsync(request));
    }

    [Fact]
    public async Task CreateAsync_ForStudent_RejectsThirdClass_WhenLimitIsTwo_EvenWithCancelledClassInWeek()
    {
        // Regressão: canceladas eram descontadas duas vezes e liberavam aulas além do limite.
        var studentId = Guid.NewGuid();
        var student = new Student { Id = studentId, Name = "Test", WeeklyFrequency = 2, IsActive = true };
        _studentRepoMock.Setup(r => r.GetByIdAsync(studentId)).ReturnsAsync(student);
        _paymentRepoMock.Setup(r => r.HasOverduePaymentsAsync(studentId)).ReturnsAsync(false);
        _schedulingRepoMock.Setup(r => r.GetWeeklyScheduledCountAsync(studentId, It.IsAny<DateTime>())).ReturnsAsync(2);
        _schedulingRepoMock.Setup(r => r.GetWeeklyCancelledCountAsync(studentId, It.IsAny<DateTime>())).ReturnsAsync(1);
        _schedulingRepoMock.Setup(r => r.HasConflictAsync(It.IsAny<DateTime>(), It.IsAny<TimeSpan>(), It.IsAny<TimeSpan>(), null)).ReturnsAsync(false);
        _timeBlockRepoMock.Setup(r => r.IsTimeBlockedAsync(It.IsAny<DayOfWeek>(), It.IsAny<TimeSpan>(), It.IsAny<TimeSpan>())).ReturnsAsync(false);

        var studentService = new SchedulingService(
            _schedulingRepoMock.Object, _seriesRepoMock.Object, _studentRepoMock.Object, _timeBlockRepoMock.Object,
            _paymentRepoMock.Object, _auditLogRepoMock.Object, Guid.NewGuid(), "teststudent", "Student");

        var request = new CreateSchedulingRequest
        {
            StudentId = studentId,
            ScheduledDate = DateTime.Today.AddDays(1),
            StartTime = new TimeSpan(10, 0, 0),
            DurationInMinutes = 60
        };

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => studentService.CreateAsync(request));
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
        // Arrange
        var schedulingId = Guid.NewGuid();
        var scheduling = new Scheduling
        {
            Id = schedulingId,
            StudentId = Guid.NewGuid(),
            ScheduledDate = DateTime.Today.AddDays(1),
            StartTime = new TimeSpan(10, 0, 0),
            EndTime = new TimeSpan(11, 0, 0),
            Status = SchedulingStatus.Scheduled
        };
        _schedulingRepoMock.Setup(r => r.GetByIdAsync(schedulingId)).ReturnsAsync(scheduling);
        _schedulingRepoMock.Setup(r => r.UpdateAsync(It.IsAny<Scheduling>())).ReturnsAsync((Scheduling s) => s);
        _auditLogRepoMock.Setup(r => r.CreateAsync(It.IsAny<AuditLog>())).ReturnsAsync(new AuditLog());

        // Act
        var result = await _service.CancelAsync(schedulingId, "Test cancellation");

        // Assert
        Assert.True(result);
        Assert.Equal(SchedulingStatus.Cancelled, scheduling.Status);
    }

    [Fact]
    public async Task CancelAsync_ReturnsFalse_WhenSchedulingNotFound()
    {
        // Arrange
        _schedulingRepoMock.Setup(r => r.GetByIdAsync(It.IsAny<Guid>())).ReturnsAsync((Scheduling?)null);

        // Act
        var result = await _service.CancelAsync(Guid.NewGuid());

        // Assert
        Assert.False(result);
    }

    [Fact]
    public async Task CanStudentScheduleAsync_ReturnsTrue_ForAdmin()
    {
        // Arrange
        var service = new SchedulingService(
            _schedulingRepoMock.Object,
            _seriesRepoMock.Object,
            _studentRepoMock.Object,
            _timeBlockRepoMock.Object,
            _paymentRepoMock.Object,
            _auditLogRepoMock.Object,
            Guid.NewGuid(),
            "testadmin",
            "Admin");

        // Act
        var result = await service.CanStudentScheduleAsync(Guid.NewGuid());

        // Assert
        Assert.True(result);
    }

    [Fact]
    public async Task CanStudentScheduleAsync_ReturnsFalse_WhenOverdue()
    {
        // Arrange
        var studentId = Guid.NewGuid();
        _paymentRepoMock.Setup(r => r.HasOverduePaymentsAsync(studentId)).ReturnsAsync(true);

        // O administrador nunca é bloqueado, então a regra precisa ser testada com o perfil Student.
        var studentService = new SchedulingService(
            _schedulingRepoMock.Object,
            _seriesRepoMock.Object,
            _studentRepoMock.Object,
            _timeBlockRepoMock.Object,
            _paymentRepoMock.Object,
            _auditLogRepoMock.Object,
            Guid.NewGuid(),
            "teststudent",
            "Student");

        // Act
        var result = await studentService.CanStudentScheduleAsync(studentId);

        // Assert
        Assert.False(result);
    }
}