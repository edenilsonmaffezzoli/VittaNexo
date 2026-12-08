using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using VittaNexo.Api.Controllers;
using VittaNexo.Application.DTOs;
using VittaNexo.Application.Services;
using VittaNexo.Domain.Entities;

namespace VittaNexo.Tests.Integration;

/// <summary>
/// Dois Clientes (A e B), cada um com Atividades, Profissional, Horário e Aluno matriculado.
/// Os testes usam os tokens do Cliente A e do Aluno de A.
/// </summary>
public sealed class ActivityIsolationFixture : IAsyncLifetime
{
    public ApiFactory Api { get; } = new();

    /// <summary>Segunda-feira futura, dia do Horário de cada Atividade.</summary>
    public static readonly DateTime Monday = new(2030, 1, 7, 0, 0, 0, DateTimeKind.Utc);

    public Guid PilatesA { get; } = Guid.NewGuid();
    /// <summary>Atividade de A em que o Aluno de A não tem Matrícula.</summary>
    public Guid MassagemA { get; } = Guid.NewGuid();
    public Guid ProfessionalA { get; } = Guid.NewGuid();
    public Guid StudentA { get; private set; }
    public Guid ClientAId { get; private set; }

    public Guid ActivityB { get; } = Guid.NewGuid();
    public Guid ProfessionalB { get; } = Guid.NewGuid();
    public Guid StudentB { get; private set; }
    public const string ActivityBName = "Pilates Exclusivo B";

    public string ClientAToken { get; private set; } = string.Empty;
    public string StudentAToken { get; private set; } = string.Empty;

    public async Task InitializeAsync()
    {
        var clientA = await Api.SeedClientAsync();
        var clientB = await Api.SeedClientAsync();
        var studentA = await Api.SeedStudentAsync(clientA.ClientId);
        var studentB = await Api.SeedStudentAsync(clientB.ClientId);
        ClientAId = clientA.ClientId;
        StudentA = studentA.StudentId;
        StudentB = studentB.StudentId;

        // Sem Cliente no contexto: todo registro leva o ClientId explícito
        await Api.UseDbAsync(async db =>
        {
            db.Professionals.AddRange(
                new Professional { Id = ProfessionalA, ClientId = clientA.ClientId, Name = "Ana" },
                new Professional { Id = ProfessionalB, ClientId = clientB.ClientId, Name = "Bia" });
            db.Activities.AddRange(
                new Activity { Id = PilatesA, ClientId = clientA.ClientId, Name = "Pilates", DefaultDurationMinutes = 60, DefaultCapacity = 3 },
                new Activity { Id = MassagemA, ClientId = clientA.ClientId, Name = "Massagem", DefaultDurationMinutes = 50, DefaultCapacity = 1 },
                new Activity
                {
                    Id = ActivityB, ClientId = clientB.ClientId, Name = ActivityBName,
                    DefaultDurationMinutes = 60, DefaultCapacity = 3, DefaultProfessionalId = ProfessionalB
                });
            db.AvailableSlots.AddRange(
                Slot(clientA.ClientId, PilatesA),
                Slot(clientA.ClientId, MassagemA),
                Slot(clientB.ClientId, ActivityB));
            db.StudentActivities.AddRange(
                new StudentActivity { ClientId = clientA.ClientId, StudentId = StudentA, ActivityId = PilatesA, WeeklyFrequency = 2 },
                new StudentActivity { ClientId = clientB.ClientId, StudentId = StudentB, ActivityId = ActivityB, WeeklyFrequency = 3 });
            await db.SaveChangesAsync();
        });

        ClientAToken = await Api.LoginTokenAsync(clientA.Username, clientA.Password);
        StudentAToken = await Api.LoginTokenAsync(studentA.Username, studentA.Password);
    }

    private static AvailableSlot Slot(Guid clientId, Guid activityId) => new()
    {
        ClientId = clientId,
        ActivityId = activityId,
        DayOfWeek = DayOfWeek.Monday,
        StartTime = TimeSpan.FromHours(8),
        EndTime = TimeSpan.FromHours(9)
    };

    public async Task DisposeAsync() => await Api.DisposeAsync();

    public HttpClient ClientA() => Api.CreateClientWithToken(ClientAToken);
    public HttpClient StudentOfA() => Api.CreateClientWithToken(StudentAToken);
}

