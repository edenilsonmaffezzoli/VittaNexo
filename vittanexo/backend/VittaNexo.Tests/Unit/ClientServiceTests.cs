using Microsoft.EntityFrameworkCore;
using VittaNexo.Application.DTOs;
using VittaNexo.Application.Interfaces;
using VittaNexo.Application.Services;
using VittaNexo.Domain.Entities;
using VittaNexo.Infrastructure.Data;
using VittaNexo.Infrastructure.Repositories;

namespace VittaNexo.Tests.Unit;

/// <summary>
/// Gestão de Clientes pelo ADM (Requisitos 2, 3.1, 3.5, 8.2, 8.3, 11 e 16.1): caminhos principais.
/// Os casos de validação detalhados ficam na tarefa 4.10.
/// </summary>
public class ClientServiceTests
{
    // 15/03/2026 12:00 UTC = 09:00 em São Paulo: a Data_Atual é 15/03/2026
    private static readonly TimeProvider Clock = new FixedTimeProvider(new DateTimeOffset(2026, 3, 15, 12, 0, 0, TimeSpan.Zero));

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

    // Um contexto por serviço, como o escopo de uma requisição
    private static ClientService CreateService(VittaNexoDbContext context)
    {
        var audit = new AuditLogRepository(context);
        var invoices = new ClientInvoiceService(new ClientInvoiceRepository(context), audit, Clock, AdminId, AdminUsername);
        return new ClientService(
            new ClientRepository(context),
            new UserRepository(context),
            new StudentRepository(context),
            invoices,
            audit,
            Clock,
            AdminId,
            AdminUsername);
    }

    private static CreateClientRequest ValidCreate(string username = "studioalfa") => new()
    {
        TradeName = "Studio Alfa",
        ContactName = "Maria Souza",
        Email = "maria@alfa.com.br",
        Document = "12.345.678/0001-90",
        State = "sp",
        MaxStudents = 30,
        PlanAmount = 149.90m,
        DueDay = 10,
        Username = username,
        TemporaryPassword = TemporaryPassword
    };

    private async Task<ClientDetailDto> CreateClientAsync(CreateClientRequest? request = null)
    {
        await using var context = CreateContext();
        return await CreateService(context).CreateAsync(request ?? ValidCreate());
    }

    [Fact]
    public async Task Create_GravaClienteUsuarioComTrocaObrigatoriaEFaturaDoMes()
    {
        var created = await CreateClientAsync();

        Assert.Equal("Studio Alfa", created.TradeName);
        Assert.Equal("12345678000190", created.Document);
        Assert.Equal("SP", created.State);
        Assert.Equal("studioalfa", created.Username);
        Assert.True(created.IsActive);

        await using var context = CreateContext();
        var user = await context.Users.SingleAsync(u => u.Username == "studioalfa");
        Assert.Equal(UserRole.Client, user.Role);
        Assert.Equal(created.Id, user.ClientId);
        Assert.True(user.MustChangePassword);
        Assert.NotEqual(TemporaryPassword, user.PasswordHash);
        Assert.True(PasswordService.Verify(TemporaryPassword, user.PasswordHash));

        var invoice = Assert.Single(await context.ClientInvoices.Where(i => i.ClientId == created.Id).ToListAsync());
        Assert.Equal((2026, 3), (invoice.Year, invoice.Month));
        Assert.Equal(149.90m, invoice.Amount);
        Assert.Equal(new DateOnly(2026, 3, 10), invoice.DueDate);

        var audit = await context.AuditLogs.SingleAsync(a => a.EntityName == nameof(Client));
        Assert.Equal(AuditOperations.Create, audit.Operation);
        Assert.Equal(AdminId, audit.UserId);
        Assert.DoesNotContain(TemporaryPassword, audit.NewValue);
        Assert.DoesNotContain(user.PasswordHash, audit.NewValue);
    }

