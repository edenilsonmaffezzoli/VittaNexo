using System.Net;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.ActionConstraints;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using VittaNexo.Api.Controllers;

namespace VittaNexo.Tests.Integration;

/// <summary>
/// Sobe uma API e faz login uma vez com ADM, Cliente e Aluno; os tokens são compartilhados pelos testes de perfis.
/// </summary>
public sealed class RoleAccessFixture : IAsyncLifetime
{
    public ApiFactory Api { get; } = new();

    public string AdminToken { get; private set; } = string.Empty;
    public string ClientToken { get; private set; } = string.Empty;
    public string StudentToken { get; private set; } = string.Empty;

    /// <summary>Atividade ativa do Cliente semeado, usada nas rotas que exigem <c>activityId</c>.</summary>
    public const string ActivityId = "9d4e2b17-5c3a-4f8e-a6b1-2c7d8e9f0a1b";

    public async Task InitializeAsync()
    {
        var admin = await Api.SeedAdminAsync();
        var client = await Api.SeedClientAsync();
        var student = await Api.SeedStudentAsync(client.ClientId);
        await Api.UseDbAsync(async db =>
        {
            db.Activities.Add(new VittaNexo.Domain.Entities.Activity
            {
                Id = Guid.Parse(ActivityId),
                ClientId = client.ClientId,
                Name = "Pilates",
                DefaultDurationMinutes = 60,
                DefaultCapacity = 3
            });
            // O Aluno só consulta os horários das Atividades em que é matriculado (10.4)
            db.StudentActivities.Add(new VittaNexo.Domain.Entities.StudentActivity
            {
                ClientId = client.ClientId,
                StudentId = student.StudentId,
                ActivityId = Guid.Parse(ActivityId),
                WeeklyFrequency = 2
            });
            await db.SaveChangesAsync();
        });

        AdminToken = await Api.LoginTokenAsync(admin.Username, admin.Password);
        ClientToken = await Api.LoginTokenAsync(client.Username, client.Password);
        StudentToken = await Api.LoginTokenAsync(student.Username, student.Password);
    }

    public async Task DisposeAsync() => await Api.DisposeAsync();

    public HttpClient For(string role) => Api.CreateClientWithToken(role switch
    {
        "Admin" => AdminToken,
        "Client" => ClientToken,
        "Student" => StudentToken,
        _ => throw new ArgumentOutOfRangeException(nameof(role), role, null)
    });
}

/// <summary>
/// Perfis por rota (Requisitos 1.6, 1.7 e 1.8 da gestão de Clientes; 1.11, 2.8, 10.3, 10.4 e 10.5 das Atividades):
/// <list type="bullet">
/// <item>ADM recebe 403 em todas as rotas do estúdio;</item>
/// <item>Cliente e Aluno recebem 403 nas rotas do ADM (<c>/api/admin/*</c> e <c>/api/audit</c>);</item>
/// <item>Aluno recebe 403 nas rotas do estúdio exclusivas do Cliente.</item>
/// </list>
/// O 403 de perfil vem da autorização, antes da leitura do corpo, por isso as rotas de escrita recebem um JSON mínimo.
/// </summary>
public class RoleAccessTests : IClassFixture<RoleAccessFixture>
{
    private const string AnyId = "3f1c9a52-7d4e-4b8a-9c21-5e6f7a8b9c0d";

    private readonly RoleAccessFixture _fx;

    public RoleAccessTests(RoleAccessFixture fx)
    {
        _fx = fx;
    }

    // ---------------------------------------------------------------- tabelas de rotas

