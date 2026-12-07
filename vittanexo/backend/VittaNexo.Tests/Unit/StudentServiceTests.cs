using Moq;
using VittaNexo.Application.DTOs;
using VittaNexo.Application.Interfaces;
using VittaNexo.Application.Services;
using VittaNexo.Domain.Entities;

namespace VittaNexo.Tests.Unit;

public class StudentServiceTests
{
    private static readonly Guid ClientId = Guid.NewGuid();

    private readonly Mock<IStudentRepository> _studentRepoMock;
    private readonly Mock<IUserRepository> _userRepoMock;
    private readonly Mock<IMonthlyPaymentRepository> _paymentRepoMock;
    private readonly Mock<ISchedulingRepository> _schedulingRepoMock;
    private readonly Mock<IAuditLogRepository> _auditLogRepoMock;
    private readonly Mock<IClientRepository> _clientRepoMock;
    private readonly List<AuditLog> _auditLogs = new();
    private readonly StudentService _service;

    public StudentServiceTests()
    {
        _studentRepoMock = new Mock<IStudentRepository>();
        _userRepoMock = new Mock<IUserRepository>();
        _paymentRepoMock = new Mock<IMonthlyPaymentRepository>();
        _schedulingRepoMock = new Mock<ISchedulingRepository>();
        _auditLogRepoMock = new Mock<IAuditLogRepository>();
        _clientRepoMock = new Mock<IClientRepository>();

        _studentRepoMock.Setup(r => r.CreateAsync(It.IsAny<Student>())).ReturnsAsync((Student s) => s);
        _studentRepoMock.Setup(r => r.UpdateAsync(It.IsAny<Student>())).ReturnsAsync((Student s) => s);
        _userRepoMock.Setup(r => r.CreateAsync(It.IsAny<User>())).ReturnsAsync((User u) => u);
        _userRepoMock.Setup(r => r.UpdateAsync(It.IsAny<User>())).ReturnsAsync((User u) => u);
        _auditLogRepoMock.Setup(r => r.CreateAsync(It.IsAny<AuditLog>()))
            .Callback((AuditLog log) => _auditLogs.Add(log))
            .ReturnsAsync((AuditLog log) => log);

        _service = new StudentService(
            _studentRepoMock.Object,
            _userRepoMock.Object,
            _paymentRepoMock.Object,
            _schedulingRepoMock.Object,
            _auditLogRepoMock.Object,
            _clientRepoMock.Object,
            new FixedTenantContext(ClientId),
            Guid.NewGuid(),
            "clientedemo");
    }

    // Cliente com limite de alunos e quantidade atual de Alunos ativos
    private void SetupClient(int maxStudents, int activeStudents)
    {
        _clientRepoMock.Setup(r => r.GetByIdAsync(ClientId))
            .ReturnsAsync(new Client { Id = ClientId, TradeName = "Studio", MaxStudents = maxStudents });
        _studentRepoMock.Setup(r => r.CountActiveForClientAsync(ClientId)).ReturnsAsync(activeStudents);
    }

    private static CreateStudentRequest NewRequest(string password = "provisoria") => new()
    {
        Username = "novoaluno",
        Name = "Novo Aluno",
        Email = "novo@test.com",
        Password = password
    };

    private Student SetupStudent(bool isActive, User? user = null)
    {
        var student = new Student
        {
            Id = Guid.NewGuid(),
            ClientId = ClientId,
            Name = "Aluno",
            Email = "aluno@test.com",
            IsActive = isActive,
            UserId = user?.Id ?? Guid.NewGuid(),
            User = user
        };
        _studentRepoMock.Setup(r => r.GetByIdAsync(student.Id)).ReturnsAsync(student);
        if (user != null)
            _userRepoMock.Setup(r => r.GetByIdAsync(user.Id)).ReturnsAsync(user);
        return student;
    }

    [Fact]
    public async Task GetAllAsync_ReturnsActiveStudents()
    {
        var students = new List<Student>
        {
            new() { Id = Guid.NewGuid(), Name = "Student 1", Email = "student1@test.com", IsActive = true },
            new() { Id = Guid.NewGuid(), Name = "Student 2", Email = "student2@test.com", IsActive = true }
        };
        _studentRepoMock.Setup(r => r.GetAllAsync(true)).ReturnsAsync(students);
        _paymentRepoMock.Setup(r => r.HasOverduePaymentsAsync(It.IsAny<Guid>())).ReturnsAsync(false);
        _schedulingRepoMock.Setup(r => r.GetWeeklyScheduledCountAsync(It.IsAny<Guid>(), It.IsAny<DateTime>())).ReturnsAsync(0);

        var result = await _service.GetAllAsync(true);

        Assert.Equal(2, result.Count());
    }

