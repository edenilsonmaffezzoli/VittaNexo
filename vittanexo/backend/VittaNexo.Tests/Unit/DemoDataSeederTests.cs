using Microsoft.EntityFrameworkCore;
using VittaNexo.Application.Interfaces;
using VittaNexo.Application.Services;
using VittaNexo.Domain.Entities;
using VittaNexo.Infrastructure.Data;

namespace VittaNexo.Tests.Unit;

/// <summary>
/// Seed de demonstração (Requisitos 15.3 e 15.4; studio-activities 12.6): Studio Demo, "Pilates",
/// usuarioadm, clientedemo, usuarioteste com a Matrícula e fatura do mês, sem duplicar nada quando
/// roda de novo.
/// </summary>
public class DemoDataSeederTests
{
    // 31/01/2026 02:00 UTC = 30/01/2026 23:00 em São Paulo: o mês continua janeiro
    private static readonly TimeProvider Clock = new FixedTimeProvider(new DateTimeOffset(2026, 1, 31, 2, 0, 0, TimeSpan.Zero));

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }

    private readonly string _databaseName = Guid.NewGuid().ToString();

    private VittaNexoDbContext CreateContext(Guid? clientId = null)
    {
        var options = new DbContextOptionsBuilder<VittaNexoDbContext>()
            .UseInMemoryDatabase(_databaseName)
            .Options;
        return new VittaNexoDbContext(options, new FixedTenantContext(clientId));
    }

    private async Task SeedAsync()
    {
        await using var context = CreateContext();
        await DemoDataSeeder.SeedAsync(context, Clock);
    }

    [Fact]
    public async Task BancoVazio_CriaStudioDemoUsuariosAlunoEFaturaDoMes()
    {
        await SeedAsync();

        await using var context = CreateContext();
        var studio = await context.Clients.SingleAsync();
        Assert.Equal(DemoDataSeeder.StudioDemoClientId, studio.Id);
        Assert.Equal("Studio Demo", studio.TradeName);
        Assert.True(studio.IsActive);

        var admin = await context.Users.SingleAsync(u => u.Username == "usuarioadm");
        Assert.Equal(UserRole.Admin, admin.Role);
        Assert.Null(admin.ClientId);

        var client = await context.Users.SingleAsync(u => u.Username == "clientedemo");
        Assert.Equal(UserRole.Client, client.Role);
        Assert.Equal(studio.Id, client.ClientId);
        Assert.False(client.MustChangePassword);
        Assert.True(PasswordService.Verify("senhacliente", client.PasswordHash));

        var studentUser = await context.Users.SingleAsync(u => u.Username == "usuarioteste");
        Assert.Equal(UserRole.Student, studentUser.Role);
        Assert.Equal(studio.Id, studentUser.ClientId);

        var student = await context.Students.IgnoreQueryFilters().SingleAsync();
        Assert.Equal(studentUser.StudentId, student.Id);
        Assert.Equal(studio.Id, student.ClientId);

        var payment = await context.MonthlyPayments.IgnoreQueryFilters().SingleAsync();
        Assert.Equal(studio.Id, payment.ClientId);
        Assert.Equal((2026, 1), (payment.Year, payment.Month));

        var invoice = await context.ClientInvoices.SingleAsync();
        Assert.Equal(studio.Id, invoice.ClientId);
        Assert.Equal((2026, 1), (invoice.Year, invoice.Month));
        Assert.Equal(new DateOnly(2026, 1, studio.DueDay), invoice.DueDate);
        Assert.Equal(studio.PlanAmount, invoice.Amount);

        // Atividade "Pilates" do Studio Demo e Matrícula do usuarioteste com 2 aulas (Requisito 12.6)
        var pilates = await context.Activities.IgnoreQueryFilters().SingleAsync();
        Assert.Equal(studio.Id, pilates.ClientId);
        Assert.Equal("Pilates", pilates.Name);
        Assert.True(pilates.IsActive);
        Assert.Equal(60, pilates.DefaultDurationMinutes);
        Assert.Equal(1, pilates.DefaultCapacity);
        Assert.Null(pilates.DefaultProfessionalId);

        var enrollment = await context.StudentActivities.IgnoreQueryFilters().SingleAsync();
        Assert.Equal(studio.Id, enrollment.ClientId);
        Assert.Equal(student.Id, enrollment.StudentId);
        Assert.Equal(pilates.Id, enrollment.ActivityId);
        Assert.Equal(2, enrollment.WeeklyFrequency);

        // O aluno aparece para o Cliente do token Studio Demo
        await using var tenantContext = CreateContext(studio.Id);
        Assert.Equal(1, await tenantContext.Students.CountAsync());
    }

    [Fact]
    public async Task RodarDuasVezes_NaoDuplicaNada()
    {
        await SeedAsync();
        await SeedAsync();

        await using var context = CreateContext();
        Assert.Equal(1, await context.Clients.CountAsync());
        Assert.Equal(3, await context.Users.CountAsync());
        Assert.Equal(1, await context.Students.IgnoreQueryFilters().CountAsync());
        Assert.Equal(1, await context.MonthlyPayments.IgnoreQueryFilters().CountAsync());
        Assert.Equal(1, await context.ClientInvoices.CountAsync());
        Assert.Equal(1, await context.Activities.IgnoreQueryFilters().CountAsync());
        Assert.Equal(1, await context.StudentActivities.IgnoreQueryFilters().CountAsync());
    }

    [Fact]
    public async Task BancoMigrado_UsaOPilatesExistenteEMantemAMatricula()
    {
        // Banco migrado: o "Pilates" (com outro nome em caixa) e a Matrícula já existem
        await SeedAsync();
        Guid pilatesId;
        await using (var context = CreateContext())
        {
            var pilates = await context.Activities.IgnoreQueryFilters().SingleAsync();
            pilates.Name = "PILATES";
            pilates.DefaultCapacity = 4;
            pilatesId = pilates.Id;
            var enrollment = await context.StudentActivities.IgnoreQueryFilters().SingleAsync();
            enrollment.WeeklyFrequency = 5;
            await context.SaveChangesAsync();
        }

        await SeedAsync();

        await using var check = CreateContext();
        var activity = await check.Activities.IgnoreQueryFilters().SingleAsync();
        Assert.Equal(pilatesId, activity.Id);
        Assert.Equal(4, activity.DefaultCapacity);
        var kept = await check.StudentActivities.IgnoreQueryFilters().SingleAsync();
        Assert.Equal(pilatesId, kept.ActivityId);
        Assert.Equal(5, kept.WeeklyFrequency);
    }

    [Fact]
    public async Task AlunoSemMatricula_GanhaAMatriculaNoPilates()
    {
        // Aluno do usuarioteste já existe, mas sem Matrícula (por exemplo, removida pelo Cliente)
        await SeedAsync();
        await using (var context = CreateContext())
        {
            context.StudentActivities.RemoveRange(await context.StudentActivities.IgnoreQueryFilters().ToListAsync());
            await context.SaveChangesAsync();
        }

        await SeedAsync();

        await using var check = CreateContext();
        var enrollment = await check.StudentActivities.IgnoreQueryFilters().SingleAsync();
        var pilates = await check.Activities.IgnoreQueryFilters().SingleAsync();
        Assert.Equal(pilates.Id, enrollment.ActivityId);
        Assert.Equal(2, enrollment.WeeklyFrequency);
    }

    [Fact]
    public async Task UsuariosExistentes_MantemSenhaEPerfilEGanhamOStudioDemo()
    {
        // Banco migrado: usuarioadm e usuarioteste já existem, com o aluno ainda sem vínculo no User
        string adminHash = AuthService.HashPassword("outrasenha");
        await using (var context = CreateContext())
        {
            context.Users.Add(new User { Username = "usuarioadm", PasswordHash = adminHash, Role = UserRole.Admin });
            context.Users.Add(new User { Username = "usuarioteste", PasswordHash = "hash", Role = UserRole.Student });
            await context.SaveChangesAsync();
        }

        await SeedAsync();

        await using var check = CreateContext();
        var admin = await check.Users.SingleAsync(u => u.Username == "usuarioadm");
        Assert.Equal(UserRole.Admin, admin.Role);
        Assert.Null(admin.ClientId);
        Assert.Equal(adminHash, admin.PasswordHash);

        var studentUser = await check.Users.SingleAsync(u => u.Username == "usuarioteste");
        Assert.Equal("hash", studentUser.PasswordHash);
        Assert.Equal(DemoDataSeeder.StudioDemoClientId, studentUser.ClientId);
        Assert.NotNull(studentUser.StudentId);
    }
}