    /// <summary>Rotas do estúdio exclusivas do Cliente: ADM e Aluno recebem 403.</summary>
    private static readonly (string Method, string Path)[] ClientOnlyStudioRoutes =
    [
        ("GET", "/api/students"),
        ("GET", "/api/students?isActive=true"),
        ("POST", "/api/students"),
        ("PUT", $"/api/students/{AnyId}"),
        ("DELETE", $"/api/students/{AnyId}"),
        ("POST", $"/api/students/{AnyId}/activate"),
        ("PUT", $"/api/students/{AnyId}/password"),
        ("GET", "/api/students/pending"),

        ("GET", "/api/schedulings"),
        ("GET", $"/api/schedulings/student/{AnyId}"),
        ("GET", $"/api/schedulings/can-schedule/{AnyId}"),

        ("GET", "/api/availableslots"),
        ("GET", $"/api/availableslots?activityId={AnyId}"),
        ("POST", "/api/availableslots"),
        ("PUT", $"/api/availableslots/{AnyId}"),
        ("DELETE", $"/api/availableslots/{AnyId}"),
        ("GET", $"/api/availableslots/{AnyId}/professional-change-preview?professionalId={AnyId}"),

        ("GET", "/api/timeblocks"),
        ("GET", $"/api/timeblocks/{AnyId}"),
        ("POST", "/api/timeblocks"),
        ("PUT", $"/api/timeblocks/{AnyId}"),
        ("DELETE", $"/api/timeblocks/{AnyId}"),
        ("POST", $"/api/timeblocks/{AnyId}/activate"),

        ("GET", "/api/payments"),
        ("GET", $"/api/payments/{AnyId}"),
        ("GET", $"/api/payments/student/{AnyId}"),
        ("GET", $"/api/payments/student/{AnyId}/2026/6"),
        ("POST", "/api/payments/register"),
        ("GET", "/api/payments/summary"),
        ("POST", "/api/payments/generate/2026/6"),

        ("GET", "/api/client/me"),

        ("GET", "/api/professionals"),
        ("GET", "/api/professionals?active=true"),
        ("GET", $"/api/professionals/{AnyId}"),
        ("POST", "/api/professionals"),
        ("PUT", $"/api/professionals/{AnyId}"),
        ("POST", $"/api/professionals/{AnyId}/deactivate"),
        ("POST", $"/api/professionals/{AnyId}/activate"),

        ("GET", "/api/activities"),
        ("GET", "/api/activities?active=true"),
        ("GET", $"/api/activities/{AnyId}"),
        ("POST", "/api/activities"),
        ("PUT", $"/api/activities/{AnyId}"),
        ("POST", $"/api/activities/{AnyId}/deactivate"),
        ("POST", $"/api/activities/{AnyId}/activate"),
        ("GET", $"/api/activities/{AnyId}/professional-change-preview?professionalId={AnyId}")
    ];

    /// <summary>Rotas do estúdio exclusivas do Aluno: ADM e Cliente recebem 403.</summary>
    private static readonly (string Method, string Path)[] StudentOnlyStudioRoutes =
    [
        ("GET", "/api/activities/mine")
    ];

    /// <summary>Rotas do estúdio abertas a Cliente e Aluno (o Aluno só vê e mexe no que é dele): ADM recebe 403.</summary>
    private static readonly (string Method, string Path)[] SharedStudioRoutes =
    [
        ("GET", "/api/students/me"),
        ("GET", $"/api/students/{AnyId}"),
        ("GET", "/api/schedulings/my"),
        ("GET", $"/api/schedulings/{AnyId}"),
        ("POST", "/api/schedulings"),
        ("POST", "/api/schedulings/recurring"),
        ("POST", "/api/schedulings/transfer"),
        ("POST", "/api/schedulings/cancel"),
        ("GET", "/api/payments/my"),
        ("GET", "/api/availableslots/day?date=2026-06-01"),
        ("GET", $"/api/availableslots/day?date=2026-06-01&activityId={AnyId}")
    ];

