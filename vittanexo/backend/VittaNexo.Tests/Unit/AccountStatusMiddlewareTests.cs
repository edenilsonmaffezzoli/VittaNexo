using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Moq;
using VittaNexo.Api.Middleware;
using VittaNexo.Application.Interfaces;
using VittaNexo.Application.Services;
using VittaNexo.Domain.Entities;

namespace VittaNexo.Tests.Unit;

public class AccountStatusMiddlewareTests
{
    private readonly Mock<IUserRepository> _userRepoMock = new();
    private bool _nextCalled;

    private AccountStatusMiddleware CreateMiddleware() => new(_ =>
    {
        _nextCalled = true;
        return Task.CompletedTask;
    });

    private static Client NewClient(bool isActive) => new()
    {
        TradeName = "Studio",
        ContactName = "Responsável",
        Email = "studio@teste.com",
        MaxStudents = 10,
        DueDay = 10,
        IsActive = isActive
    };

    private User GivenUser(UserRole role, Client? client = null, int tokenVersion = 0,
        bool mustChangePassword = false, bool isActive = true)
    {
        var user = new User
        {
            Username = "fulano",
            Role = role,
            ClientId = client?.Id,
            Client = client,
            TokenVersion = tokenVersion,
            MustChangePassword = mustChangePassword,
            IsActive = isActive
        };
        _userRepoMock.Setup(r => r.GetByIdAsync(user.Id)).ReturnsAsync(user);
        return user;
    }

    private static DefaultHttpContext NewContext(User? user, string? tokenVersion = null,
        string method = "GET", string path = "/api/students")
    {
        var context = new DefaultHttpContext();
        context.Request.Method = method;
        context.Request.Path = path;
        context.Response.Body = new MemoryStream();

        if (user != null)
        {
            var claims = new List<Claim>
            {
                new(ClaimTypes.NameIdentifier, user.Id.ToString()),
                new(ClaimTypes.Role, user.Role.ToString()),
                new(AuthClaimTypes.TokenVersion, tokenVersion ?? user.TokenVersion.ToString())
            };
            context.User = new ClaimsPrincipal(new ClaimsIdentity(claims, "Bearer"));
        }

        return context;
    }

    private async Task<DefaultHttpContext> Run(DefaultHttpContext context)
    {
        await CreateMiddleware().InvokeAsync(context, _userRepoMock.Object);
        return context;
    }

    private static (string? Code, string? Message) ReadError(HttpContext context)
    {
        context.Response.Body.Position = 0;
        using var doc = JsonDocument.Parse(context.Response.Body);
        return (doc.RootElement.GetProperty("code").GetString(), doc.RootElement.GetProperty("message").GetString());
    }

    [Fact]
    public async Task Anonymous_PassesWithoutQueryingDatabase()
    {
        var context = await Run(NewContext(user: null));

        Assert.True(_nextCalled);
        Assert.Equal(StatusCodes.Status200OK, context.Response.StatusCode);
        _userRepoMock.Verify(r => r.GetByIdAsync(It.IsAny<Guid>()), Times.Never);
    }

    [Theory]
    [InlineData(UserRole.Admin)]
    [InlineData(UserRole.Client)]
    [InlineData(UserRole.Student)]
    public async Task ValidAccount_CallsNext(UserRole role)
    {
        var client = role == UserRole.Admin ? null : NewClient(isActive: true);
        var user = GivenUser(role, client, tokenVersion: 2);

        var context = await Run(NewContext(user));

        Assert.True(_nextCalled);
        Assert.Equal(StatusCodes.Status200OK, context.Response.StatusCode);
    }

    [Fact]
    public async Task OldTokenVersion_Returns401SessaoInvalida()
    {
        // Senha redefinida depois da emissão do token: banco em 1, token em 0
        var user = GivenUser(UserRole.Student, NewClient(isActive: true), tokenVersion: 1);

        var context = await Run(NewContext(user, tokenVersion: "0"));

        Assert.False(_nextCalled);
        Assert.Equal(StatusCodes.Status401Unauthorized, context.Response.StatusCode);
        Assert.Equal((AccountStatusErrors.SessaoInvalidaCode, AccountStatusErrors.SessaoInvalidaMessage), ReadError(context));
    }

    [Theory]
    [InlineData("")]
    [InlineData("abc")]
    public async Task MissingOrInvalidTokenVersion_Returns401(string tokenVersion)
    {
        var user = GivenUser(UserRole.Client, NewClient(isActive: true));

        var context = await Run(NewContext(user, tokenVersion));

        Assert.False(_nextCalled);
        Assert.Equal(StatusCodes.Status401Unauthorized, context.Response.StatusCode);
    }

