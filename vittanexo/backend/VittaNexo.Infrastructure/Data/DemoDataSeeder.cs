using Microsoft.EntityFrameworkCore;
using VittaNexo.Application.Services;
using VittaNexo.Domain.Entities;
using VittaNexo.Infrastructure.Data.Migrations;

namespace VittaNexo.Infrastructure.Data;

/// <summary>
/// Dados de demonstração: Studio Demo com a Atividade "Pilates", ADM (usuarioadm), Cliente
/// (clientedemo) e Aluno (usuarioteste) matriculado no "Pilates", com a mensalidade do aluno e a
/// fatura da plataforma do mês atual.
/// Idempotente: só cria o que falta e nunca troca senhas nem perfis de usuários existentes.
/// </summary>
public static class DemoDataSeeder
{
    /// <summary>Id fixo do Studio Demo, o mesmo usado pela migração AddClients.</summary>
    public static readonly Guid StudioDemoClientId = Guid.Parse(AddClients.StudioDemoId);

    public const string AdminUsername = "usuarioadm";
    public const string AdminPassword = "senhaadm";
    public const string ClientUsername = "clientedemo";
    public const string ClientPassword = "senhacliente";
    public const string StudentUsername = "usuarioteste";
    public const string StudentPassword = "senhateste";

    /// <summary>Atividade criada pela migração AddActivities para cada Cliente existente.</summary>
    public const string PilatesActivityName = "Pilates";

    /// <summary>Aulas por semana da Matrícula do usuarioteste no "Pilates".</summary>
    public const int DemoWeeklyFrequency = 2;

    /// <summary>
    /// Executa o seed. O contexto deve estar sem Cliente no token: as tabelas do estúdio são lidas
    /// com IgnoreQueryFilters() e os registros novos recebem o ClientId do Studio Demo explicitamente.
    /// </summary>
    public static async Task SeedAsync(
        VittaNexoDbContext context, TimeProvider timeProvider, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(timeProvider);

        var today = BillingRules.Today(timeProvider);

        var studio = await EnsureStudioDemoAsync(context, cancellationToken);
        await EnsureUsersAsync(context, cancellationToken);

        var pilates = await EnsurePilatesAsync(context, cancellationToken);

        var studentUser = await context.Users.FirstAsync(u => u.Username == StudentUsername, cancellationToken);
        await EnsureDemoStudentAsync(context, studentUser, today, cancellationToken);
        await EnsureDemoEnrollmentAsync(context, studentUser, pilates, cancellationToken);
        await EnsureCurrentInvoiceAsync(context, studio, today, cancellationToken);
    }

    /// <summary>
    /// Garante a Atividade "Pilates" do Studio Demo (Requisito 12.6). Procura pelo nome sem diferenciar
    /// maiúsculas, dando preferência a uma ativa. Uma Atividade existente é usada como está.
    /// </summary>
    private static async Task<Activity> EnsurePilatesAsync(VittaNexoDbContext context, CancellationToken ct)
    {
        var normalizedName = PilatesActivityName.ToLowerInvariant();
        var pilates = await context.Activities.IgnoreQueryFilters()
            .Where(a => a.ClientId == StudioDemoClientId && a.Name.Trim().ToLower() == normalizedName)
            .OrderByDescending(a => a.IsActive)
            .ThenBy(a => a.CreatedAt)
            .FirstOrDefaultAsync(ct);
        if (pilates != null)
            return pilates;

        // Mesmos valores da migração AddActivities: 60 minutos, sem Responsável_Padrão
        pilates = new Activity
        {
            ClientId = StudioDemoClientId,
            Name = PilatesActivityName,
            DefaultDurationMinutes = 60,
            DefaultCapacity = 1,
            IsActive = true
        };
        context.Activities.Add(pilates);
        await context.SaveChangesAsync(ct);
        return pilates;
    }

    /// <summary>
    /// Matrícula do usuarioteste no "Pilates" com 2 aulas por semana (Requisito 12.6).
    /// Uma Matrícula existente nessa Atividade não é alterada.
    /// </summary>
    private static async Task EnsureDemoEnrollmentAsync(
        VittaNexoDbContext context, User studentUser, Activity pilates, CancellationToken ct)
    {
        if (studentUser.StudentId is not { } studentId)
            return;

        // Só matricula o aluno do Studio Demo: a Matrícula precisa ser do mesmo Cliente da Atividade
        var belongsToStudio = await context.Students.IgnoreQueryFilters()
            .AnyAsync(s => s.Id == studentId && s.ClientId == pilates.ClientId, ct);
        if (!belongsToStudio)
            return;

        var enrolled = await context.StudentActivities.IgnoreQueryFilters()
            .AnyAsync(e => e.StudentId == studentId && e.ActivityId == pilates.Id, ct);
        if (enrolled)
            return;

        context.StudentActivities.Add(new StudentActivity
        {
            ClientId = pilates.ClientId,
            StudentId = studentId,
            ActivityId = pilates.Id,
            WeeklyFrequency = DemoWeeklyFrequency
        });
        await context.SaveChangesAsync(ct);
    }

