using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using VittaNexo.Application.DTOs;
using VittaNexo.Application.Interfaces;
using VittaNexo.Application.Services;
using VittaNexo.Domain.Entities;
using VittaNexo.Infrastructure.Data;
using VittaNexo.Infrastructure.Repositories;

namespace VittaNexo.Tests.Unit;

/// <summary>
/// Testes de exemplo do <see cref="ClientService"/> (tarefa 4.10): campos obrigatórios e intervalos
/// (Requisitos 2.3 e 2.4), nome de usuário único (2.5), edição sem mexer no Usuário (2.6),
/// plano novo só nas mensalidades futuras (2.8), limite reduzido mantendo os alunos (4.3)
/// e auditoria das ações do ADM (16.1, 16.3).
/// </summary>
public class ClientServiceValidationTests
{
    // 15/03/2026 12:00 UTC = 09:00 em São Paulo: a Data_Atual é 15/03/2026
    private static readonly TimeProvider MarchClock = new FixedTimeProvider(new DateTimeOffset(2026, 3, 15, 12, 0, 0, TimeSpan.Zero));

    // Um mês depois: a Data_Atual é 15/04/2026
    private static readonly TimeProvider AprilClock = new FixedTimeProvider(new DateTimeOffset(2026, 4, 15, 12, 0, 0, TimeSpan.Zero));

