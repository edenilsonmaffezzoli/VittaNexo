using Microsoft.Extensions.Configuration;
using Moq;
using VittaNexo.Application.DTOs;
using VittaNexo.Application.Interfaces;
using VittaNexo.Application.Services;
using VittaNexo.Domain.Entities;

namespace VittaNexo.Tests.Unit;

// Regras de senha (Requisitos 9.3, 12.3 a 12.6 e 16.3): limites de tamanho, senha atual,
// senha igual à atual, TokenVersion, troca obrigatória e auditoria sem senha nem hash.
public class PasswordRulesTests
{
    private const string CurrentPassword = "senha-atual-123";

    // Hash calculado uma vez: o BCrypt com fator 12 é lento de propósito
    private static readonly string CurrentHash = PasswordService.Hash(CurrentPassword);

    private static string OfLength(int length) => new('s', length);

    private static User NewUser(bool mustChangePassword = false, int tokenVersion = 3) => new()
    {
        Id = Guid.NewGuid(),
        Username = "usuario",
        Role = UserRole.Student,
        PasswordHash = CurrentHash,
        MustChangePassword = mustChangePassword,
        TokenVersion = tokenVersion
    };

    // ---- Senha provisória: de 6 a 100 caracteres ----

    [Theory]
    [InlineData(6)]
    [InlineData(100)]
    public void ValidateTemporary_AcceptsLengthsInsideRange(int length)
    {
        PasswordService.ValidateTemporary(OfLength(length));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(5)]
    [InlineData(101)]
    public void ValidateTemporary_RejectsLengthsOutsideRange(int length)
    {
        var ex = Assert.Throws<InvalidOperationException>(() => PasswordService.ValidateTemporary(OfLength(length)));

        Assert.Equal("A senha provisória deve ter de 6 a 100 caracteres", ex.Message);
    }

    [Fact]
    public void ValidateTemporary_RejectsNull()
    {
        var ex = Assert.Throws<InvalidOperationException>(() => PasswordService.ValidateTemporary(null));

        Assert.Equal(PasswordService.TemporaryLengthMessage, ex.Message);
    }

    // ---- Senha nova: de 8 a 100 caracteres e diferente da atual ----

    [Theory]
    [InlineData(8)]
    [InlineData(100)]
    public void ValidateNew_AcceptsLengthsInsideRange(int length)
    {
        PasswordService.ValidateNew(CurrentPassword, OfLength(length));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(7)]
    [InlineData(101)]
    public void ValidateNew_RejectsLengthsOutsideRange(int length)
    {
        var ex = Assert.Throws<InvalidOperationException>(() => PasswordService.ValidateNew(CurrentPassword, OfLength(length)));

        Assert.Equal("A nova senha deve ter de 8 a 100 caracteres", ex.Message);
    }

    [Fact]
    public void ValidateNew_RejectsSameAsCurrent()
    {
        var ex = Assert.Throws<InvalidOperationException>(() => PasswordService.ValidateNew(CurrentPassword, CurrentPassword));

        Assert.Equal("A nova senha deve ser diferente da atual", ex.Message);
    }

    [Fact]
    public void ValidateNew_ComparesCaseSensitive()
    {
        // Mudar só maiúsculas e minúsculas já é uma senha diferente
        PasswordService.ValidateNew(CurrentPassword, CurrentPassword.ToUpperInvariant());
    }

    // ---- SetTemporary: cadastro e redefinição ----

    [Theory]
    [InlineData(6)]
    [InlineData(100)]
    public void SetTemporary_HashesTurnsOnMandatoryChangeAndIncrementsTokenVersion(int length)
    {
        var user = NewUser(mustChangePassword: false, tokenVersion: 3);
        var temporary = OfLength(length);

        PasswordService.SetTemporary(user, temporary);

        Assert.NotEqual(temporary, user.PasswordHash);
        Assert.True(PasswordService.Verify(temporary, user.PasswordHash));
        Assert.True(user.MustChangePassword);
        Assert.Equal(4, user.TokenVersion);
    }