    /// <summary>Rotas do ADM: Cliente e Aluno recebem 403.</summary>
    private static readonly (string Method, string Path)[] AdminRoutes =
    [
        ("GET", "/api/admin/clients"),
        ("GET", "/api/admin/clients?search=studio&situation=Atrasado&active=true"),
        ("GET", $"/api/admin/clients/{AnyId}"),
        ("POST", "/api/admin/clients"),
        ("PUT", $"/api/admin/clients/{AnyId}"),
        ("POST", $"/api/admin/clients/{AnyId}/deactivate"),
        ("POST", $"/api/admin/clients/{AnyId}/activate"),
        ("PUT", $"/api/admin/clients/{AnyId}/password"),

        ("POST", "/api/admin/invoices/ensure-current-month"),
        ("POST", $"/api/admin/invoices/{AnyId}/payment"),
        ("DELETE", $"/api/admin/invoices/{AnyId}/payment"),

        ("GET", "/api/admin/dashboard"),
        ("GET", "/api/admin/dashboard?months=12"),

        ("GET", "/api/audit"),
        ("GET", $"/api/audit/entity/Student/{AnyId}"),
        ("GET", $"/api/audit/user/{AnyId}"),
        ("GET", "/api/audit/date-range?startDate=2026-01-01&endDate=2026-12-31")
    ];

    private static TheoryData<string, string> ToData(IEnumerable<(string Method, string Path)> routes)
    {
        var data = new TheoryData<string, string>();
        foreach (var (method, path) in routes)
            data.Add(method, path);
        return data;
    }

    public static TheoryData<string, string> StudioRoutes =>
        ToData(ClientOnlyStudioRoutes.Concat(SharedStudioRoutes).Concat(StudentOnlyStudioRoutes));
    public static TheoryData<string, string> ClientOnlyRoutes => ToData(ClientOnlyStudioRoutes);
    public static TheoryData<string, string> StudentOnlyRoutes => ToData(StudentOnlyStudioRoutes);
    public static TheoryData<string, string> AdminOnlyRoutes => ToData(AdminRoutes);

    // ---------------------------------------------------------------- HTTP

    private static HttpRequestMessage BuildRequest(string method, string path)
    {
        var request = new HttpRequestMessage(new HttpMethod(method), path);
        // Corpo mínimo nas rotas de escrita: o 403 tem de vir antes da validação do corpo
        if (method is "POST" or "PUT")
            request.Content = new StringContent("{}", Encoding.UTF8, "application/json");
        return request;
    }

    private async Task<HttpResponseMessage> SendAsync(string role, string method, string path) =>
        await _fx.For(role).SendAsync(BuildRequest(method, path));

    /// <summary>403 da autorização por perfil, e não do AccountStatusMiddleware (que sempre manda um código).</summary>
    private static async Task AssertRoleForbiddenAsync(HttpResponseMessage response, string role, string method, string path)
    {
        Assert.True(response.StatusCode == HttpStatusCode.Forbidden,
            $"{role} em {method} {path}: esperado 403, recebido {(int)response.StatusCode}");
        var (code, _) = await ApiFactory.ReadErrorAsync(response);
        Assert.Null(code);
    }

    // ---------------------------------------------------------------- recusas (1.6, 1.7, 1.8)

    [Theory]
    [MemberData(nameof(StudioRoutes))]
    public async Task Adm_RotasDoEstudio_Recusadas403(string method, string path)
    {
        var response = await SendAsync("Admin", method, path);

        await AssertRoleForbiddenAsync(response, "Admin", method, path);
    }

    [Theory]
    [MemberData(nameof(AdminOnlyRoutes))]
    public async Task Cliente_RotasDoAdm_Recusadas403(string method, string path)
    {
        var response = await SendAsync("Client", method, path);

        await AssertRoleForbiddenAsync(response, "Client", method, path);
    }

    [Theory]
    [MemberData(nameof(AdminOnlyRoutes))]
    public async Task Aluno_RotasDoAdm_Recusadas403(string method, string path)
    {
        var response = await SendAsync("Student", method, path);

        await AssertRoleForbiddenAsync(response, "Student", method, path);
    }