    private static readonly Guid AdminId = Guid.NewGuid();
    private const string AdminUsername = "usuarioadm";
    private const string TemporaryPassword = "provisoria1";

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }

    private readonly string _databaseName = Guid.NewGuid().ToString();

    private VittaNexoDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<VittaNexoDbContext>().UseInMemoryDatabase(_databaseName).Options,
            FixedTenantContext.None);

    private static ClientInvoiceService CreateInvoiceService(VittaNexoDbContext context, TimeProvider clock) =>
        new(new ClientInvoiceRepository(context), new AuditLogRepository(context), clock, AdminId, AdminUsername);

    // Um contexto por serviço, como o escopo de uma requisição
    private static ClientService CreateService(VittaNexoDbContext context, TimeProvider? clock = null)
    {
        var time = clock ?? MarchClock;
        return new ClientService(
            new ClientRepository(context),
            new UserRepository(context),
            new StudentRepository(context),
            CreateInvoiceService(context, time),
            new AuditLogRepository(context),
            time,
            AdminId,
            AdminUsername);
    }

    private static CreateClientRequest ValidCreate(string username = "studioalfa") => new()
    {
        TradeName = "Studio Alfa",
        ContactName = "Maria Souza",
        Email = "maria@alfa.com.br",
        MaxStudents = 30,
        PlanAmount = 149.90m,
        DueDay = 10,
        Username = username,
        TemporaryPassword = TemporaryPassword
    };

    private static UpdateClientRequest ValidUpdate() => new()
    {
        TradeName = "Studio Alfa",
        ContactName = "Maria Souza",
        Email = "maria@alfa.com.br",
        MaxStudents = 30,
        PlanAmount = 149.90m,
        DueDay = 10
    };

    private async Task<ClientDetailDto> CreateClientAsync(CreateClientRequest? request = null)
    {
        await using var context = CreateContext();
        return await CreateService(context).CreateAsync(request ?? ValidCreate());
    }

    /// <summary>Altera um campo dos Dados_do_Cliente a partir do nome e do valor em texto (null = não informado).</summary>
    private static void SetField(ClientDataRequest request, string field, string? value)
    {
        switch (field)
        {
            case nameof(ClientDataRequest.TradeName): request.TradeName = value; break;
            case nameof(ClientDataRequest.ContactName): request.ContactName = value; break;
            case nameof(ClientDataRequest.Email): request.Email = value; break;
            case nameof(ClientDataRequest.Document): request.Document = value; break;
            case nameof(ClientDataRequest.State): request.State = value; break;
            case nameof(ClientDataRequest.MaxStudents):
                request.MaxStudents = value is null ? null : int.Parse(value, CultureInfo.InvariantCulture);
                break;
            case nameof(ClientDataRequest.PlanAmount):
                request.PlanAmount = value is null ? null : decimal.Parse(value, CultureInfo.InvariantCulture);
                break;
            case nameof(ClientDataRequest.DueDay):
                request.DueDay = value is null ? null : int.Parse(value, CultureInfo.InvariantCulture);
                break;
            default: throw new ArgumentOutOfRangeException(nameof(field), field, null);
        }
    }

    private async Task AssertNothingSavedAsync()
    {
        await using var context = CreateContext();
        Assert.False(await context.Clients.AnyAsync());
        Assert.False(await context.Users.AnyAsync());
        Assert.False(await context.ClientInvoices.AnyAsync());
        Assert.False(await context.AuditLogs.AnyAsync());
    }

    // ---------- Cadastro: campos faltantes e inválidos (Requisitos 2.3 e 2.4) ----------

    [Theory]
    [InlineData(nameof(ClientDataRequest.TradeName), null, ClientService.TradeNameRequiredMessage)]
    [InlineData(nameof(ClientDataRequest.TradeName), "   ", ClientService.TradeNameRequiredMessage)]
    [InlineData(nameof(ClientDataRequest.ContactName), null, ClientService.ContactNameRequiredMessage)]
    [InlineData(nameof(ClientDataRequest.ContactName), "", ClientService.ContactNameRequiredMessage)]
    [InlineData(nameof(ClientDataRequest.Email), null, ClientService.EmailRequiredMessage)]
    [InlineData(nameof(ClientDataRequest.Email), " ", ClientService.EmailRequiredMessage)]
    [InlineData(nameof(ClientDataRequest.MaxStudents), null, ClientService.MaxStudentsRequiredMessage)]
    [InlineData(nameof(ClientDataRequest.PlanAmount), null, ClientService.PlanAmountRequiredMessage)]
    [InlineData(nameof(ClientDataRequest.DueDay), null, ClientService.DueDayRequiredMessage)]
    public async Task Create_CampoObrigatorioFaltando_RecusaComAMensagemDoCampoSemGravar(
        string field, string? value, string message)
    {
        var request = ValidCreate();
        SetField(request, field, value);

        await using (var context = CreateContext())
        {
            var ex = await Assert.ThrowsAsync<InvalidOperationException>(
                () => CreateService(context).CreateAsync(request));
            Assert.Equal(message, ex.Message);
        }

        await AssertNothingSavedAsync();
    }

    [Theory]
    [InlineData(nameof(ClientDataRequest.MaxStudents), "0", ClientService.MaxStudentsRangeMessage)]
    [InlineData(nameof(ClientDataRequest.MaxStudents), "-1", ClientService.MaxStudentsRangeMessage)]
    [InlineData(nameof(ClientDataRequest.MaxStudents), "10001", ClientService.MaxStudentsRangeMessage)]
    [InlineData(nameof(ClientDataRequest.PlanAmount), "-0.01", ClientService.PlanAmountNegativeMessage)]
    [InlineData(nameof(ClientDataRequest.DueDay), "0", ClientService.DueDayRangeMessage)]
    [InlineData(nameof(ClientDataRequest.DueDay), "29", ClientService.DueDayRangeMessage)]
    [InlineData(nameof(ClientDataRequest.Email), "maria", ClientService.EmailInvalidMessage)]
    [InlineData(nameof(ClientDataRequest.Email), "maria@alfa", ClientService.EmailInvalidMessage)]
    [InlineData(nameof(ClientDataRequest.Email), "maria souza@alfa.com", ClientService.EmailInvalidMessage)]
    [InlineData(nameof(ClientDataRequest.Document), "1234567890", ClientService.DocumentInvalidMessage)]
    [InlineData(nameof(ClientDataRequest.Document), "123456789012345", ClientService.DocumentInvalidMessage)]
    [InlineData(nameof(ClientDataRequest.Document), "123.456.789-0X", ClientService.DocumentInvalidMessage)]
    [InlineData(nameof(ClientDataRequest.State), "S", ClientService.StateInvalidMessage)]
    [InlineData(nameof(ClientDataRequest.State), "SPX", ClientService.StateInvalidMessage)]
    [InlineData(nameof(ClientDataRequest.State), "S1", ClientService.StateInvalidMessage)]
    public async Task Create_CampoForaDoIntervaloOuInvalido_RecusaComAMensagemDoCampoSemGravar(
        string field, string value, string message)
    {
        var request = ValidCreate();
        SetField(request, field, value);

        await using (var context = CreateContext())
        {
            var ex = await Assert.ThrowsAsync<InvalidOperationException>(
                () => CreateService(context).CreateAsync(request));
            Assert.Equal(message, ex.Message);
        }

        await AssertNothingSavedAsync();
    }

    [Theory]
    [InlineData(nameof(ClientDataRequest.MaxStudents), "1")]
    [InlineData(nameof(ClientDataRequest.MaxStudents), "10000")]
    [InlineData(nameof(ClientDataRequest.PlanAmount), "0")]
    [InlineData(nameof(ClientDataRequest.DueDay), "1")]
    [InlineData(nameof(ClientDataRequest.DueDay), "28")]
    public async Task Create_ValorNoLimiteDoIntervalo_Aceita(string field, string value)
    {
        var request = ValidCreate();
        SetField(request, field, value);

        var created = await CreateClientAsync(request);

        await using var context = CreateContext();
        var client = await context.Clients.SingleAsync(c => c.Id == created.Id);
        var saved = field switch
        {
            nameof(ClientDataRequest.MaxStudents) => client.MaxStudents.ToString(CultureInfo.InvariantCulture),
            nameof(ClientDataRequest.PlanAmount) => client.PlanAmount.ToString("0.##", CultureInfo.InvariantCulture),
            _ => client.DueDay.ToString(CultureInfo.InvariantCulture)
        };
        Assert.Equal(value, saved);
    }

    [Theory]
    [InlineData("12345678909", "12345678909")]           // CPF com 11 dígitos
    [InlineData("123.456.789-09", "12345678909")]        // CPF formatado
    [InlineData("12345678000190", "12345678000190")]     // CNPJ com 14 dígitos
    [InlineData(" 12.345.678/0001-90 ", "12345678000190")] // CNPJ formatado com espaços
    [InlineData("", null)]                               // vazio = não informado
    public async Task Create_Documento_GravaSoOsDigitos(string document, string? expected)
    {
        var request = ValidCreate();
        request.Document = document;

        var created = await CreateClientAsync(request);

        Assert.Equal(expected, created.Document);
        await using var context = CreateContext();
        Assert.Equal(expected, (await context.Clients.SingleAsync()).Document);
    }

    [Theory]
    [InlineData("sp", "SP")]
    [InlineData(" rj ", "RJ")]
    [InlineData("Mg", "MG")]
    [InlineData("  ", null)]
    public async Task Create_UF_GravaEmMaiusculas(string state, string? expected)
    {
        var request = ValidCreate();
        request.State = state;

        var created = await CreateClientAsync(request);

        Assert.Equal(expected, created.State);
    }

    // ---------- Nome de usuário único (Requisito 2.5) ----------

    [Fact]
    public async Task Create_UsuarioDeOutroCliente_RecusaSemGravarNovoCliente()
    {
        await CreateClientAsync();

        var request = ValidCreate();
        request.TradeName = "Outro Studio";
        await using (var context = CreateContext())
        {
            var ex = await Assert.ThrowsAsync<InvalidOperationException>(
                () => CreateService(context).CreateAsync(request));
            Assert.Equal(ClientService.UsernameInUseMessage, ex.Message);
        }

        await using var check = CreateContext();
        Assert.Equal("Studio Alfa", (await check.Clients.SingleAsync()).TradeName);
        Assert.Single(await check.Users.ToListAsync());
        Assert.Single(await check.ClientInvoices.ToListAsync());
    }

    [Fact]
    public async Task Create_UsuarioDeUmAluno_Recusa()
    {
        // Aluno de outro Cliente já usa o nome de usuário
        var other = await CreateClientAsync(ValidCreate("outrocliente"));
        await using (var context = CreateContext())
        {
            context.Users.Add(new User
            {
                Username = "alunoexistente",
                PasswordHash = PasswordService.Hash("senhaaluno"),
                Role = UserRole.Student,
                ClientId = other.Id
            });
            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext())
        {
            var ex = await Assert.ThrowsAsync<InvalidOperationException>(
                () => CreateService(context).CreateAsync(ValidCreate("alunoexistente")));
            Assert.Equal(ClientService.UsernameInUseMessage, ex.Message);
        }

        await using var check = CreateContext();
        Assert.Single(await check.Clients.ToListAsync());
    }

    // ---------- Edição (Requisitos 2.4, 2.6, 2.8 e 4.3) ----------

    [Theory]
    [InlineData(nameof(ClientDataRequest.TradeName), null, ClientService.TradeNameRequiredMessage)]
    [InlineData(nameof(ClientDataRequest.MaxStudents), null, ClientService.MaxStudentsRequiredMessage)]
    [InlineData(nameof(ClientDataRequest.MaxStudents), "0", ClientService.MaxStudentsRangeMessage)]
    [InlineData(nameof(ClientDataRequest.MaxStudents), "10001", ClientService.MaxStudentsRangeMessage)]
    [InlineData(nameof(ClientDataRequest.PlanAmount), "-0.01", ClientService.PlanAmountNegativeMessage)]
    [InlineData(nameof(ClientDataRequest.DueDay), "0", ClientService.DueDayRangeMessage)]
    [InlineData(nameof(ClientDataRequest.DueDay), "29", ClientService.DueDayRangeMessage)]
    public async Task Update_CampoInvalido_RecusaSemAlterarOCliente(string field, string? value, string message)
    {
        var created = await CreateClientAsync();
        var request = ValidUpdate();
        request.TradeName = "Nome Novo";
        SetField(request, field, value);

        await using (var context = CreateContext())
        {
            var ex = await Assert.ThrowsAsync<InvalidOperationException>(
                () => CreateService(context).UpdateAsync(created.Id, request));
            Assert.Equal(message, ex.Message);
        }

        await using var check = CreateContext();
        var client = await check.Clients.SingleAsync();
        Assert.Equal("Studio Alfa", client.TradeName);
        Assert.Equal(30, client.MaxStudents);
        Assert.Equal(149.90m, client.PlanAmount);
        Assert.Equal(10, client.DueDay);
        Assert.Null(client.UpdatedAt);
        Assert.False(await check.AuditLogs.AnyAsync(a => a.Operation == AuditOperations.Update));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Update_MantemHashTrocaObrigatoriaETokenVersionDoUsuario(bool mustChangePassword)
    {
        var created = await CreateClientAsync();

        User before;
        await using (var context = CreateContext())
        {
            var user = await context.Users.SingleAsync();
            user.MustChangePassword = mustChangePassword;
            user.TokenVersion = 3;
            await context.SaveChangesAsync();
            before = new User
            {
                Username = user.Username,
                PasswordHash = user.PasswordHash,
                MustChangePassword = user.MustChangePassword,
                TokenVersion = user.TokenVersion
            };
        }

        var request = ValidUpdate();
        request.TradeName = "Studio Alfa Pilates";
        request.Email = "contato@alfa.com.br";
        await using (var context = CreateContext())
        {
            await CreateService(context).UpdateAsync(created.Id, request);
        }

        await using var check = CreateContext();
        var after = await check.Users.SingleAsync();
        Assert.Equal(before.Username, after.Username);
        Assert.Equal(before.PasswordHash, after.PasswordHash);
        Assert.Equal(before.MustChangePassword, after.MustChangePassword);
        Assert.Equal(before.TokenVersion, after.TokenVersion);
        Assert.Equal(UserRole.Client, after.Role);
        Assert.Equal(created.Id, after.ClientId);
        Assert.Equal("Studio Alfa Pilates", (await check.Clients.SingleAsync()).TradeName);
    }

    [Fact]
    public async Task Update_PlanoNovo_MantemAFaturaExistenteEValeParaAProximaGeracao()
    {
        var created = await CreateClientAsync();

        var request = ValidUpdate();
        request.PlanAmount = 299m;
        request.DueDay = 20;
        await using (var context = CreateContext())
        {
            var updated = await CreateService(context).UpdateAsync(created.Id, request);
            var march = Assert.Single(updated.Invoices);
            Assert.Equal(149.90m, march.Amount);
        }

        // Um mês depois o Portal do ADM gera as mensalidades do mês corrente
        await using (var context = CreateContext())
        {
            var result = await CreateInvoiceService(context, AprilClock).EnsureCurrentMonthAsync();
            Assert.Equal((2026, 4, 1), (result.Year, result.Month, result.Created));
        }

        await using var check = CreateContext();
        var invoices = await check.ClientInvoices
            .Where(i => i.ClientId == created.Id)
            .OrderBy(i => i.Month)
            .ToListAsync();
        Assert.Equal(2, invoices.Count);

        // Março continua com o plano antigo
        Assert.Equal((2026, 3), (invoices[0].Year, invoices[0].Month));
        Assert.Equal(149.90m, invoices[0].Amount);
        Assert.Equal(new DateOnly(2026, 3, 10), invoices[0].DueDate);

        // Abril já usa o plano novo
        Assert.Equal((2026, 4), (invoices[1].Year, invoices[1].Month));
        Assert.Equal(299m, invoices[1].Amount);
        Assert.Equal(new DateOnly(2026, 4, 20), invoices[1].DueDate);
    }

    [Fact]
    public async Task Update_LimiteMenorQueAlunosAtivos_SalvaEMantemTodosAtivos()
    {
        var created = await CreateClientAsync();

        await using (var context = CreateContext())
        {
            for (var i = 1; i <= 3; i++)
            {
                var user = new User
                {
                    Username = $"aluno{i}",
                    PasswordHash = PasswordService.Hash("senhaaluno"),
                    Role = UserRole.Student,
                    ClientId = created.Id
                };
                var student = new Student
                {
                    ClientId = created.Id,
                    Name = $"Aluno {i}",
                    Email = $"aluno{i}@example.com",
                    MonthlyAmount = 100m,
                    UserId = user.Id,
                    User = user
                };
                user.StudentId = student.Id;
                context.Students.Add(student);
            }
            await context.SaveChangesAsync();
        }

        var request = ValidUpdate();
        request.MaxStudents = 1;
        await using (var context = CreateContext())
        {
            var updated = await CreateService(context).UpdateAsync(created.Id, request);
            Assert.Equal(1, updated.MaxStudents);
            Assert.Equal(3, updated.ActiveStudents);
        }

        await using var check = CreateContext();
        Assert.Equal(1, (await check.Clients.SingleAsync()).MaxStudents);
        var students = await check.Students.IgnoreQueryFilters().Where(s => s.ClientId == created.Id).ToListAsync();
        Assert.Equal(3, students.Count);
        Assert.All(students, s => Assert.True(s.IsActive));
    }

    // ---------- Auditoria (Requisitos 16.1 e 16.3) ----------

    [Fact]
    public async Task Auditoria_RegistraCadastroEdicaoDesativacaoReativacaoERedefinicaoSemSenha()
    {
        const string newTemporary = "novaprovisoria";
        var created = await CreateClientAsync();

        string firstHash;
        await using (var context = CreateContext())
        {
            firstHash = (await context.Users.SingleAsync()).PasswordHash;
        }

        var update = ValidUpdate();
        update.TradeName = "Studio Beta";
        update.MaxStudents = 40;
        await using (var context = CreateContext())
        {
            await CreateService(context).UpdateAsync(created.Id, update);
        }
        await using (var context = CreateContext())
        {
            await CreateService(context).DeactivateAsync(created.Id);
        }
        await using (var context = CreateContext())
        {
            await CreateService(context).ActivateAsync(created.Id);
        }
        await using (var context = CreateContext())
        {
            await CreateService(context).ResetPasswordAsync(created.Id, newTemporary);
        }

        await using var check = CreateContext();
        var user = await check.Users.SingleAsync();
        var logs = await check.AuditLogs.ToListAsync();

        // Todas as entradas têm o ADM como autor
        Assert.All(logs, log => Assert.Equal((AdminId, AdminUsername), (log.UserId, log.Username)));

        var create = Assert.Single(logs, l => l.Operation == AuditOperations.Create);
        Assert.Equal((nameof(Client), created.Id), (create.EntityName, create.EntityId));
        Assert.Null(create.PreviousValue);
        Assert.Equal("Studio Alfa", Json(create.NewValue).GetProperty("TradeName").GetString());
        Assert.Equal("studioalfa", Json(create.NewValue).GetProperty("Username").GetString());

        var edit = Assert.Single(logs, l => l.Operation == AuditOperations.Update);
        Assert.Equal((nameof(Client), created.Id), (edit.EntityName, edit.EntityId));
        Assert.Equal("Studio Alfa", Json(edit.PreviousValue).GetProperty("TradeName").GetString());
        Assert.Equal(30, Json(edit.PreviousValue).GetProperty("MaxStudents").GetInt32());
        Assert.Equal("Studio Beta", Json(edit.NewValue).GetProperty("TradeName").GetString());
        Assert.Equal(40, Json(edit.NewValue).GetProperty("MaxStudents").GetInt32());

        var deactivate = Assert.Single(logs, l => l.Operation == AuditOperations.Deactivate);
        Assert.Equal((nameof(Client), created.Id), (deactivate.EntityName, deactivate.EntityId));
        Assert.True(Json(deactivate.PreviousValue).GetProperty("IsActive").GetBoolean());
        Assert.False(Json(deactivate.NewValue).GetProperty("IsActive").GetBoolean());

        var activate = Assert.Single(logs, l => l.Operation == AuditOperations.Activate);
        Assert.Equal((nameof(Client), created.Id), (activate.EntityName, activate.EntityId));
        Assert.False(Json(activate.PreviousValue).GetProperty("IsActive").GetBoolean());
        Assert.True(Json(activate.NewValue).GetProperty("IsActive").GetBoolean());

        var reset = Assert.Single(logs, l => l.Operation == AuditOperations.ResetPassword);
        Assert.Equal((nameof(User), user.Id), (reset.EntityName, reset.EntityId));
        Assert.Equal(created.Id, Json(reset.NewValue).GetProperty("ClientId").GetGuid());

        // Nenhuma entrada guarda a senha provisória nem o hash (antigo ou novo)
        foreach (var log in logs)
        {
            var values = (log.PreviousValue ?? string.Empty) + "|" + (log.NewValue ?? string.Empty);
            Assert.DoesNotContain(TemporaryPassword, values);
            Assert.DoesNotContain(newTemporary, values);
            Assert.DoesNotContain(firstHash, values);
            Assert.DoesNotContain(user.PasswordHash, values);
            Assert.DoesNotContain("PasswordHash", values);
        }
    }

    private static JsonElement Json(string? value) => JsonDocument.Parse(value!).RootElement;
}