    [Theory]
    [InlineData(5)]
    [InlineData(101)]
    public void SetTemporary_InvalidLength_LeavesUserUnchanged(int length)
    {
        var user = NewUser(mustChangePassword: false, tokenVersion: 3);

        var ex = Assert.Throws<InvalidOperationException>(() => PasswordService.SetTemporary(user, OfLength(length)));

        Assert.Equal(PasswordService.TemporaryLengthMessage, ex.Message);
        Assert.Equal(CurrentHash, user.PasswordHash);
        Assert.False(user.MustChangePassword);
        Assert.Equal(3, user.TokenVersion);
    }

    // ---- Change: troca feita pelo próprio usuário ----

    [Theory]
    [InlineData(8)]
    [InlineData(100)]
    public void Change_Valid_HashesTurnsOffMandatoryChangeAndIncrementsTokenVersion(int length)
    {
        var user = NewUser(mustChangePassword: true, tokenVersion: 3);
        var next = OfLength(length);

        PasswordService.Change(user, CurrentPassword, next);

        Assert.True(PasswordService.Verify(next, user.PasswordHash));
        Assert.False(PasswordService.Verify(CurrentPassword, user.PasswordHash));
        Assert.False(user.MustChangePassword);
        Assert.Equal(4, user.TokenVersion);
    }

    [Fact]
    public void Change_WrongCurrent_LeavesHashAndTokenVersionUnchanged()
    {
        var user = NewUser(mustChangePassword: true, tokenVersion: 3);

        var ex = Assert.Throws<InvalidOperationException>(() => PasswordService.Change(user, "senha-errada", "senha-nova-123"));

        Assert.Equal("Senha atual incorreta", ex.Message);
        Assert.Equal(CurrentHash, user.PasswordHash);
        Assert.True(user.MustChangePassword);
        Assert.Equal(3, user.TokenVersion);
    }

    [Theory]
    [InlineData(7)]
    [InlineData(101)]
    public void Change_InvalidNewLength_LeavesUserUnchanged(int length)
    {
        var user = NewUser(mustChangePassword: true, tokenVersion: 3);

        var ex = Assert.Throws<InvalidOperationException>(() => PasswordService.Change(user, CurrentPassword, OfLength(length)));

        Assert.Equal(PasswordService.NewLengthMessage, ex.Message);
        Assert.Equal(CurrentHash, user.PasswordHash);
        Assert.True(user.MustChangePassword);
        Assert.Equal(3, user.TokenVersion);
    }

    [Fact]
    public void Change_SameAsCurrent_LeavesUserUnchanged()
    {
        var user = NewUser(mustChangePassword: true, tokenVersion: 3);

        var ex = Assert.Throws<InvalidOperationException>(() => PasswordService.Change(user, CurrentPassword, CurrentPassword));

        Assert.Equal(PasswordService.SameAsCurrentMessage, ex.Message);
        Assert.Equal(CurrentHash, user.PasswordHash);
        Assert.Equal(3, user.TokenVersion);
    }

    [Fact]
    public void Change_WrongCurrentIsCheckedBeforeNewPasswordRules()
    {
        // Senha atual errada e senha nova curta: a mensagem é a da senha atual
        var user = NewUser();

        var ex = Assert.Throws<InvalidOperationException>(() => PasswordService.Change(user, "senha-errada", OfLength(7)));

        Assert.Equal(PasswordService.WrongCurrentMessage, ex.Message);
    }

    // ---- Auditoria sem senha e sem hash (Requisito 16.3) ----

    [Fact]
    public async Task ChangePasswordAsync_InvalidNewPassword_DoesNotSaveNorAudit()
    {
        var userRepo = new Mock<IUserRepository>();
        var auditRepo = new Mock<IAuditLogRepository>();
        var config = new Mock<IConfiguration>();
        config.Setup(c => c["Jwt:Secret"]).Returns("chave-de-teste-com-mais-de-32-caracteres-0123456789");
        var user = NewUser(mustChangePassword: true, tokenVersion: 3);
        userRepo.Setup(r => r.GetByIdAsync(user.Id)).ReturnsAsync(user);
        var service = new AuthService(userRepo.Object, config.Object, auditRepo.Object);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => service.ChangePasswordAsync(user.Id,
            new ChangePasswordRequest { CurrentPassword = CurrentPassword, NewPassword = OfLength(7) }));

