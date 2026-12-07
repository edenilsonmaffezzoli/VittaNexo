using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using VittaNexo.Api.Middleware;
using VittaNexo.Application.DTOs;
using VittaNexo.Application.Services;

namespace VittaNexo.Tests.Integration;

/// <summary>
/// Login, AccountStatusMiddleware e troca obrigatória de senha, pela API real (TestServer + InMemory).
/// </summary>
public class AuthFlowTests : IClassFixture<ApiFactory>
{
    private const string TemporaryPassword = "provisoria1";
    private const string NewPassword = "minha-senha-nova";

    private readonly ApiFactory _api;

    public AuthFlowTests(ApiFactory api)
    {
        _api = api;
    }

    private static Task<HttpResponseMessage> ChangePasswordAsync(HttpClient http, string current, string @new) =>
        http.PostAsJsonAsync("/api/auth/change-password",
            new ChangePasswordRequest { CurrentPassword = current, NewPassword = @new }, ApiFactory.Json);

    private static async Task AssertErrorAsync(HttpResponseMessage response, HttpStatusCode status, string code, string? message = null)
    {
        Assert.Equal(status, response.StatusCode);
        var (actualCode, actualMessage) = await ApiFactory.ReadErrorAsync(response);
        Assert.Equal(code, actualCode);
        if (message != null)
            Assert.Equal(message, actualMessage);
    }

    // ---------------------------------------------------------------- login (3.2, 3.3, 12.1)

    [Fact]
    public async Task Login_ClienteAtivo_Retorna200ComClientIdSemTrocaObrigatoria()
    {
        var client = await _api.SeedClientAsync();

        var login = await _api.LoginAsync(client.Username, client.Password);

        Assert.False(string.IsNullOrEmpty(login.Token));
        Assert.Equal("Client", login.User.Role);
        Assert.Equal(client.ClientId, login.ClientId);
        Assert.False(login.MustChangePassword);
    }

    [Fact]
    public async Task Login_SenhaErrada_Retorna401()
    {
        var client = await _api.SeedClientAsync();

        var response = await _api.PostLoginAsync(client.Username, "senha-errada");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        var (_, message) = await ApiFactory.ReadErrorAsync(response);
        Assert.Equal("Usuário ou senha inválidos", message);
    }

    [Fact]
    public async Task Login_ClienteInativo_Retorna403ComMensagemDoSuporte()
    {
        var client = await _api.SeedClientAsync(isActive: false);

        var response = await _api.PostLoginAsync(client.Username, client.Password);

        await AssertErrorAsync(response, HttpStatusCode.Forbidden,
            AccountStatusErrors.ClienteInativoCode, "Acesso do cliente desativado. Fale com o suporte do VittaNexo");
    }

    [Fact]
    public async Task Login_AlunoDeClienteInativo_Retorna403ComMensagemDoEstudio()
    {
        var client = await _api.SeedClientAsync(isActive: false);
        var student = await _api.SeedStudentAsync(client.ClientId);

        var response = await _api.PostLoginAsync(student.Username, student.Password);

        await AssertErrorAsync(response, HttpStatusCode.Forbidden,
            AccountStatusErrors.ClienteInativoCode, "Acesso desativado. Fale com o seu estúdio");
    }