    [Fact]
    public async Task UserNotFound_Returns401()
    {
        var ghost = new User { Username = "removido", Role = UserRole.Client };
        _userRepoMock.Setup(r => r.GetByIdAsync(ghost.Id)).ReturnsAsync((User?)null);

        var context = await Run(NewContext(ghost));

        Assert.False(_nextCalled);
        Assert.Equal(StatusCodes.Status401Unauthorized, context.Response.StatusCode);
        Assert.Equal(AccountStatusErrors.SessaoInvalidaCode, ReadError(context).Code);
    }

    [Fact]
    public async Task InactiveUser_Returns401()
    {
        var user = GivenUser(UserRole.Student, NewClient(isActive: true), isActive: false);

        var context = await Run(NewContext(user));

        Assert.False(_nextCalled);
        Assert.Equal(StatusCodes.Status401Unauthorized, context.Response.StatusCode);
    }

    [Theory]
    [InlineData(UserRole.Client, AccountStatusErrors.ClienteInativoClientMessage)]
    [InlineData(UserRole.Student, AccountStatusErrors.ClienteInativoStudentMessage)]
    public async Task InactiveClient_Returns403ClienteInativo(UserRole role, string expectedMessage)
    {
        var user = GivenUser(role, NewClient(isActive: false));

        var context = await Run(NewContext(user));

        Assert.False(_nextCalled);
        Assert.Equal(StatusCodes.Status403Forbidden, context.Response.StatusCode);
        Assert.Equal((AccountStatusErrors.ClienteInativoCode, expectedMessage), ReadError(context));
    }

    [Fact]
    public async Task InactiveClient_TakesPrecedenceOverMustChangePassword()
    {
        var user = GivenUser(UserRole.Client, NewClient(isActive: false), mustChangePassword: true);

        var context = await Run(NewContext(user, method: "POST", path: AccountStatusMiddleware.ChangePasswordPath));

        Assert.False(_nextCalled);
        Assert.Equal(AccountStatusErrors.ClienteInativoCode, ReadError(context).Code);
    }

    [Theory]
    [InlineData("GET", "/api/students")]
    [InlineData("GET", "/api/auth/change-password")]
    [InlineData("POST", "/api/schedulings")]
    public async Task MustChangePassword_BlocksOtherRoutes(string method, string path)
    {
        var user = GivenUser(UserRole.Student, NewClient(isActive: true), mustChangePassword: true);

        var context = await Run(NewContext(user, method: method, path: path));

        Assert.False(_nextCalled);
        Assert.Equal(StatusCodes.Status403Forbidden, context.Response.StatusCode);
        Assert.Equal(
            (AccountStatusErrors.TrocaDeSenhaObrigatoriaCode, AccountStatusErrors.TrocaDeSenhaObrigatoriaMessage),
            ReadError(context));
    }

    [Theory]
    [InlineData("/api/auth/change-password")]
    [InlineData("/API/Auth/Change-Password")]
    [InlineData("/api/auth/change-password/")]
    public async Task MustChangePassword_AllowsChangePasswordPost(string path)
    {
        var user = GivenUser(UserRole.Client, NewClient(isActive: true), mustChangePassword: true);

        var context = await Run(NewContext(user, method: "POST", path: path));

        Assert.True(_nextCalled);
        Assert.Equal(StatusCodes.Status200OK, context.Response.StatusCode);
    }

    [Fact]
    public async Task MustChangePassword_IsReadFromDatabase_NotFromClaim()
    {
        // Token antigo com mcp=0, mas o banco diz que a troca é obrigatória
        var user = GivenUser(UserRole.Student, NewClient(isActive: true), mustChangePassword: true);
        var context = NewContext(user);
        ((ClaimsIdentity)context.User.Identity!).AddClaim(new Claim(AuthClaimTypes.MustChangePassword, "0"));

        await Run(context);

        Assert.False(_nextCalled);
        Assert.Equal(AccountStatusErrors.TrocaDeSenhaObrigatoriaCode, ReadError(context).Code);
    }

    [Theory]
    [InlineData("/health")]
    [InlineData("/swagger/index.html")]
    public async Task IgnoredPaths_PassEvenWithStaleToken(string path)
    {
        var user = GivenUser(UserRole.Client, NewClient(isActive: true), tokenVersion: 5);

        var context = await Run(NewContext(user, tokenVersion: "0", path: path));

        Assert.True(_nextCalled);
        _userRepoMock.Verify(r => r.GetByIdAsync(It.IsAny<Guid>()), Times.Never);
    }
}