    [Fact]
    public async Task CreateAsync_ThrowsException_WhenUsernameExists()
    {
        SetupClient(maxStudents: 10, activeStudents: 0);
        _userRepoMock.Setup(r => r.ExistsAsync("existinguser")).ReturnsAsync(true);

        var request = NewRequest();
        request.Username = "existinguser";

        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.CreateAsync(request));
    }

    [Fact]
    public async Task CreateAsync_CreatesStudentUserWithTemporaryPasswordAndMandatoryChange()
    {
        SetupClient(maxStudents: 10, activeStudents: 3);
        User? createdUser = null;
        _userRepoMock.Setup(r => r.CreateAsync(It.IsAny<User>()))
            .Callback((User u) => createdUser = u)
            .ReturnsAsync((User u) => u);

        var dto = await _service.CreateAsync(NewRequest("provisoria"));

        Assert.NotNull(createdUser);
        Assert.Equal(UserRole.Student, createdUser!.Role);
        Assert.Equal(ClientId, createdUser.ClientId);
        Assert.True(createdUser.MustChangePassword);
        Assert.NotEqual("provisoria", createdUser.PasswordHash);
        Assert.True(PasswordService.Verify("provisoria", createdUser.PasswordHash));
        Assert.Equal(dto.Id, createdUser.StudentId);
    }

    [Theory]
    [InlineData(3, 3)]
    [InlineData(3, 5)] // limite reduzido abaixo dos ativos
    public async Task CreateAsync_Throws_WhenStudentLimitReached(int maxStudents, int activeStudents)
    {
        SetupClient(maxStudents, activeStudents);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => _service.CreateAsync(NewRequest()));

        Assert.Equal("Limite de alunos do plano atingido", ex.Message);
        _userRepoMock.Verify(r => r.CreateAsync(It.IsAny<User>()), Times.Never);
        _studentRepoMock.Verify(r => r.CreateAsync(It.IsAny<Student>()), Times.Never);
    }

    [Theory]
    [InlineData("12345")]
    [InlineData("")]
    public async Task CreateAsync_Throws_WhenTemporaryPasswordInvalid(string password)
    {
        SetupClient(maxStudents: 10, activeStudents: 0);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => _service.CreateAsync(NewRequest(password)));

        Assert.Equal("A senha provisória deve ter de 6 a 100 caracteres", ex.Message);
        _userRepoMock.Verify(r => r.CreateAsync(It.IsAny<User>()), Times.Never);
    }

    [Fact]
    public async Task CreateAsync_Throws_WhenNoClientInToken()
    {
        var service = new StudentService(
            _studentRepoMock.Object, _userRepoMock.Object, _paymentRepoMock.Object,
            _schedulingRepoMock.Object, _auditLogRepoMock.Object, _clientRepoMock.Object,
            FixedTenantContext.None, Guid.NewGuid(), "usuarioadm");

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.CreateAsync(NewRequest()));
        _userRepoMock.Verify(r => r.CreateAsync(It.IsAny<User>()), Times.Never);
    }

    [Fact]
    public async Task ActivateAsync_Throws_WhenStudentLimitReached()
    {
        SetupClient(maxStudents: 2, activeStudents: 2);
        var student = SetupStudent(isActive: false);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => _service.ActivateAsync(student.Id));

        Assert.Equal("Limite de alunos do plano atingido", ex.Message);
        Assert.False(student.IsActive);
        _studentRepoMock.Verify(r => r.UpdateAsync(It.IsAny<Student>()), Times.Never);
    }

    [Fact]
    public async Task ActivateAsync_Activates_WhenBelowLimit()
    {
        SetupClient(maxStudents: 2, activeStudents: 1);
        var student = SetupStudent(isActive: false);

        var result = await _service.ActivateAsync(student.Id);

        Assert.True(result);
        Assert.True(student.IsActive);
    }

    [Fact]
    public async Task ActivateAsync_AlreadyActiveStudent_IgnoresLimit()
    {
        SetupClient(maxStudents: 1, activeStudents: 1);
        var student = SetupStudent(isActive: true);

        var result = await _service.ActivateAsync(student.Id);

        Assert.True(result);
        _studentRepoMock.Verify(r => r.CountActiveForClientAsync(It.IsAny<Guid>()), Times.Never);
    }

    [Fact]
    public async Task UpdateAsync_Throws_WhenReactivatingAtLimit()
    {
        SetupClient(maxStudents: 1, activeStudents: 1);
        var student = SetupStudent(isActive: false);

        var request = new UpdateStudentRequest
        {
            Name = student.Name,
            Email = student.Email,
            WeeklyFrequency = 2,
            DueDay = 10,
            IsActive = true
        };

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => _service.UpdateAsync(student.Id, request));

        Assert.Equal("Limite de alunos do plano atingido", ex.Message);
        Assert.False(student.IsActive);
    }

    [Fact]
    public async Task ResetPasswordAsync_SetsTemporaryPassword_IncrementsTokenVersion_AndAuditsWithoutSecrets()
    {
        var user = new User
        {
            Id = Guid.NewGuid(),
            Username = "usuarioteste",
            Role = UserRole.Student,
            PasswordHash = PasswordService.Hash("senhaantiga"),
            MustChangePassword = false,
            TokenVersion = 4
        };
        var student = SetupStudent(isActive: true, user);

        var result = await _service.ResetPasswordAsync(student.Id, "provisoria");

        Assert.True(result);
        Assert.True(user.MustChangePassword);
        Assert.Equal(5, user.TokenVersion);
        Assert.True(PasswordService.Verify("provisoria", user.PasswordHash));
        _userRepoMock.Verify(r => r.UpdateAsync(user), Times.Once);

        var log = Assert.Single(_auditLogs);
        Assert.Equal(AuditOperations.ResetPassword, log.Operation);
        Assert.Equal(user.Id, log.EntityId);
        var content = $"{log.PreviousValue}{log.NewValue}";
        Assert.DoesNotContain("provisoria", content);
        Assert.DoesNotContain(user.PasswordHash, content);
    }

    [Fact]
    public async Task ResetPasswordAsync_ReturnsFalse_WhenStudentNotFound()
    {
        // Aluno de outro Cliente: o filtro global faz a busca retornar null
        _studentRepoMock.Setup(r => r.GetByIdAsync(It.IsAny<Guid>())).ReturnsAsync((Student?)null);

        var result = await _service.ResetPasswordAsync(Guid.NewGuid(), "provisoria");

        Assert.False(result);
        _userRepoMock.Verify(r => r.UpdateAsync(It.IsAny<User>()), Times.Never);
        Assert.Empty(_auditLogs);
    }

    [Fact]
    public async Task ResetPasswordAsync_Throws_WhenTemporaryPasswordInvalid()
    {
        var user = new User { Id = Guid.NewGuid(), Username = "aluno", PasswordHash = "hash", TokenVersion = 1 };
        var student = SetupStudent(isActive: true, user);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => _service.ResetPasswordAsync(student.Id, "12345"));

        Assert.Equal("A senha provisória deve ter de 6 a 100 caracteres", ex.Message);
        Assert.Equal(1, user.TokenVersion);
        Assert.False(user.MustChangePassword);
        _userRepoMock.Verify(r => r.UpdateAsync(It.IsAny<User>()), Times.Never);
    }

    [Fact]
    public async Task HasPaymentPendingAsync_ReturnsTrue_WhenOverdue()
    {
        var studentId = Guid.NewGuid();
        _paymentRepoMock.Setup(r => r.HasOverduePaymentsAsync(studentId)).ReturnsAsync(true);

        var result = await _service.HasPaymentPendingAsync(studentId);

        Assert.True(result);
    }

    [Fact]
    public async Task HasPaymentPendingAsync_ReturnsFalse_WhenNoOverdue()
    {
        var studentId = Guid.NewGuid();
        _paymentRepoMock.Setup(r => r.HasOverduePaymentsAsync(studentId)).ReturnsAsync(false);

        var result = await _service.HasPaymentPendingAsync(studentId);

        Assert.False(result);
    }
}