        Assert.Equal(PasswordService.NewLengthMessage, ex.Message);
        Assert.Equal(3, user.TokenVersion);
        userRepo.Verify(r => r.UpdateAsync(It.IsAny<User>()), Times.Never);
        auditRepo.Verify(r => r.CreateAsync(It.IsAny<AuditLog>()), Times.Never);
    }

    [Fact]
    public async Task ResetPasswordAsync_AuditHasNeitherPasswordNorOldOrNewHash()
    {
        var (service, studentRepo, userRepo, auditLogs) = NewStudentService();
        var user = NewUser(mustChangePassword: false, tokenVersion: 3);
        var student = new Student { Id = Guid.NewGuid(), Name = "Aluno", Email = "aluno@test.com", IsActive = true, UserId = user.Id, User = user };
        studentRepo.Setup(r => r.GetByIdAsync(student.Id)).ReturnsAsync(student);
        userRepo.Setup(r => r.GetByIdAsync(user.Id)).ReturnsAsync(user);
        const string temporary = "provisoria-nova";

        Assert.True(await service.ResetPasswordAsync(student.Id, temporary));

        Assert.Equal(4, user.TokenVersion);
        var log = Assert.Single(auditLogs);
        Assert.Equal(AuditOperations.ResetPassword, log.Operation);
        Assert.Equal(user.Id, log.EntityId);
        var content = $"{log.PreviousValue}|{log.NewValue}";
        Assert.DoesNotContain(temporary, content);
        Assert.DoesNotContain(CurrentPassword, content);
        Assert.DoesNotContain(CurrentHash, content);
        Assert.DoesNotContain(user.PasswordHash, content);
    }

    [Fact]
    public async Task CreateStudentAsync_AuditHasNeitherTemporaryPasswordNorHash()
    {
        var (service, _, userRepo, auditLogs) = NewStudentService();
        User? created = null;
        userRepo.Setup(r => r.CreateAsync(It.IsAny<User>()))
            .Callback((User u) => created = u)
            .ReturnsAsync((User u) => u);
        const string temporary = "provisoria-cadastro";

        await service.CreateAsync(new CreateStudentRequest
        {
            Username = "novoaluno",
            Name = "Novo Aluno",
            Email = "novo@test.com",
            Password = temporary
        });

        Assert.NotNull(created);
        Assert.True(created!.MustChangePassword);
        var content = string.Join("|", auditLogs.Select(l => $"{l.PreviousValue}|{l.NewValue}"));
        Assert.NotEmpty(auditLogs);
        Assert.DoesNotContain(temporary, content);
        Assert.DoesNotContain(created.PasswordHash, content);
    }

    private static (StudentService Service, Mock<IStudentRepository> StudentRepo, Mock<IUserRepository> UserRepo, List<AuditLog> AuditLogs)
        NewStudentService()
    {
        var clientId = Guid.NewGuid();
        var studentRepo = new Mock<IStudentRepository>();
        var userRepo = new Mock<IUserRepository>();
        var clientRepo = new Mock<IClientRepository>();
        var auditRepo = new Mock<IAuditLogRepository>();
        var auditLogs = new List<AuditLog>();

        studentRepo.Setup(r => r.CreateAsync(It.IsAny<Student>())).ReturnsAsync((Student s) => s);
        studentRepo.Setup(r => r.UpdateAsync(It.IsAny<Student>())).ReturnsAsync((Student s) => s);
        studentRepo.Setup(r => r.CountActiveForClientAsync(clientId)).ReturnsAsync(0);
        userRepo.Setup(r => r.CreateAsync(It.IsAny<User>())).ReturnsAsync((User u) => u);
        userRepo.Setup(r => r.UpdateAsync(It.IsAny<User>())).ReturnsAsync((User u) => u);
        clientRepo.Setup(r => r.GetByIdAsync(clientId))
            .ReturnsAsync(new Client { Id = clientId, TradeName = "Studio", MaxStudents = 10 });
        auditRepo.Setup(r => r.CreateAsync(It.IsAny<AuditLog>()))
            .Callback((AuditLog log) => auditLogs.Add(log))
            .ReturnsAsync((AuditLog log) => log);

        var service = new StudentService(
            studentRepo.Object,
            userRepo.Object,
            new Mock<IMonthlyPaymentRepository>().Object,
            new Mock<ISchedulingRepository>().Object,
            auditRepo.Object,
            clientRepo.Object,
            new FixedTenantContext(clientId),
            Guid.NewGuid(),
            "clientedemo");

        return (service, studentRepo, userRepo, auditLogs);
    }
}
