using Microsoft.EntityFrameworkCore;
using VittaNexo.Application.DTOs;
using VittaNexo.Application.Interfaces;
using VittaNexo.Application.Services;
using VittaNexo.Domain.Entities;
using VittaNexo.Infrastructure.Data;
using VittaNexo.Infrastructure.Repositories;

namespace VittaNexo.Tests.Unit;

/// <summary>
/// Gravação das Matrículas pelo StudentService com os repositórios reais sobre o EF Core InMemory:
/// cadastro junto com o Aluno, substituição da lista e isolamento por Cliente.
/// </summary>
public class StudentEnrollmentPersistenceTests
{
    private readonly string _databaseName = Guid.NewGuid().ToString();
    private readonly Guid _clientId = Guid.NewGuid();
    private readonly Guid _otherClientId = Guid.NewGuid();

    private VittaNexoDbContext CreateContext(Guid? clientId)
    {
        var options = new DbContextOptionsBuilder<VittaNexoDbContext>()
            .UseInMemoryDatabase(_databaseName)
            .Options;
        return new VittaNexoDbContext(options, new FixedTenantContext(clientId));
    }

    private static Client NewClient(Guid id) => new()
    {
        Id = id,
        TradeName = $"Estúdio {id:N}",
        ContactName = "Responsável",
        Email = $"{id:N}@teste.local",
        MaxStudents = 50,
        PlanAmount = 100m,
        DueDay = 10
    };

    private static Activity NewActivity(Guid clientId, string name, bool isActive = true) => new()
    {
        ClientId = clientId,
        Name = name,
        DefaultCapacity = 5,
        IsActive = isActive
    };

    private StudentService NewService(VittaNexoDbContext context) => new(
        new StudentRepository(context),
        new UserRepository(context),
        new MonthlyPaymentRepository(context),
        new SchedulingRepository(context),
        new AuditLogRepository(context),
        new ClientRepository(context),
        new FixedTenantContext(_clientId),
        Guid.NewGuid(),
        "clientedemo");

    /// <summary>Grava sem Cliente no token, com o ClientId explícito (como no seed).</summary>
    private async Task<(Activity Pilates, Activity Massagem, Activity Yoga, Activity Foreign)> SeedAsync()
    {
        await using var context = CreateContext(null);
        context.Clients.Add(NewClient(_clientId));
        context.Clients.Add(NewClient(_otherClientId));
        var pilates = NewActivity(_clientId, "Pilates");
        var massagem = NewActivity(_clientId, "Massagem");
        var yoga = NewActivity(_clientId, "Yoga", isActive: false);
        var foreign = NewActivity(_otherClientId, "Pilates");
        context.Activities.AddRange(pilates, massagem, yoga, foreign);
        await context.SaveChangesAsync();
        return (pilates, massagem, yoga, foreign);
    }

    private async Task<List<(Guid ActivityId, int WeeklyFrequency, Guid ClientId)>> EnrollmentsInDbAsync(Guid studentId)
    {
        await using var context = CreateContext(null);
        var rows = await context.StudentActivities.IgnoreQueryFilters()
            .Where(e => e.StudentId == studentId)
            .ToListAsync();
        return rows.Select(e => (e.ActivityId, e.WeeklyFrequency, e.ClientId)).OrderBy(e => e.ActivityId).ToList();
    }

    [Fact]
    public async Task CreateThenReplace_PersistsEnrollments_KeepsInactiveExisting_AndIgnoresOtherClient()
    {
        var (pilates, massagem, yoga, foreign) = await SeedAsync();

        // Cadastro com Pilates 2x
        StudentDto created;
        await using (var context = CreateContext(_clientId))
        {
            created = await NewService(context).CreateAsync(new CreateStudentRequest
            {
                Name = "Aluna",
                Email = "aluna@teste.local",
                MonthlyAmount = 150m,
                Username = $"aluna-{Guid.NewGuid():N}",
                Password = "provisoria",
                Enrollments = new() { new() { ActivityId = pilates.Id, WeeklyFrequency = 2 } }
            });
        }

        Assert.Equal(
            new[] { (pilates.Id, 2, _clientId) },
            await EnrollmentsInDbAsync(created.Id));

        // Yoga fica inativa depois de o Aluno estar matriculado nela
        await using (var context = CreateContext(null))
        {
            context.StudentActivities.Add(new StudentActivity
            {
                ClientId = _clientId,
                StudentId = created.Id,
                ActivityId = yoga.Id,
                WeeklyFrequency = 1
            });
            await context.SaveChangesAsync();
        }

        // Atividade de outro Cliente é recusada e nada muda
        await using (var context = CreateContext(_clientId))
        {
            var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => NewService(context).UpdateAsync(
                created.Id,
                new UpdateStudentRequest
                {
                    Name = "Aluna", Email = "aluna@teste.local", DueDay = 10, IsActive = true,
                    Enrollments = new() { new() { ActivityId = foreign.Id, WeeklyFrequency = 1 } }
                }));
            Assert.Equal("Escolha uma atividade ativa", ex.Message);
        }
        Assert.Equal(2, (await EnrollmentsInDbAsync(created.Id)).Count);

        // Substituição: sai Pilates, entra Massagem 3x, Yoga (inativa, já existente) fica com 2x
        StudentDto updated;
        await using (var context = CreateContext(_clientId))
        {
            updated = await NewService(context).UpdateAsync(created.Id, new UpdateStudentRequest
            {
                Name = "Aluna", Email = "aluna@teste.local", DueDay = 10, IsActive = true,
                Enrollments = new()
                {
                    new() { ActivityId = massagem.Id, WeeklyFrequency = 3 },
                    new() { ActivityId = yoga.Id, WeeklyFrequency = 2 }
                }
            });
        }

        Assert.Equal(
            new[] { (massagem.Id, 3, _clientId), (yoga.Id, 2, _clientId) }.OrderBy(e => e.Item1),
            await EnrollmentsInDbAsync(created.Id));
        Assert.Equal(3, updated.WeeklyFrequency); // Yoga inativa fica fora da soma
        Assert.Equal(new[] { "Massagem", "Yoga" }, updated.Enrollments.Select(e => e.ActivityName));

        await using (var context = CreateContext(null))
        {
            var operations = await context.AuditLogs
                .Where(l => l.EntityId == created.Id && l.Operation == AuditOperations.UpdateEnrollments)
                .CountAsync();
            Assert.Equal(2, operations); // cadastro e substituição; a recusa não audita
        }
    }
}
