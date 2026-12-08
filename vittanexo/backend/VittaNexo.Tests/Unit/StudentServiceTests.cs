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

    // ---------- Matrículas ----------

    private static Activity NewActivity(string name, bool isActive = true) => new()
    {
        Id = Guid.NewGuid(),
        ClientId = ClientId,
        Name = name,
        DefaultCapacity = 5,
        IsActive = isActive
    };

    /// <summary>A busca de Atividades devolve só as do Cliente (as informadas aqui).</summary>
    private void SetupActivities(params Activity[] activities)
    {
        _studentRepoMock.Setup(r => r.GetActivitiesByIdsAsync(It.IsAny<IReadOnlyCollection<Guid>>()))
            .ReturnsAsync((IReadOnlyCollection<Guid> ids) =>
                activities.Where(a => ids.Contains(a.Id)).ToList());
    }

    private static StudentActivity Enroll(Student student, Activity activity, int weeklyFrequency)
    {
        var enrollment = new StudentActivity
        {
            ClientId = ClientId,
            StudentId = student.Id,
            ActivityId = activity.Id,
            Activity = activity,
            WeeklyFrequency = weeklyFrequency
        };
        student.Enrollments.Add(enrollment);
        return enrollment;
    }

    private static UpdateStudentRequest UpdateRequestFor(Student student, List<EnrollmentRequest>? enrollments) => new()
    {
        Name = student.Name,
        Email = student.Email,
        DueDay = 10,
        IsActive = student.IsActive,
        Enrollments = enrollments
    };

    private static List<(Guid ActivityId, int WeeklyFrequency)> ReadAuditList(string? json)
    {
        using var doc = System.Text.Json.JsonDocument.Parse(json!);
        return doc.RootElement.EnumerateArray()
            .Select(e => (e.GetProperty("ActivityId").GetGuid(), e.GetProperty("WeeklyFrequency").GetInt32()))
            .ToList();
    }

    [Fact]
    public async Task CreateAsync_WithEnrollments_SavesThemWithTheStudentAndAudits()
    {
        SetupClient(maxStudents: 10, activeStudents: 0);
        var pilates = NewActivity("Pilates");
        var massagem = NewActivity("Massagem");
        SetupActivities(pilates, massagem);
        Student? saved = null;
        _studentRepoMock.Setup(r => r.CreateAsync(It.IsAny<Student>()))
            .Callback((Student s) => saved = new Student { Id = s.Id, Enrollments = s.Enrollments.ToList() })
            .ReturnsAsync((Student s) => s);

        var request = NewRequest();
        request.Enrollments = new()
        {
            new() { ActivityId = pilates.Id, WeeklyFrequency = 2 },
            new() { ActivityId = massagem.Id, WeeklyFrequency = 1 }
        };

        var dto = await _service.CreateAsync(request);

        // As Matrículas chegam ao repositório junto com o Aluno, numa única gravação
        Assert.NotNull(saved);
        Assert.Equal(2, saved!.Enrollments.Count);
        Assert.All(saved.Enrollments, e => Assert.Equal(dto.Id, e.StudentId));
        Assert.Equal(3, dto.WeeklyFrequency);
        Assert.Equal(new[] { "Massagem", "Pilates" }, dto.Enrollments.Select(e => e.ActivityName));

        var log = Assert.Single(_auditLogs, l => l.Operation == AuditOperations.UpdateEnrollments);
        Assert.Equal(nameof(Student), log.EntityName);
        Assert.Equal(dto.Id, log.EntityId);
        Assert.Empty(ReadAuditList(log.PreviousValue));
        Assert.Equal(
            new[] { (massagem.Id, 1), (pilates.Id, 2) },
            ReadAuditList(log.NewValue));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(15)]
    public async Task CreateAsync_RefusesFrequencyOutOfRange_BeforeSavingAnything(int frequency)
    {
        SetupClient(maxStudents: 10, activeStudents: 0);
        var pilates = NewActivity("Pilates");
        SetupActivities(pilates);
        var request = NewRequest();
        request.Enrollments = new() { new() { ActivityId = pilates.Id, WeeklyFrequency = frequency } };

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => _service.CreateAsync(request));

        Assert.Equal("A frequência semanal deve ficar entre 1 e 14 aulas", ex.Message);
        _userRepoMock.Verify(r => r.CreateAsync(It.IsAny<User>()), Times.Never);
        _studentRepoMock.Verify(r => r.CreateAsync(It.IsAny<Student>()), Times.Never);
    }

    [Fact]
    public async Task CreateAsync_RefusesDuplicateActivity()
    {
        SetupClient(maxStudents: 10, activeStudents: 0);
        var pilates = NewActivity("Pilates");
        SetupActivities(pilates);
        var request = NewRequest();
        request.Enrollments = new()
        {
            new() { ActivityId = pilates.Id, WeeklyFrequency = 1 },
            new() { ActivityId = pilates.Id, WeeklyFrequency = 2 }
        };

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => _service.CreateAsync(request));

        Assert.Equal("A mesma atividade aparece mais de uma vez", ex.Message);
        _userRepoMock.Verify(r => r.CreateAsync(It.IsAny<User>()), Times.Never);
    }

    [Theory]
    [InlineData(true)]  // Atividade inativa do Cliente
    [InlineData(false)] // Atividade de outro Cliente: o filtro não a encontra
    public async Task CreateAsync_RefusesInactiveOrForeignActivity(bool inactiveOfClient)
    {
        SetupClient(maxStudents: 10, activeStudents: 0);
        var inactive = NewActivity("Depilação", isActive: false);
        SetupActivities(inactive);
        var request = NewRequest();
        request.Enrollments = new()
        {
            new() { ActivityId = inactiveOfClient ? inactive.Id : Guid.NewGuid(), WeeklyFrequency = 1 }
        };

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => _service.CreateAsync(request));

        Assert.Equal("Escolha uma atividade ativa", ex.Message);
        _userRepoMock.Verify(r => r.CreateAsync(It.IsAny<User>()), Times.Never);
    }

    [Fact]
    public async Task UpdateAsync_ReplacesEnrollments_AndAuditsPreviousAndNew()
    {
        var pilates = NewActivity("Pilates");
        var massagem = NewActivity("Massagem");
        var depilacao = NewActivity("Depilação");
        SetupActivities(pilates, massagem, depilacao);
        var student = SetupStudent(isActive: true);
        Enroll(student, pilates, 2);
        var removed = Enroll(student, massagem, 1);

        var request = UpdateRequestFor(student, new()
        {
            new() { ActivityId = pilates.Id, WeeklyFrequency = 3 },
            new() { ActivityId = depilacao.Id, WeeklyFrequency = 1 }
        });

        var dto = await _service.UpdateAsync(student.Id, request);

        Assert.Equal(
            new[] { (depilacao.Id, 1), (pilates.Id, 3) },
            student.Enrollments.OrderBy(e => e.Activity!.Name).Select(e => (e.ActivityId, e.WeeklyFrequency)));
        _studentRepoMock.Verify(r => r.UpdateWithEnrollmentsAsync(
            student,
            It.Is<IReadOnlyCollection<StudentActivity>>(a => a.Count == 1 && a.Single().ActivityId == depilacao.Id),
            It.Is<IReadOnlyCollection<StudentActivity>>(d => d.Count == 1 && d.Single() == removed)), Times.Once);
        Assert.Equal(4, dto.WeeklyFrequency);

        var log = Assert.Single(_auditLogs, l => l.Operation == AuditOperations.UpdateEnrollments);
        Assert.Equal(student.Id, log.EntityId);
        Assert.Equal(new[] { (massagem.Id, 1), (pilates.Id, 2) }, ReadAuditList(log.PreviousValue));
        Assert.Equal(new[] { (depilacao.Id, 1), (pilates.Id, 3) }, ReadAuditList(log.NewValue));
    }

    [Fact]
    public async Task UpdateAsync_KeepsExistingEnrollmentInInactiveActivity()
    {
        var inactive = NewActivity("Massagem", isActive: false);
        SetupActivities(inactive);
        var student = SetupStudent(isActive: true);
        var kept = Enroll(student, inactive, 1);

        await _service.UpdateAsync(student.Id, UpdateRequestFor(student, new()
        {
            new() { ActivityId = inactive.Id, WeeklyFrequency = 2 }
        }));

        Assert.Same(kept, Assert.Single(student.Enrollments));
        Assert.Equal(2, kept.WeeklyFrequency);
    }

    [Fact]
    public async Task UpdateAsync_RefusesNewEnrollmentInInactiveActivity_WithoutChangingStudent()
    {
        var pilates = NewActivity("Pilates");
        var inactive = NewActivity("Massagem", isActive: false);
        SetupActivities(pilates, inactive);
        var student = SetupStudent(isActive: true);
        Enroll(student, pilates, 2);

        var request = UpdateRequestFor(student, new()
        {
            new() { ActivityId = pilates.Id, WeeklyFrequency = 5 },
            new() { ActivityId = inactive.Id, WeeklyFrequency = 1 }
        });
        request.Name = "Outro nome";

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => _service.UpdateAsync(student.Id, request));

        Assert.Equal("Escolha uma atividade ativa", ex.Message);
        Assert.Equal("Aluno", student.Name);
        Assert.Equal(2, Assert.Single(student.Enrollments).WeeklyFrequency);
        _studentRepoMock.Verify(r => r.UpdateAsync(It.IsAny<Student>()), Times.Never);
        _studentRepoMock.Verify(r => r.UpdateWithEnrollmentsAsync(
            It.IsAny<Student>(), It.IsAny<IReadOnlyCollection<StudentActivity>>(),
            It.IsAny<IReadOnlyCollection<StudentActivity>>()), Times.Never);
    }

    [Fact]
    public async Task UpdateAsync_NullEnrollments_KeepsCurrentAndDoesNotAudit()
    {
        var pilates = NewActivity("Pilates");
        var student = SetupStudent(isActive: true);
        Enroll(student, pilates, 2);

        await _service.UpdateAsync(student.Id, UpdateRequestFor(student, null));

        Assert.Equal(2, Assert.Single(student.Enrollments).WeeklyFrequency);
        _studentRepoMock.Verify(r => r.UpdateAsync(student), Times.Once);
        Assert.DoesNotContain(_auditLogs, l => l.Operation == AuditOperations.UpdateEnrollments);
    }

    [Fact]
    public async Task GetByIdAsync_ReturnsUsagePerEnrollment_AndSumsOnlyActiveActivities()
    {
        var pilates = NewActivity("Pilates");
        var massagem = NewActivity("Massagem");
        var inactive = NewActivity("Yoga", isActive: false);
        var student = SetupStudent(isActive: true);
        Enroll(student, pilates, 2);
        Enroll(student, massagem, 3);
        Enroll(student, inactive, 2);

        var weekStart = WeekCalendar.StartOfWeek(WeekCalendar.Today(DateTime.UtcNow));
        Scheduling Booking(Activity activity, int dayOffset, SchedulingStatus status = SchedulingStatus.Scheduled) => new()
        {
            Id = Guid.NewGuid(),
            ClientId = ClientId,
            StudentId = student.Id,
            ActivityId = activity.Id,
            ScheduledDate = weekStart.AddDays(dayOffset),
            StartTime = TimeSpan.FromHours(10),
            EndTime = TimeSpan.FromHours(11),
            Status = status
        };
        var bookings = new List<Scheduling>
        {
            Booking(pilates, 0),
            Booking(pilates, 1, SchedulingStatus.Cancelled), // cancelada não conta
            Booking(pilates, -1),                            // semana anterior não conta
            Booking(massagem, 2), Booking(massagem, 3), Booking(massagem, 4), Booking(massagem, 6),
            Booking(inactive, 5)
        };
        _schedulingRepoMock.Setup(r => r.GetByStudentIdAsync(student.Id, It.IsAny<DateTime?>(), It.IsAny<DateTime?>()))
            .ReturnsAsync(bookings);

        var dto = await _service.GetByIdAsync(student.Id);

        Assert.NotNull(dto);
        var byName = dto!.Enrollments.ToDictionary(e => e.ActivityName);
        Assert.Equal((true, 2, 1, 1), (byName["Pilates"].ActivityIsActive, byName["Pilates"].WeeklyFrequency,
            byName["Pilates"].UsedThisWeek, byName["Pilates"].RemainingThisWeek));
        Assert.Equal((true, 3, 4, 0), (byName["Massagem"].ActivityIsActive, byName["Massagem"].WeeklyFrequency,
            byName["Massagem"].UsedThisWeek, byName["Massagem"].RemainingThisWeek));
        Assert.Equal((false, 2, 1, 1), (byName["Yoga"].ActivityIsActive, byName["Yoga"].WeeklyFrequency,
            byName["Yoga"].UsedThisWeek, byName["Yoga"].RemainingThisWeek));

        // Totais antigos: só Atividades ativas
        Assert.Equal(5, dto.WeeklyFrequency);
        Assert.Equal(5, dto.UsedClassesThisWeek);
        Assert.Equal(1, dto.RemainingClassesThisWeek);
    }
}