/// <summary>
/// Separação por Cliente das Atividades, dos Profissionais e das Matrículas (Requisitos 10.1, 10.2 e 10.4):
/// <list type="bullet">
/// <item>registros de outro Cliente respondem como inexistentes (404);</item>
/// <item>referências a Atividade ou Profissional de outro Cliente são recusadas com a mensagem do requisito;</item>
/// <item>o Aluno só vê as próprias Matrículas e os Horários das Atividades em que é matriculado.</item>
/// </list>
/// </summary>
public class ActivityIsolationTests : IClassFixture<ActivityIsolationFixture>
{
    private readonly ActivityIsolationFixture _fx;

    public ActivityIsolationTests(ActivityIsolationFixture fx)
    {
        _fx = fx;
    }

    private static async Task<T> ReadAsync<T>(HttpResponseMessage response)
    {
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, $"Esperado 2xx, recebido {(int)response.StatusCode} {body}");
        return JsonSerializer.Deserialize<T>(body, ApiFactory.Json)!;
    }

    private static async Task AssertBadRequestAsync(HttpResponseMessage response, string expectedMessage)
    {
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == HttpStatusCode.BadRequest, $"Esperado 400, recebido {(int)response.StatusCode} {body}");
        var (_, message) = await ApiFactory.ReadErrorAsync(response);
        Assert.Equal(expectedMessage, message);
    }

    private static SaveActivityRequest ValidActivity(string name, Guid? defaultProfessionalId = null) => new()
    {
        Name = name,
        DefaultDurationMinutes = 60,
        DefaultCapacity = 4,
        DefaultProfessionalId = defaultProfessionalId
    };

    // ---------------------------------------------------------------- listas (10.1)

    [Fact]
    public async Task Cliente_ListaDeAtividades_SoTemAsDele()
    {
        var activities = await ReadAsync<List<ActivityDto>>(await _fx.ClientA().GetAsync("/api/activities"));

        Assert.Contains(activities, a => a.Id == _fx.PilatesA);
        Assert.Contains(activities, a => a.Id == _fx.MassagemA);
        // Outros testes da classe podem cadastrar Atividades em A; nenhuma da lista é de outro Cliente
        var ids = activities.Select(a => a.Id).ToList();
        var owners = await _fx.Api.UseDbAsync(db => db.Activities.IgnoreQueryFilters()
            .Where(a => ids.Contains(a.Id)).Select(a => a.ClientId).Distinct().ToListAsync());
        Assert.Equal(new[] { _fx.ClientAId }, owners);
    }

    [Fact]
    public async Task Cliente_ListaDeProfissionais_SoTemOsDele()
    {
        var professionals = await ReadAsync<List<ProfessionalDto>>(await _fx.ClientA().GetAsync("/api/professionals"));

        Assert.Contains(professionals, p => p.Id == _fx.ProfessionalA);
        Assert.DoesNotContain(professionals, p => p.Id == _fx.ProfessionalB);
    }

    /// <summary>O nome único (1.5) vale dentro do Cliente: o nome de uma Atividade de B fica livre para A.</summary>
    [Fact]
    public async Task Cliente_NomeDeAtividadeDeOutroCliente_EstaLivre()
    {
        var response = await _fx.ClientA().PostAsJsonAsync("/api/activities", ValidActivity(ActivityIsolationFixture.ActivityBName), ApiFactory.Json);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    // ---------------------------------------------------------------- registros de outro Cliente: 404 (10.2)

    public static TheoryData<string, string> ForeignRecordRoutes => new()
    {
        { "GET", "/api/activities/{activityB}" },
        { "PUT", "/api/activities/{activityB}" },
        { "POST", "/api/activities/{activityB}/deactivate" },
        { "POST", "/api/activities/{activityB}/activate" },
        { "GET", "/api/activities/{activityB}/professional-change-preview?professionalId={professionalB}" },
        { "GET", "/api/professionals/{professionalB}" },
        { "PUT", "/api/professionals/{professionalB}" },
        { "POST", "/api/professionals/{professionalB}/deactivate" },
        { "POST", "/api/professionals/{professionalB}/activate" },
        { "GET", "/api/availableslots?activityId={activityB}" },
        { "GET", "/api/availableslots/day?date=2030-01-07&activityId={activityB}" },
        { "GET", "/api/students/{studentB}" }
    };

    [Theory]
    [MemberData(nameof(ForeignRecordRoutes))]
    public async Task Cliente_RegistroDeOutroCliente_Responde404(string method, string template)
    {
        var path = template
            .Replace("{activityB}", _fx.ActivityB.ToString())
            .Replace("{professionalB}", _fx.ProfessionalB.ToString())
            .Replace("{studentB}", _fx.StudentB.ToString());
        var request = new HttpRequestMessage(new HttpMethod(method), path);
        // PUT com corpo válido: o 404 vem da busca, não da validação
        if (method == "PUT")
        {
            request.Content = path.Contains("/professionals/")
                ? JsonContent.Create(new SaveProfessionalRequest { Name = "Outro nome" }, options: ApiFactory.Json)
                : JsonContent.Create(ValidActivity("Outro nome"), options: ApiFactory.Json);
        }

        var response = await _fx.ClientA().SendAsync(request);

        Assert.True(response.StatusCode == HttpStatusCode.NotFound,
            $"{method} {path}: esperado 404, recebido {(int)response.StatusCode} {await response.Content.ReadAsStringAsync()}");
    }

    /// <summary>As tentativas acima não mudaram nada em B.</summary>
    [Fact]
    public async Task Cliente_TentativasEmOutroCliente_NaoAlteramOsRegistros()
    {
        var client = _fx.ClientA();
        await client.PutAsJsonAsync($"/api/activities/{_fx.ActivityB}", ValidActivity("Alterado"), ApiFactory.Json);
        await client.PostAsync($"/api/activities/{_fx.ActivityB}/deactivate", null);
        await client.PutAsJsonAsync($"/api/professionals/{_fx.ProfessionalB}", new SaveProfessionalRequest { Name = "Alterado" }, ApiFactory.Json);
        await client.PostAsync($"/api/professionals/{_fx.ProfessionalB}/deactivate", null);

        var (activity, professional) = await _fx.Api.UseDbAsync(async db =>
            (await db.Activities.IgnoreQueryFilters().AsNoTracking().SingleAsync(a => a.Id == _fx.ActivityB),
             await db.Professionals.IgnoreQueryFilters().AsNoTracking().SingleAsync(p => p.Id == _fx.ProfessionalB)));

        Assert.Equal(ActivityIsolationFixture.ActivityBName, activity.Name);
        Assert.True(activity.IsActive);
        Assert.Equal("Bia", professional.Name);
        Assert.True(professional.IsActive);
    }

    // ---------------------------------------------------------------- referências a outro Cliente: 400

    [Fact]
    public async Task Cliente_HorarioNaAtividadeDeOutroCliente_Recusado()
    {
        var response = await _fx.ClientA().PostAsJsonAsync("/api/availableslots", new SaveAvailableSlotRequest
        {
            ActivityId = _fx.ActivityB,
            DayOfWeek = DayOfWeek.Tuesday,
            StartTime = TimeSpan.FromHours(10),
            EndTime = TimeSpan.FromHours(11)
        }, ApiFactory.Json);

        await AssertBadRequestAsync(response, AvailableSlotService.ActivityNotFoundMessage);
    }

    [Fact]
    public async Task Cliente_HorarioComProfissionalDeOutroCliente_Recusado()
    {
        var response = await _fx.ClientA().PostAsJsonAsync("/api/availableslots", new SaveAvailableSlotRequest
        {
            ActivityId = _fx.PilatesA,
            DayOfWeek = DayOfWeek.Tuesday,
            StartTime = TimeSpan.FromHours(10),
            EndTime = TimeSpan.FromHours(11),
            ProfessionalId = _fx.ProfessionalB
        }, ApiFactory.Json);

        await AssertBadRequestAsync(response, ActivityService.InactiveProfessionalMessage);
    }

    [Fact]
    public async Task Cliente_AtividadeComResponsavelDeOutroCliente_Recusada()
    {
        var response = await _fx.ClientA().PostAsJsonAsync("/api/activities",
            ValidActivity("Yoga", defaultProfessionalId: _fx.ProfessionalB), ApiFactory.Json);

        await AssertBadRequestAsync(response, ActivityService.InactiveProfessionalMessage);
    }

    [Fact]
    public async Task Cliente_BloqueioNaAtividadeDeOutroCliente_Recusado()
    {
        var response = await _fx.ClientA().PostAsJsonAsync("/api/timeblocks", new CreateTimeBlockRequest
        {
            ActivityId = _fx.ActivityB,
            DayOfWeek = DayOfWeek.Monday,
            StartTime = TimeSpan.FromHours(8),
            EndTime = TimeSpan.FromHours(9),
            Reason = "Manutenção"
        }, ApiFactory.Json);

        await AssertBadRequestAsync(response, TimeBlocksController.ForeignActivityMessage);
    }

    [Fact]
    public async Task Cliente_MatriculaNaAtividadeDeOutroCliente_Recusada()
    {
        var response = await _fx.ClientA().PutAsJsonAsync($"/api/students/{_fx.StudentA}", new UpdateStudentRequest
        {
            Name = "Aluno A",
            Email = "aluno.a@teste.local",
            MonthlyAmount = 150m,
            DueDay = 10,
            IsActive = true,
            Enrollments = [new EnrollmentRequest { ActivityId = _fx.ActivityB, WeeklyFrequency = 2 }]
        }, ApiFactory.Json);

        await AssertBadRequestAsync(response, StudentService.InactiveActivityMessage);

        // A Matrícula de A continua a mesma
        var enrollments = await _fx.Api.UseDbAsync(db => db.StudentActivities.IgnoreQueryFilters()
            .Where(e => e.StudentId == _fx.StudentA).Select(e => e.ActivityId).ToListAsync());
        Assert.Equal(new[] { _fx.PilatesA }, enrollments);
    }

    // ---------------------------------------------------------------- Aluno (10.4)

    [Fact]
    public async Task Aluno_MinhasAtividades_SoAsMatriculasDele()
    {
        var mine = await ReadAsync<List<MyActivityDto>>(await _fx.StudentOfA().GetAsync("/api/activities/mine"));

        var only = Assert.Single(mine);
        Assert.Equal(_fx.PilatesA, only.ActivityId);
        Assert.Equal(2, only.WeeklyFrequency);
    }

    [Fact]
    public async Task Aluno_HorariosDaAtividadeMatriculada_Retorna200()
    {
        var day = await ReadAsync<List<DaySlotDto>>(
            await _fx.StudentOfA().GetAsync($"/api/availableslots/day?date=2030-01-07&activityId={_fx.PilatesA}"));

        var slot = Assert.Single(day);
        Assert.Equal(TimeSpan.FromHours(8), slot.StartTime);
    }

    [Fact]
    public async Task Aluno_HorariosDeAtividadeSemMatricula_Recusado400()
    {
        var response = await _fx.StudentOfA().GetAsync($"/api/availableslots/day?date=2030-01-07&activityId={_fx.MassagemA}");

        await AssertBadRequestAsync(response, "Você não está matriculado nesta atividade");
    }

    /// <summary>O Cliente consulta o dia de qualquer Atividade dele, sem Matrícula.</summary>
    [Fact]
    public async Task Cliente_HorariosDeQualquerAtividadeDele_Retorna200()
    {
        var day = await ReadAsync<List<DaySlotDto>>(
            await _fx.ClientA().GetAsync($"/api/availableslots/day?date=2030-01-07&activityId={_fx.MassagemA}"));

        Assert.Single(day);
    }

    [Fact]
    public async Task Aluno_HorariosDaAtividadeDeOutroCliente_Responde404()
    {
        var response = await _fx.StudentOfA().GetAsync($"/api/availableslots/day?date=2030-01-07&activityId={_fx.ActivityB}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Aluno_AgendamentoNaAtividadeDeOutroCliente_Recusado()
    {
        var response = await _fx.StudentOfA().PostAsJsonAsync("/api/schedulings", new CreateSchedulingRequest
        {
            StudentId = _fx.StudentA,
            ActivityId = _fx.ActivityB,
            ScheduledDate = ActivityIsolationFixture.Monday,
            StartTime = TimeSpan.FromHours(8),
            DurationInMinutes = 60
        }, ApiFactory.Json);

        await AssertBadRequestAsync(response, SchedulingService.ActivityNotFoundMessage);
    }
}