    [Fact]
    public async Task Create_UsuarioJaExistente_Recusa()
    {
        await CreateClientAsync();

        await using var context = CreateContext();
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => CreateService(context).CreateAsync(ValidCreate()));
        Assert.Equal("Nome de usuário já está em uso", ex.Message);
    }

    [Fact]
    public async Task Create_SemNomeFantasia_Recusa()
    {
        var request = ValidCreate();
        request.TradeName = "  ";

        await using var context = CreateContext();
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => CreateService(context).CreateAsync(request));
        Assert.Equal("Informe o nome fantasia", ex.Message);
        Assert.False(await context.Clients.AnyAsync());
    }

    [Fact]
    public async Task Update_AlteraDadosSemMexerNoUsuarioNemNasFaturasExistentes()
    {
        var created = await CreateClientAsync();

        string hashBefore;
        int tokenVersionBefore;
        await using (var context = CreateContext())
        {
            var user = await context.Users.SingleAsync(u => u.ClientId == created.Id);
            hashBefore = user.PasswordHash;
            tokenVersionBefore = user.TokenVersion;
        }

        await using (var context = CreateContext())
        {
            var updated = await CreateService(context).UpdateAsync(created.Id, new UpdateClientRequest
            {
                TradeName = "Studio Alfa Pilates",
                ContactName = "Maria Souza",
                Email = "contato@alfa.com.br",
                MaxStudents = 1,
                PlanAmount = 299m,
                DueDay = 20
            });

            Assert.Equal("Studio Alfa Pilates", updated.TradeName);
            Assert.Equal(1, updated.MaxStudents);
            Assert.Null(updated.Document);
            Assert.Equal("studioalfa", updated.Username);
        }

        await using (var context = CreateContext())
        {
            var user = await context.Users.SingleAsync(u => u.ClientId == created.Id);
            Assert.Equal(hashBefore, user.PasswordHash);
            Assert.Equal(tokenVersionBefore, user.TokenVersion);

            // Plano novo só nas faturas futuras
            var invoice = await context.ClientInvoices.SingleAsync(i => i.ClientId == created.Id);
            Assert.Equal(149.90m, invoice.Amount);
            Assert.Equal(new DateOnly(2026, 3, 10), invoice.DueDate);

            var audit = await context.AuditLogs.SingleAsync(a => a.Operation == AuditOperations.Update);
            Assert.Contains("Studio Alfa", audit.PreviousValue);
            Assert.Contains("Studio Alfa Pilates", audit.NewValue);
        }
    }

    [Fact]
    public async Task Update_ClienteInexistente_LancaNaoEncontrado()
    {
        await using var context = CreateContext();
        var ex = await Assert.ThrowsAsync<KeyNotFoundException>(
            () => CreateService(context).UpdateAsync(Guid.NewGuid(), new UpdateClientRequest()));
        Assert.Equal("Cliente não encontrado", ex.Message);
    }

    [Fact]
    public async Task DesativarEReativar_AlternaSituacaoAuditaEGeraFaturaQueFalta()
    {
        var created = await CreateClientAsync();

        await using (var context = CreateContext())
        {
            var deactivated = await CreateService(context).DeactivateAsync(created.Id);
            Assert.False(deactivated.IsActive);

            // Fatura do mês removida para conferir que a reativação a gera de novo
            context.ClientInvoices.RemoveRange(context.ClientInvoices.Where(i => i.ClientId == created.Id));
            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext())
        {
            var activated = await CreateService(context).ActivateAsync(created.Id);
            Assert.True(activated.IsActive);
            var invoice = Assert.Single(activated.Invoices);
            Assert.Equal((2026, 3), (invoice.Year, invoice.Month));
        }

        await using (var context = CreateContext())
        {
            var operations = await context.AuditLogs
                .Where(a => a.EntityName == nameof(Client))
                .Select(a => a.Operation)
                .ToListAsync();
            Assert.Contains(AuditOperations.Deactivate, operations);
            Assert.Contains(AuditOperations.Activate, operations);
        }
    }

    [Fact]
    public async Task ResetPassword_LigaTrocaObrigatoriaInvalidaTokensEAuditaSemSenha()
    {
        var created = await CreateClientAsync();
        const string newTemporary = "outraprovisoria";

        int tokenVersionBefore;
        await using (var context = CreateContext())
        {
            var user = await context.Users.SingleAsync(u => u.ClientId == created.Id);
            // Simula um Cliente que já trocou a senha
            user.MustChangePassword = false;
            await context.SaveChangesAsync();
            tokenVersionBefore = user.TokenVersion;
        }

        await using (var context = CreateContext())
        {
            await CreateService(context).ResetPasswordAsync(created.Id, newTemporary);
        }

        await using (var context = CreateContext())
        {
            var user = await context.Users.SingleAsync(u => u.ClientId == created.Id);
            Assert.True(user.MustChangePassword);
            Assert.Equal(tokenVersionBefore + 1, user.TokenVersion);
            Assert.True(PasswordService.Verify(newTemporary, user.PasswordHash));

            var audit = await context.AuditLogs.SingleAsync(a => a.Operation == AuditOperations.ResetPassword);
            Assert.Equal(user.Id, audit.EntityId);
            Assert.DoesNotContain(newTemporary, audit.NewValue);
            Assert.DoesNotContain(user.PasswordHash, audit.NewValue);
        }
    }

    [Fact]
    public async Task ResetPassword_SenhaProvisoriaCurta_Recusa()
    {
        var created = await CreateClientAsync();

        await using var context = CreateContext();
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => CreateService(context).ResetPasswordAsync(created.Id, "12345"));
        Assert.Equal(PasswordService.TemporaryLengthMessage, ex.Message);
    }

    [Fact]
    public async Task GetList_BuscaSemDiferenciarMaiusculasEFiltraPorSituacaoEAtivo()
    {
        var alfa = await CreateClientAsync();
        var beta = ValidCreate("betafit");
        beta.TradeName = "Beta Fit";
        beta.Email = "beta@fit.com";
        beta.DueDay = 28; // vence em 28/03: Em aberto em 15/03
        var betaDto = await CreateClientAsync(beta);

        await using (var context = CreateContext())
        {
            await CreateService(context).DeactivateAsync(betaDto.Id);
        }

        await using (var context = CreateContext())
        {
            var service = CreateService(context);

            var byUsername = await service.GetListAsync("BETAFIT", null, null);
            Assert.Equal(betaDto.Id, Assert.Single(byUsername).Id);

            var all = await service.GetListAsync(null, null, null);
            Assert.Equal(2, all.Count);

            // Alfa vence em 10/03 e está sem pagamento: Atrasado
            var overdue = Assert.Single(await service.GetListAsync(null, "atrasado", null));
            Assert.Equal(alfa.Id, overdue.Id);
            Assert.Equal(149.90m, overdue.OverdueAmount);
            Assert.Equal("studioalfa", overdue.Username);

            var inactive = Assert.Single(await service.GetListAsync(null, null, false));
            Assert.Equal(betaDto.Id, inactive.Id);
            Assert.Equal("EmAberto", inactive.Situation);

            var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => service.GetListAsync(null, "2", null));
            Assert.Equal("Situação financeira inválida", ex.Message);
        }
    }

    [Fact]
    public async Task GetDetail_ClienteInexistente_LancaNaoEncontrado()
    {
        await using var context = CreateContext();
        await Assert.ThrowsAsync<KeyNotFoundException>(() => CreateService(context).GetDetailAsync(Guid.NewGuid()));
    }
}
