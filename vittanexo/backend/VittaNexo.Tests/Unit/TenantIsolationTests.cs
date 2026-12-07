using Microsoft.EntityFrameworkCore;
using VittaNexo.Application.Interfaces;
using VittaNexo.Domain.Entities;
using VittaNexo.Infrastructure.Data;
using VittaNexo.Infrastructure.Repositories;

namespace VittaNexo.Tests.Unit;

/// <summary>
/// Filtros globais por Cliente e regras de gravação do VittaNexoDbContext (EF Core InMemory).
/// </summary>
public class TenantIsolationTests
{
    private static readonly Guid ClientA = Guid.NewGuid();
    private static readonly Guid ClientB = Guid.NewGuid();

    private readonly string _databaseName = Guid.NewGuid().ToString();

    private VittaNexoDbContext CreateContext(Guid? clientId)
    {
        var options = new DbContextOptionsBuilder<VittaNexoDbContext>()
            .UseInMemoryDatabase(_databaseName)
            .Options;
        return new VittaNexoDbContext(options, new FixedTenantContext(clientId));
    }

    private static Student NewStudent(Guid clientId, string name, bool isActive = true) => new()
    {
        ClientId = clientId,
        Name = name,
        Email = $"{name}@teste.local",
        UserId = Guid.NewGuid(),
        IsActive = isActive
    };

    private async Task SeedTwoClientsAsync()
    {
        // Sem Cliente no token, o ClientId explícito é aceito (como no seed)
        await using var context = CreateContext(null);
        context.Students.AddRange(
            NewStudent(ClientA, "a1"),
            NewStudent(ClientA, "a2"),
            NewStudent(ClientA, "a3", isActive: false),
            NewStudent(ClientB, "b1"));
        await context.SaveChangesAsync();
    }

    [Fact]
    public async Task Consultas_RetornamSoOsRegistrosDoClienteDoToken()
    {
        await SeedTwoClientsAsync();

        await using var contextA = CreateContext(ClientA);
        var names = await contextA.Students.Select(s => s.Name).OrderBy(n => n).ToListAsync();

        Assert.Equal(new[] { "a1", "a2", "a3" }, names);
    }

    [Fact]
    public async Task BuscaPorId_DeRegistroDeOutroCliente_RetornaNulo()
    {
        await SeedTwoClientsAsync();
        Guid idB;
        await using (var contextB = CreateContext(ClientB))
            idB = (await contextB.Students.SingleAsync()).Id;

        await using var contextA = CreateContext(ClientA);
        var repository = new StudentRepository(contextA);

        Assert.Null(await repository.GetByIdAsync(idB));
        Assert.False(await repository.ExistsAsync(idB));
    }

    [Fact]
    public async Task SemClienteNoToken_ConsultasNaoRetornamNada()
    {
        await SeedTwoClientsAsync();

        await using var context = CreateContext(null);

        Assert.Empty(await context.Students.ToListAsync());
    }

    [Fact]
    public async Task RegistroNovoSemClientId_RecebeOClienteDoToken()
    {
        await using (var contextA = CreateContext(ClientA))
        {
            contextA.TimeBlocks.Add(new TimeBlock { Reason = "Feriado" });
            await contextA.SaveChangesAsync();
        }

        await using var check = CreateContext(null);
        var block = await check.TimeBlocks.IgnoreQueryFilters().SingleAsync();
        Assert.Equal(ClientA, block.ClientId);
    }

    [Fact]
    public async Task RegistroNovoDeOutroCliente_ERecusado()
    {
        await using var contextA = CreateContext(ClientA);
        contextA.Students.Add(NewStudent(ClientB, "intruso"));

        await Assert.ThrowsAsync<InvalidOperationException>(() => contextA.SaveChangesAsync());
    }

    [Fact]
    public async Task RegistroNovoSemClienteNoTokenESemClientId_ERecusado()
    {
        await using var context = CreateContext(null);
        context.Students.Add(NewStudent(Guid.Empty, "sem-cliente"));

        await Assert.ThrowsAsync<InvalidOperationException>(() => context.SaveChangesAsync());
    }

    [Fact]
    public async Task TrocarOClienteDeUmRegistroExistente_ERecusado()
    {
        await SeedTwoClientsAsync();

        await using var contextA = CreateContext(ClientA);
        var student = await contextA.Students.FirstAsync();
        student.ClientId = ClientB;

        await Assert.ThrowsAsync<InvalidOperationException>(() => contextA.SaveChangesAsync());
    }

    [Fact]
    public async Task AtualizarRegistroDeOutroClienteDesanexado_ERecusado()
    {
        await SeedTwoClientsAsync();
        Student studentB;
        await using (var contextB = CreateContext(ClientB))
            studentB = await contextB.Students.AsNoTracking().SingleAsync();

        await using var contextA = CreateContext(ClientA);
        studentB.Name = "alterado";
        contextA.Students.Update(studentB);

        Assert.Throws<InvalidOperationException>(() => contextA.SaveChanges());
    }

    [Fact]
    public async Task ContagensDoAdm_IgnoramOFiltroEContamSoAlunosAtivos()
    {
        await SeedTwoClientsAsync();

        // Contexto do ADM: sem Cliente no token
        await using var context = CreateContext(null);
        var repository = new StudentRepository(context);

        var counts = await repository.CountActiveByClientAsync();
        Assert.Equal(2, counts[ClientA]);
        Assert.Equal(1, counts[ClientB]);
        Assert.Equal(2, await repository.CountActiveForClientAsync(ClientA));
        Assert.Equal(0, await repository.CountActiveForClientAsync(Guid.NewGuid()));
    }
}