    [Theory]
    [MemberData(nameof(ClientOnlyRoutes))]
    public async Task Aluno_RotasExclusivasDoCliente_Recusadas403(string method, string path)
    {
        var response = await SendAsync("Student", method, path);

        await AssertRoleForbiddenAsync(response, "Student", method, path);
    }

    [Theory]
    [MemberData(nameof(StudentOnlyRoutes))]
    public async Task Cliente_RotasExclusivasDoAluno_Recusadas403(string method, string path)
    {
        var response = await SendAsync("Client", method, path);

        await AssertRoleForbiddenAsync(response, "Client", method, path);
    }

    // ---------------------------------------------------------------- acessos permitidos

    [Theory]
    [InlineData("Client", "/api/students")]
    [InlineData("Client", "/api/availableslots?activityId=" + RoleAccessFixture.ActivityId)]
    [InlineData("Client", "/api/client/me")]
    [InlineData("Client", "/api/professionals")]
    [InlineData("Client", "/api/activities")]
    [InlineData("Student", "/api/activities/mine")]
    [InlineData("Client", "/api/availableslots/day?date=2026-06-01&activityId=" + RoleAccessFixture.ActivityId)]
    [InlineData("Admin", "/api/admin/clients")]
    [InlineData("Admin", "/api/admin/dashboard")]
    [InlineData("Admin", "/api/audit")]
    [InlineData("Student", "/api/students/me")]
    [InlineData("Student", "/api/schedulings/my")]
    [InlineData("Student", "/api/payments/my")]
    [InlineData("Student", "/api/availableslots/day?date=2026-06-01&activityId=" + RoleAccessFixture.ActivityId)]
    public async Task PerfilCerto_Retorna200(string role, string path)
    {
        var response = await SendAsync(role, "GET", path);

        Assert.True(response.StatusCode == HttpStatusCode.OK,
            $"{role} em GET {path}: esperado 200, recebido {(int)response.StatusCode} {await response.Content.ReadAsStringAsync()}");
    }

    /// <summary>A grade e os horários do dia são sempre de uma Atividade: sem ela, 400 (4.11, 7.2).</summary>
    [Theory]
    [InlineData("Client", "/api/availableslots")]
    [InlineData("Client", "/api/availableslots/day?date=2026-06-01")]
    [InlineData("Student", "/api/availableslots/day?date=2026-06-01")]
    public async Task GradeEDia_SemAtividade_Retornam400(string role, string path)
    {
        var response = await SendAsync(role, "GET", path);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var (_, message) = await ApiFactory.ReadErrorAsync(response);
        Assert.Equal(AvailableSlotsController.ActivityRequiredMessage, message);
    }

