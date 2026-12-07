using Moq;
using VittaNexo.Application.DTOs;
using VittaNexo.Application.Interfaces;
using VittaNexo.Application.Services;
using VittaNexo.Domain.Entities;

namespace VittaNexo.Tests.Unit;

public class StudentServiceTests
{
    private readonly Mock<IStudentRepository> _studentRepoMock;
    private readonly Mock<IUserRepository> _userRepoMock;
    private readonly Mock<IMonthlyPaymentRepository> _paymentRepoMock;
    private readonly Mock<ISchedulingRepository> _schedulingRepoMock;
    private readonly Mock<IAuditLogRepository> _auditLogRepoMock;
    private readonly StudentService _service;

    public StudentServiceTests()
    {
        _studentRepoMock = new Mock<IStudentRepository>();
        _userRepoMock = new Mock<IUserRepository>();
        _paymentRepoMock = new Mock<IMonthlyPaymentRepository>();
        _schedulingRepoMock = new Mock<ISchedulingRepository>();
        _auditLogRepoMock = new Mock<IAuditLogRepository>();

        _service = new StudentService(
            _studentRepoMock.Object,
            _userRepoMock.Object,
            _paymentRepoMock.Object,
            _schedulingRepoMock.Object,
            _auditLogRepoMock.Object,
            Guid.NewGuid(),
            "testadmin");
    }

    [Fact]
    public async Task GetAllAsync_ReturnsActiveStudents()
    {
        // Arrange
        var students = new List<Student>
        {
            new() { Id = Guid.NewGuid(), Name = "Student 1", Email = "student1@test.com", IsActive = true },
            new() { Id = Guid.NewGuid(), Name = "Student 2", Email = "student2@test.com", IsActive = true }
        };
        _studentRepoMock.Setup(r => r.GetAllAsync(true)).ReturnsAsync(students);
        _paymentRepoMock.Setup(r => r.HasOverduePaymentsAsync(It.IsAny<Guid>())).ReturnsAsync(false);
        _schedulingRepoMock.Setup(r => r.GetWeeklyScheduledCountAsync(It.IsAny<Guid>(), It.IsAny<DateTime>())).ReturnsAsync(0);
        _schedulingRepoMock.Setup(r => r.GetWeeklyCancelledCountAsync(It.IsAny<Guid>(), It.IsAny<DateTime>())).ReturnsAsync(0);

        // Act
        var result = await _service.GetAllAsync(true);

        // Assert
        Assert.Equal(2, result.Count());
    }

    [Fact]
    public async Task CreateAsync_ThrowsException_WhenUsernameExists()
    {
        // Arrange
        _userRepoMock.Setup(r => r.ExistsAsync("existinguser")).ReturnsAsync(true);
        
        var request = new CreateStudentRequest
        {
            Username = "existinguser",
            Name = "New Student",
            Email = "new@test.com",
            Password = "password123"
        };

        // Act & Assert
        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.CreateAsync(request));
    }

    [Fact]
    public async Task HasPaymentPendingAsync_ReturnsTrue_WhenOverdue()
    {
        // Arrange
        var studentId = Guid.NewGuid();
        _paymentRepoMock.Setup(r => r.HasOverduePaymentsAsync(studentId)).ReturnsAsync(true);

        // Act
        var result = await _service.HasPaymentPendingAsync(studentId);

        // Assert
        Assert.True(result);
    }

    [Fact]
    public async Task HasPaymentPendingAsync_ReturnsFalse_WhenNoOverdue()
    {
        // Arrange
        var studentId = Guid.NewGuid();
        _paymentRepoMock.Setup(r => r.HasOverduePaymentsAsync(studentId)).ReturnsAsync(false);

        // Act
        var result = await _service.HasPaymentPendingAsync(studentId);

        // Assert
        Assert.False(result);
    }
}