using System.IdentityModel.Tokens.Jwt;
using Microsoft.Extensions.Configuration;
using Moq;
using VittaNexo.Application.DTOs;
using VittaNexo.Application.Interfaces;
using VittaNexo.Application.Services;
using VittaNexo.Domain.Entities;

namespace VittaNexo.Tests.Unit;

public class AuthServiceTests
{
    private const string Password = "senha-correta";

    // Hash calculado uma vez: o BCrypt com fator 12 é lento de propósito
    private static readonly string PasswordHash = PasswordService.Hash(Password);

    private readonly Mock<IUserRepository> _userRepoMock = new();
    private readonly AuthService _service;

    public AuthServiceTests()
    {
        var config = new Mock<IConfiguration>();
        config.Setup(c => c["Jwt:Secret"]).Returns("chave-de-teste-com-mais-de-32-caracteres-0123456789");
        config.Setup(c => c["Jwt:Issuer"]).Returns("VittaNexo");
        config.Setup(c => c["Jwt:Audience"]).Returns("VittaNexo");
        _service = new AuthService(_userRepoMock.Object, config.Object, new Mock<IAuditLogRepository>().Object);
    }

    private User GivenUser(UserRole role, Client? client = null, bool mustChangePassword = false, int tokenVersion = 0)
    {
        var user = new User
        {
            Username = "fulano",
            PasswordHash = PasswordHash,
            Role = role,
            ClientId = client?.Id,
            Client = client,
            MustChangePassword = mustChangePassword,
            TokenVersion = tokenVersion,
            StudentId = role == UserRole.Student ? Guid.NewGuid() : null
        };
        _userRepoMock.Setup(r => r.GetByUsernameAsync("fulano")).ReturnsAsync(user);
        return user;
    }

    private static Client NewClient(bool isActive) => new()
    {
        TradeName = "Studio",
        ContactName = "Responsável",
        Email = "studio@teste.com",
        MaxStudents = 10,
        DueDay = 10,
        IsActive = isActive
    };

    private Task<LoginResult> Login(string password = Password) =>
        _service.AuthenticateAsync(new LoginRequest { Username = "fulano", Password = password });

    private static JwtSecurityToken Read(string token) => new JwtSecurityTokenHandler().ReadJwtToken(token);

    [Fact]
    public async Task Login_UnknownUser_ReturnsInvalidCredentials()
    {
        _userRepoMock.Setup(r => r.GetByUsernameAsync(It.IsAny<string>())).ReturnsAsync((User?)null);

        var result = await Login();

        Assert.False(result.Succeeded);
        Assert.Equal(LoginFailureReason.CredenciaisInvalidas, result.Failure);
    }

    [Fact]
    public async Task Login_WrongPassword_ReturnsInvalidCredentials()
    {
        GivenUser(UserRole.Client, NewClient(isActive: true));

        var result = await Login("senha-errada");

        Assert.Equal(LoginFailureReason.CredenciaisInvalidas, result.Failure);
        Assert.Null(result.Response);
    }

    [Fact]
    public async Task Login_InactiveUser_ReturnsInvalidCredentials()
    {
        var user = GivenUser(UserRole.Student, NewClient(isActive: true));
        user.IsActive = false;

        var result = await Login();

        Assert.Equal(LoginFailureReason.CredenciaisInvalidas, result.Failure);
    }

    [Fact]
    public async Task Login_WrongPasswordOfInactiveClient_DoesNotRevealClientStatus()
    {
        GivenUser(UserRole.Client, NewClient(isActive: false));

        var result = await Login("senha-errada");

        Assert.Equal(LoginFailureReason.CredenciaisInvalidas, result.Failure);
    }

    [Fact]
    public async Task Login_ClientOfInactiveClient_ReturnsClienteInativo()
    {
        GivenUser(UserRole.Client, NewClient(isActive: false));

        var result = await Login();

        Assert.False(result.Succeeded);
        Assert.Equal(LoginFailureReason.ClienteInativo, result.Failure);
    }

    [Fact]
    public async Task Login_StudentOfInactiveClient_ReturnsAlunoDeClienteInativo()
    {
        GivenUser(UserRole.Student, NewClient(isActive: false));

        var result = await Login();

        Assert.False(result.Succeeded);
        Assert.Equal(LoginFailureReason.AlunoDeClienteInativo, result.Failure);
    }

    [Fact]
    public async Task Login_ActiveClient_TokenHasClientIdVersionAndMustChangeFlag()
    {
        var client = NewClient(isActive: true);
        GivenUser(UserRole.Client, client, mustChangePassword: true, tokenVersion: 3);

        var result = await Login();

        Assert.True(result.Succeeded);
        var response = result.Response!;
        Assert.True(response.MustChangePassword);
        Assert.Equal(client.Id, response.ClientId);
        Assert.Equal("Client", response.User.Role);

        var token = Read(response.Token);
        Assert.Equal(client.Id.ToString(), token.Claims.Single(c => c.Type == TenantClaimTypes.ClientId).Value);
        Assert.Equal("3", token.Claims.Single(c => c.Type == AuthClaimTypes.TokenVersion).Value);
        Assert.Equal("1", token.Claims.Single(c => c.Type == AuthClaimTypes.MustChangePassword).Value);
    }

    [Fact]
    public async Task Login_Student_WithoutMustChange_HasMcpZero()
    {
        var client = NewClient(isActive: true);
        var user = GivenUser(UserRole.Student, client);

        var result = await Login();

        Assert.True(result.Succeeded);
        Assert.False(result.Response!.MustChangePassword);
        var token = Read(result.Response.Token);
        Assert.Equal("0", token.Claims.Single(c => c.Type == AuthClaimTypes.MustChangePassword).Value);
        Assert.Equal(client.Id.ToString(), token.Claims.Single(c => c.Type == TenantClaimTypes.ClientId).Value);
        Assert.Equal(user.StudentId.ToString(), token.Claims.Single(c => c.Type == AuthClaimTypes.StudentId).Value);
    }