    /// <summary>Atividade inexistente (ou de outro Cliente) responde como registro inexistente (10.2).</summary>
    [Theory]
    [InlineData("Client", $"/api/availableslots?activityId={AnyId}")]
    [InlineData("Student", $"/api/availableslots/day?date=2026-06-01&activityId={AnyId}")]
    public async Task GradeEDia_AtividadeDesconhecida_Retornam404(string role, string path)
    {
        var response = await SendAsync(role, "GET", path);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    // ---------------------------------------------------------------- todas as rotas registradas

    private static readonly Type[] AdminControllers =
    [
        typeof(AdminClientsController),
        typeof(AdminInvoicesController),
        typeof(AdminDashboardController),
        typeof(AuditController)
    ];

    private static readonly Type[] StudioControllers =
    [
        typeof(StudentsController),
        typeof(SchedulingsController),
        typeof(AvailableSlotsController),
        typeof(TimeBlocksController),
        typeof(PaymentsController),
        typeof(ClientAccountController),
        typeof(ProfessionalsController),
        typeof(ActivitiesController)
    ];

    private static readonly Type[] OtherControllers = [typeof(AuthController)];

    private sealed record Endpoint(Type Controller, MethodInfo Action, string Method, string Template);

    private IReadOnlyList<Endpoint> RegisteredEndpoints()
    {
        var provider = _fx.Api.Services.GetRequiredService<IActionDescriptorCollectionProvider>();
        return provider.ActionDescriptors.Items
            .OfType<ControllerActionDescriptor>()
            .SelectMany(d => (d.ActionConstraints?.OfType<HttpMethodActionConstraint>().SelectMany(c => c.HttpMethods) ?? [])
                .Select(m => new Endpoint(d.ControllerTypeInfo.AsType(), d.MethodInfo, m, d.AttributeRouteInfo!.Template!)))
            .ToList();
    }

    /// <summary>Troca os parâmetros do template por valores válidos para a restrição da rota.</summary>
    private static string ToPath(string template) =>
        "/" + Regex.Replace(template, @"\{(\w+)(?::(\w+))?\}", m => m.Groups[2].Value switch
        {
            "guid" => AnyId,
            "int" => "1",
            _ => "Student"
        });

    [Fact]
    public void TodosOsControllers_EstaoClassificados()
    {
        var known = AdminControllers.Concat(StudioControllers).Concat(OtherControllers).ToHashSet();
        var unknown = RegisteredEndpoints().Select(e => e.Controller).Distinct().Where(t => !known.Contains(t)).ToList();

        Assert.True(unknown.Count == 0,
            "Controller sem classificação nos testes de perfis: " + string.Join(", ", unknown.Select(t => t.Name)));
    }

    /// <summary>Percorre todas as rotas registradas na API, não só as das tabelas acima.</summary>
    [Fact]
    public async Task TodasAsRotasRegistradas_RecusamOPerfilErrado()
    {
        var failures = new List<string>();

        foreach (var endpoint in RegisteredEndpoints())
        {
            var path = ToPath(endpoint.Template);
            string[] deniedRoles = AdminControllers.Contains(endpoint.Controller) ? ["Client", "Student"]
                : StudioControllers.Contains(endpoint.Controller) ? ["Admin"]
                : [];

            foreach (var role in deniedRoles)
            {
                var response = await SendAsync(role, endpoint.Method, path);
                if (response.StatusCode != HttpStatusCode.Forbidden)
                    failures.Add($"{role} em {endpoint.Method} {path}: {(int)response.StatusCode}");
            }
        }

        Assert.True(failures.Count == 0, "Rotas acessíveis ao perfil errado:\n" + string.Join("\n", failures));
    }

    // ---------------------------------------------------------------- sem exclusão (1.11, 2.8)

    [Fact]
    public void AtividadesEProfissionais_NaoTemRotaDeExclusao()
    {
        var endpoints = RegisteredEndpoints()
            .Where(e => e.Controller == typeof(ActivitiesController) || e.Controller == typeof(ProfessionalsController))
            .ToList();

        // Garante que a busca encontrou as rotas dos dois controllers antes de procurar o DELETE
        Assert.Contains(endpoints, e => e.Controller == typeof(ActivitiesController));
        Assert.Contains(endpoints, e => e.Controller == typeof(ProfessionalsController));
        var deletes = endpoints
            .Where(e => string.Equals(e.Method, "DELETE", StringComparison.OrdinalIgnoreCase))
            .Select(e => $"{e.Controller.Name}.{e.Action.Name}: DELETE /{e.Template}")
            .ToList();
        Assert.True(deletes.Count == 0, "Rotas de exclusão encontradas:\n" + string.Join("\n", deletes));
    }

    /// <summary>O DELETE não é atendido nem para o Cliente, dono das Atividades e dos Profissionais.</summary>
    [Theory]
    [InlineData($"/api/activities/{RoleAccessFixture.ActivityId}")]
    [InlineData($"/api/professionals/{AnyId}")]
    public async Task Cliente_DeleteEmAtividadeOuProfissional_NaoExiste(string path)
    {
        var response = await SendAsync("Client", "DELETE", path);

        Assert.True(response.StatusCode is HttpStatusCode.MethodNotAllowed or HttpStatusCode.NotFound,
            $"Client em DELETE {path}: esperado 405 ou 404, recebido {(int)response.StatusCode}");
    }

    // ---------------------------------------------------------------- atributos [Authorize]

    /// <summary>
    /// Perfis que passam por todos os [Authorize] do controller e da action (os atributos se somam: cada um
    /// precisa aceitar o perfil). Nulo quando a action aceita requisição anônima.
    /// </summary>
    private static HashSet<string>? AllowedRoles(Type controller, MethodInfo action)
    {
        if (controller.GetCustomAttributes<AllowAnonymousAttribute>(true).Any() ||
            action.GetCustomAttributes<AllowAnonymousAttribute>(true).Any())
            return null;

        var attributes = controller.GetCustomAttributes<AuthorizeAttribute>(true)
            .Concat(action.GetCustomAttributes<AuthorizeAttribute>(true))
            .ToList();
        if (attributes.Count == 0)
            return null;

        var allowed = new HashSet<string> { "Admin", "Client", "Student" };
        foreach (var attribute in attributes.Where(a => !string.IsNullOrWhiteSpace(a.Roles)))
            allowed.IntersectWith(attribute.Roles!.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries));
        return allowed;
    }