    [Fact]
    public async Task Login_ClienteInativoComSenhaErrada_Retorna401SemRevelarSituacao()
    {
        var client = await _api.SeedClientAsync(isActive: false);

        var response = await _api.PostLoginAsync(client.Username, "senha-errada");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Login_ComTrocaObrigatoria_RetornaIndicacaoNaRespostaENoToken()
    {
        var client = await _api.SeedClientAsync();
        var student = await _api.SeedStudentAsync(client.ClientId, mustChangePassword: true, password: TemporaryPassword);

        var login = await _api.LoginAsync(student.Username, TemporaryPassword);

        Assert.True(login.MustChangePassword);
        Assert.Equal(client.ClientId, login.ClientId);
        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(login.Token);
        Assert.Equal("1", jwt.Claims.Single(c => c.Type == AuthClaimTypes.MustChangePassword).Value);
        Assert.Equal(client.ClientId.ToString(), jwt.Claims.Single(c => c.Type == "clientId").Value);
        Assert.Equal("0", jwt.Claims.Single(c => c.Type == AuthClaimTypes.TokenVersion).Value);
    }

    // ---------------------------------------------------------------- Cliente desativado com sessão aberta (3.4)

    [Fact]
    public async Task Middleware_ClienteDesativadoDepoisDoLogin_Recusa403ParaClienteEAluno()
    {
        var client = await _api.SeedClientAsync();
        var student = await _api.SeedStudentAsync(client.ClientId);
        var clientHttp = _api.CreateClientWithToken(await _api.LoginTokenAsync(client.Username, client.Password));
        var studentHttp = _api.CreateClientWithToken(await _api.LoginTokenAsync(student.Username, student.Password));

        // Antes da desativação os dois tokens funcionam
        Assert.Equal(HttpStatusCode.OK, (await clientHttp.GetAsync("/api/client/me")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await studentHttp.GetAsync("/api/students/me")).StatusCode);

        // Desativação pelo ADM: o middleware confere a situação do Cliente a cada requisição
        var admin = await _api.SeedAdminAsync();
        var adminHttp = _api.CreateClientWithToken(await _api.LoginTokenAsync(admin.Username, admin.Password));
        Assert.Equal(HttpStatusCode.OK, (await adminHttp.PostAsync($"/api/admin/clients/{client.ClientId}/deactivate", null)).StatusCode);

        await AssertErrorAsync(await clientHttp.GetAsync("/api/client/me"), HttpStatusCode.Forbidden,
            AccountStatusErrors.ClienteInativoCode, AccountStatusErrors.ClienteInativoClientMessage);
        await AssertErrorAsync(await studentHttp.GetAsync("/api/students/me"), HttpStatusCode.Forbidden,
            AccountStatusErrors.ClienteInativoCode, AccountStatusErrors.ClienteInativoStudentMessage);

        // Reativação pelo ADM devolve o acesso com os mesmos tokens (3.5)
        Assert.Equal(HttpStatusCode.OK, (await adminHttp.PostAsync($"/api/admin/clients/{client.ClientId}/activate", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await clientHttp.GetAsync("/api/client/me")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await studentHttp.GetAsync("/api/students/me")).StatusCode);
    }

    // ---------------------------------------------------------------- redefinição invalida tokens (10.3, 11.3)

    [Fact]
    public async Task RedefinicaoPeloCliente_TokenAntigoDoAluno_Recusado401()
    {
        var client = await _api.SeedClientAsync();
        var student = await _api.SeedStudentAsync(client.ClientId);
        var oldStudentHttp = _api.CreateClientWithToken(await _api.LoginTokenAsync(student.Username, student.Password));
        Assert.Equal(HttpStatusCode.OK, (await oldStudentHttp.GetAsync("/api/students/me")).StatusCode);

        var clientHttp = _api.CreateClientWithToken(await _api.LoginTokenAsync(client.Username, client.Password));
        var reset = await clientHttp.PutAsJsonAsync($"/api/students/{student.StudentId}/password",
            new { temporaryPassword = TemporaryPassword }, ApiFactory.Json);
        Assert.Equal(HttpStatusCode.NoContent, reset.StatusCode);

        // Token emitido antes da redefinição deixa de valer
        await AssertErrorAsync(await oldStudentHttp.GetAsync("/api/students/me"), HttpStatusCode.Unauthorized,
            AccountStatusErrors.SessaoInvalidaCode);

        // Senha antiga não entra; a provisória entra com troca obrigatória
        Assert.Equal(HttpStatusCode.Unauthorized, (await _api.PostLoginAsync(student.Username, student.Password)).StatusCode);
        var login = await _api.LoginAsync(student.Username, TemporaryPassword);
        Assert.True(login.MustChangePassword);

        var user = await _api.GetUserAsync(student.UserId);
        Assert.True(user.MustChangePassword);
        Assert.Equal(1, user.TokenVersion);
    }

    [Fact]
    public async Task RedefinicaoPeloAdm_TokenAntigoDoCliente_Recusado401()
    {
        var client = await _api.SeedClientAsync();
        var oldClientHttp = _api.CreateClientWithToken(await _api.LoginTokenAsync(client.Username, client.Password));
        Assert.Equal(HttpStatusCode.OK, (await oldClientHttp.GetAsync("/api/client/me")).StatusCode);

        var admin = await _api.SeedAdminAsync();
        var adminHttp = _api.CreateClientWithToken(await _api.LoginTokenAsync(admin.Username, admin.Password));
        var reset = await adminHttp.PutAsJsonAsync($"/api/admin/clients/{client.ClientId}/password",
            new { temporaryPassword = TemporaryPassword }, ApiFactory.Json);
        Assert.Equal(HttpStatusCode.NoContent, reset.StatusCode);

        await AssertErrorAsync(await oldClientHttp.GetAsync("/api/client/me"), HttpStatusCode.Unauthorized,
            AccountStatusErrors.SessaoInvalidaCode);

        // Com a provisória, o Cliente entra mas só pode trocar a senha
        var login = await _api.LoginAsync(client.Username, TemporaryPassword);
        Assert.True(login.MustChangePassword);
        var newClientHttp = _api.CreateClientWithToken(login.Token);
        await AssertErrorAsync(await newClientHttp.GetAsync("/api/client/me"), HttpStatusCode.Forbidden,
            AccountStatusErrors.TrocaDeSenhaObrigatoriaCode);
    }

    // ---------------------------------------------------------------- troca obrigatória (12.2, 12.3)

    [Theory]
    [InlineData("/api/students/me")]
    [InlineData("/api/schedulings/my")]
    [InlineData("/api/payments/my")]
    public async Task TrocaObrigatoria_DemaisRotas_Recusadas403(string path)
    {
        var client = await _api.SeedClientAsync();
        var student = await _api.SeedStudentAsync(client.ClientId, mustChangePassword: true, password: TemporaryPassword);
        var http = _api.CreateClientWithToken(await _api.LoginTokenAsync(student.Username, TemporaryPassword));

        await AssertErrorAsync(await http.GetAsync(path), HttpStatusCode.Forbidden,
            AccountStatusErrors.TrocaDeSenhaObrigatoriaCode);
    }

    [Fact]
    public async Task TrocaObrigatoria_ClienteNaRotaDeAlunos_Recusada403()
    {
        var client = await _api.SeedClientAsync(mustChangePassword: true, password: TemporaryPassword);
        var http = _api.CreateClientWithToken(await _api.LoginTokenAsync(client.Username, TemporaryPassword));

        await AssertErrorAsync(await http.GetAsync("/api/students"), HttpStatusCode.Forbidden,
            AccountStatusErrors.TrocaDeSenhaObrigatoriaCode);
    }

    [Fact]
    public async Task TrocaObrigatoria_FluxoCompleto()
    {
        var client = await _api.SeedClientAsync();
        var student = await _api.SeedStudentAsync(client.ClientId, mustChangePassword: true, password: TemporaryPassword);

        // 1. Login com a provisória indica a troca obrigatória
        var first = await _api.LoginAsync(student.Username, TemporaryPassword);
        Assert.True(first.MustChangePassword);
        var oldHttp = _api.CreateClientWithToken(first.Token);
        await AssertErrorAsync(await oldHttp.GetAsync("/api/students/me"), HttpStatusCode.Forbidden,
            AccountStatusErrors.TrocaDeSenhaObrigatoriaCode);

        // 2. A troca é a rota liberada; senha atual errada é recusada com 400
        var wrong = await ChangePasswordAsync(oldHttp, "senha-errada", NewPassword);
        Assert.Equal(HttpStatusCode.BadRequest, wrong.StatusCode);
        Assert.Equal(PasswordService.WrongCurrentMessage, (await ApiFactory.ReadErrorAsync(wrong)).Message);

        // 3. Troca válida devolve um login novo sem a indicação
        var changed = await ChangePasswordAsync(oldHttp, TemporaryPassword, NewPassword);
        Assert.Equal(HttpStatusCode.OK, changed.StatusCode);
        var second = (await changed.Content.ReadFromJsonAsync<LoginResponse>(ApiFactory.Json))!;
        Assert.False(second.MustChangePassword);
        Assert.NotEqual(first.Token, second.Token);
        Assert.Equal("0", new JwtSecurityTokenHandler().ReadJwtToken(second.Token)
            .Claims.Single(c => c.Type == AuthClaimTypes.MustChangePassword).Value);

        // 4. O token novo funciona e o antigo deixa de valer
        var newHttp = _api.CreateClientWithToken(second.Token);
        var me = await newHttp.GetAsync("/api/students/me");
        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
        var meBody = await me.Content.ReadFromJsonAsync<JsonElement>(ApiFactory.Json);
        Assert.Equal(student.StudentId, meBody.GetProperty("id").GetGuid());
        Assert.Equal(HttpStatusCode.OK, (await newHttp.GetAsync("/api/schedulings/my")).StatusCode);

        await AssertErrorAsync(await oldHttp.GetAsync("/api/students/me"), HttpStatusCode.Unauthorized,
            AccountStatusErrors.SessaoInvalidaCode);

        // 5. A senha provisória não entra mais; a nova entra sem troca obrigatória
        Assert.Equal(HttpStatusCode.Unauthorized, (await _api.PostLoginAsync(student.Username, TemporaryPassword)).StatusCode);
        var third = await _api.LoginAsync(student.Username, NewPassword);
        Assert.False(third.MustChangePassword);

        var user = await _api.GetUserAsync(student.UserId);
        Assert.False(user.MustChangePassword);
        Assert.Equal(1, user.TokenVersion);
    }

    [Fact]
    public async Task TrocaVoluntaria_SemTrocaObrigatoria_InvalidaTokenAnterior()
    {
        var client = await _api.SeedClientAsync();
        var oldToken = await _api.LoginTokenAsync(client.Username, client.Password);
        var oldHttp = _api.CreateClientWithToken(oldToken);

        var changed = await ChangePasswordAsync(oldHttp, client.Password, NewPassword);
        Assert.Equal(HttpStatusCode.OK, changed.StatusCode);
        var login = (await changed.Content.ReadFromJsonAsync<LoginResponse>(ApiFactory.Json))!;

        Assert.Equal(HttpStatusCode.OK, (await _api.CreateClientWithToken(login.Token).GetAsync("/api/client/me")).StatusCode);
        await AssertErrorAsync(await oldHttp.GetAsync("/api/client/me"), HttpStatusCode.Unauthorized,
            AccountStatusErrors.SessaoInvalidaCode);
    }

    [Fact]
    public async Task SemToken_RotaProtegida_Retorna401()
    {
        var response = await _api.CreateClient().GetAsync("/api/students/me");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