    [Fact]
    public async Task Login_Admin_HasNoClient()
    {
        GivenUser(UserRole.Admin);

        var result = await Login();

        Assert.True(result.Succeeded);
        Assert.Null(result.Response!.ClientId);
        var token = Read(result.Response.Token);
        Assert.Equal(string.Empty, token.Claims.Single(c => c.Type == TenantClaimTypes.ClientId).Value);
        Assert.Equal("0", token.Claims.Single(c => c.Type == AuthClaimTypes.TokenVersion).Value);
    }
}

// Troca de senha pelo próprio usuário (POST /api/auth/change-password).
// Os limites de tamanho ficam nos testes das regras de senha.
public class AuthServiceChangePasswordTests
{
    private const string CurrentPassword = "senha-provisoria";
    private const string NewPassword = "senha-nova-123";

    private static readonly string CurrentHash = PasswordService.Hash(CurrentPassword);

    private readonly Mock<IUserRepository> _userRepoMock = new();
    private readonly Mock<IAuditLogRepository> _auditLogRepoMock = new();
    private readonly List<AuditLog> _auditLogs = new();
    private readonly AuthService _service;

    public AuthServiceChangePasswordTests()
    {
        var config = new Mock<IConfiguration>();
        config.Setup(c => c["Jwt:Secret"]).Returns("chave-de-teste-com-mais-de-32-caracteres-0123456789");
        _userRepoMock.Setup(r => r.UpdateAsync(It.IsAny<User>())).ReturnsAsync((User u) => u);
        _auditLogRepoMock.Setup(r => r.CreateAsync(It.IsAny<AuditLog>()))
            .Callback<AuditLog>(_auditLogs.Add)
            .ReturnsAsync((AuditLog a) => a);
        _service = new AuthService(_userRepoMock.Object, config.Object, _auditLogRepoMock.Object);
    }

    private User GivenUser(bool mustChangePassword = true, int tokenVersion = 2)
    {
        var user = new User
        {
            Username = "aluno",
            PasswordHash = CurrentHash,
            Role = UserRole.Student,
            ClientId = Guid.NewGuid(),
            StudentId = Guid.NewGuid(),
            MustChangePassword = mustChangePassword,
            TokenVersion = tokenVersion
        };
        _userRepoMock.Setup(r => r.GetByIdAsync(user.Id)).ReturnsAsync(user);
        return user;
    }

    private Task<LoginResponse> Change(Guid userId, string current = CurrentPassword, string next = NewPassword) =>
        _service.ChangePasswordAsync(userId, new ChangePasswordRequest { CurrentPassword = current, NewPassword = next });

    [Fact]
    public async Task ChangePassword_WrongCurrent_ThrowsAndDoesNotSave()
    {
        var user = GivenUser();

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => Change(user.Id, current: "senha-errada"));

        Assert.Equal(PasswordService.WrongCurrentMessage, ex.Message);
        Assert.True(user.MustChangePassword);
        Assert.Equal(2, user.TokenVersion);
        _userRepoMock.Verify(r => r.UpdateAsync(It.IsAny<User>()), Times.Never);
        Assert.Empty(_auditLogs);
    }

    [Fact]
    public async Task ChangePassword_SameAsCurrent_Throws()
    {
        var user = GivenUser();

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => Change(user.Id, next: CurrentPassword));

        Assert.Equal(PasswordService.SameAsCurrentMessage, ex.Message);
    }

    [Fact]
    public async Task ChangePassword_UnknownUser_ThrowsUnauthorized()
    {
        _userRepoMock.Setup(r => r.GetByIdAsync(It.IsAny<Guid>())).ReturnsAsync((User?)null);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => Change(Guid.NewGuid()));
    }

    [Fact]
    public async Task ChangePassword_Success_ReturnsTokenWithNewVersionAndNoMustChange()
    {
        var user = GivenUser(mustChangePassword: true, tokenVersion: 2);

        var response = await Change(user.Id);

        Assert.False(response.MustChangePassword);
        Assert.Equal(user.ClientId, response.ClientId);
        Assert.True(PasswordService.Verify(NewPassword, user.PasswordHash));
        _userRepoMock.Verify(r => r.UpdateAsync(user), Times.Once);

        var token = new JwtSecurityTokenHandler().ReadJwtToken(response.Token);
        Assert.Equal("3", token.Claims.Single(c => c.Type == AuthClaimTypes.TokenVersion).Value);
        Assert.Equal("0", token.Claims.Single(c => c.Type == AuthClaimTypes.MustChangePassword).Value);
    }

    [Fact]
    public async Task ChangePassword_Success_AuditHasNoPasswordNorHash()
    {
        var user = GivenUser();

        await Change(user.Id);

        var log = Assert.Single(_auditLogs);
        Assert.Equal(AuditOperations.ChangePassword, log.Operation);
        Assert.Equal(nameof(User), log.EntityName);
        Assert.Equal(user.Id, log.EntityId);
        Assert.Equal(user.Id, log.UserId);
        Assert.Equal(user.Username, log.Username);

        var content = $"{log.PreviousValue}|{log.NewValue}";
        Assert.DoesNotContain(CurrentPassword, content);
        Assert.DoesNotContain(NewPassword, content);
        Assert.DoesNotContain(CurrentHash, content);
        Assert.DoesNotContain(user.PasswordHash, content);
    }
}