    [Fact]
    public void ControllersDoAdm_TodaActionExigeSomenteAdmin()
    {
        var failures = RegisteredEndpoints()
            .Where(e => AdminControllers.Contains(e.Controller))
            .Select(e => (e, roles: AllowedRoles(e.Controller, e.Action)))
            .Where(x => x.roles is null || !x.roles.SetEquals(["Admin"]))
            .Select(x => $"{x.e.Controller.Name}.{x.e.Action.Name}: {(x.roles is null ? "anônimo" : string.Join(",", x.roles))}")
            .ToList();

        Assert.True(failures.Count == 0, "Actions do ADM com perfil errado:\n" + string.Join("\n", failures));
    }

    [Fact]
    public void ControllersDoEstudio_NenhumaActionAceitaAdmin()
    {
        var failures = RegisteredEndpoints()
            .Where(e => StudioControllers.Contains(e.Controller))
            .Select(e => (e, roles: AllowedRoles(e.Controller, e.Action)))
            .Where(x => x.roles is null || x.roles.Contains("Admin") || x.roles.Count == 0)
            .Select(x => $"{x.e.Controller.Name}.{x.e.Action.Name}: {(x.roles is null ? "anônimo" : string.Join(",", x.roles))}")
            .ToList();

        Assert.True(failures.Count == 0, "Actions do estúdio com perfil errado:\n" + string.Join("\n", failures));
    }

    [Fact]
    public void ControllersDoEstudio_AlunoSoNasRotasDoProprioAluno()
    {
        // Rotas em que o Aluno entra; a regra de "só o que é dele" fica na action e nos testes de serviço
        var expected = new HashSet<string>
        {
            "StudentsController.GetById", "StudentsController.GetMe",
            "SchedulingsController.GetMySchedulings", "SchedulingsController.GetById",
            "SchedulingsController.Create", "SchedulingsController.CreateRecurring",
            "SchedulingsController.Transfer", "SchedulingsController.Cancel",
            "PaymentsController.GetMyPayments",
            "AvailableSlotsController.GetDay",
            "ActivitiesController.GetMine"
        };

        var actual = RegisteredEndpoints()
            .Where(e => StudioControllers.Contains(e.Controller))
            .Where(e => AllowedRoles(e.Controller, e.Action)?.Contains("Student") == true)
            .Select(e => $"{e.Controller.Name}.{e.Action.Name}")
            .ToHashSet();

        Assert.Equal(expected.Order(), actual.Order());
    }
}