    private static async Task<Client> EnsureStudioDemoAsync(VittaNexoDbContext context, CancellationToken ct)
    {
        var studio = await context.Clients.FirstOrDefaultAsync(c => c.Id == StudioDemoClientId, ct);
        if (studio != null)
            return studio;

        // Mesmos valores que a migração usa quando já existem dados
        studio = new Client
        {
            Id = StudioDemoClientId,
            TradeName = "Studio Demo",
            ContactName = "Demonstração",
            Email = "demo@vittanexo.local",
            MaxStudents = 50,
            PlanAmount = 0m,
            DueDay = 10,
            IsActive = true
        };
        context.Clients.Add(studio);
        await context.SaveChangesAsync(ct);
        return studio;
    }

    private static async Task EnsureUsersAsync(VittaNexoDbContext context, CancellationToken ct)
    {
        // ADM: perfil Admin e sem Cliente. Um usuarioadm existente não é alterado (Requisito 15.3)
        if (!await context.Users.AnyAsync(u => u.Username == AdminUsername, ct))
        {
            context.Users.Add(new User
            {
                Username = AdminUsername,
                PasswordHash = AuthService.HashPassword(AdminPassword),
                Role = UserRole.Admin
            });
        }

        // Cliente de demonstração, sem troca obrigatória para facilitar a demonstração (Requisito 15.4)
        var clientUser = await context.Users.FirstOrDefaultAsync(u => u.Username == ClientUsername, ct);
        if (clientUser == null)
        {
            context.Users.Add(new User
            {
                Username = ClientUsername,
                PasswordHash = AuthService.HashPassword(ClientPassword),
                Role = UserRole.Client,
                ClientId = StudioDemoClientId,
                MustChangePassword = false
            });
        }
        else if (clientUser.ClientId == null)
        {
            clientUser.ClientId = StudioDemoClientId;
        }

        // Aluno de demonstração, vinculado ao Studio Demo
        var studentUser = await context.Users.FirstOrDefaultAsync(u => u.Username == StudentUsername, ct);
        if (studentUser == null)
        {
            context.Users.Add(new User
            {
                Username = StudentUsername,
                PasswordHash = AuthService.HashPassword(StudentPassword),
                Role = UserRole.Student,
                ClientId = StudioDemoClientId
            });
        }
        else if (studentUser.ClientId == null)
        {
            studentUser.ClientId = StudioDemoClientId;
        }

        await context.SaveChangesAsync(ct);
    }

    /// <summary>Cria o aluno do usuarioteste e a mensalidade do mês atual, se o vínculo ainda não existe.</summary>
    private static async Task EnsureDemoStudentAsync(
        VittaNexoDbContext context, User studentUser, DateOnly today, CancellationToken ct)
    {
        if (studentUser.StudentId != null)
            return;

        // Aluno já criado para este usuário, mas sem o vínculo de volta no User
        var existing = await context.Students.IgnoreQueryFilters()
            .FirstOrDefaultAsync(s => s.UserId == studentUser.Id, ct);
        if (existing != null)
        {
            studentUser.StudentId = existing.Id;
            await context.SaveChangesAsync(ct);
            return;
        }

        var student = new Student
        {
            ClientId = StudioDemoClientId,
            Name = "Aluno de Demonstração",
            Email = "aluno.demo@vittanexo.local",
            MonthlyAmount = 300m,
            DueDay = 10,
            UserId = studentUser.Id
        };
        context.Students.Add(student);
        studentUser.StudentId = student.Id;

        var dueDate = new DateTime(today.Year, today.Month, student.DueDay, 0, 0, 0, DateTimeKind.Utc);
        context.MonthlyPayments.Add(new MonthlyPayment
        {
            ClientId = StudioDemoClientId,
            StudentId = student.Id,
            Year = today.Year,
            Month = today.Month,
            Amount = student.MonthlyAmount,
            DueDay = student.DueDay,
            DueDate = dueDate,
            Status = DateOnly.FromDateTime(dueDate) < today ? PaymentStatus.Overdue : PaymentStatus.Pending
        });

        await context.SaveChangesAsync(ct);
    }

    /// <summary>Fatura da plataforma do mês atual para o Studio Demo, com o plano vigente.</summary>
    private static async Task EnsureCurrentInvoiceAsync(
        VittaNexoDbContext context, Client studio, DateOnly today, CancellationToken ct)
    {
        // Mensalidades da plataforma só para Clientes ativos (Requisito 3.6)
        if (!studio.IsActive)
            return;

        var exists = await context.ClientInvoices.AnyAsync(
            i => i.ClientId == studio.Id && i.Year == today.Year && i.Month == today.Month, ct);
        if (exists)
            return;

        context.ClientInvoices.Add(new ClientInvoice
        {
            ClientId = studio.Id,
            Year = today.Year,
            Month = today.Month,
            Amount = studio.PlanAmount,
            DueDate = BillingRules.DueDate(today.Year, today.Month, studio.DueDay)
        });
        await context.SaveChangesAsync(ct);
    }
}
