using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using VittaNexo.Domain.Entities;
using VittaNexo.Infrastructure.Data;

namespace VittaNexo.Tests.Unit;

/// <summary>
/// Confere o mapeamento do modelo para o PostgreSQL. Só monta o modelo, sem abrir conexão.
/// </summary>
public class VittaNexoDbContextModelTests
{
    private static IModel BuildModel()
    {
        var options = new DbContextOptionsBuilder<VittaNexoDbContext>()
            .UseNpgsql("Host=localhost;Database=model_only")
            .Options;
        using var context = new VittaNexoDbContext(options);
        return context.GetService<IDesignTimeModel>().Model;
    }

    [Fact]
    public void ClientInvoices_TemIndiceUnicoPorClienteAnoEMes()
    {
        var entity = BuildModel().FindEntityType(typeof(ClientInvoice))!;

        var index = entity.GetIndexes().Single(i =>
            i.Properties.Select(p => p.Name).SequenceEqual(new[] { "ClientId", "Year", "Month" }));
        Assert.True(index.IsUnique);
        Assert.Equal("date", entity.FindProperty(nameof(ClientInvoice.DueDate))!.GetColumnType());
    }

    [Fact]
    public void AvailableSlots_TemIndicePorClienteDiaEInicio()
    {
        var entity = BuildModel().FindEntityType(typeof(AvailableSlot))!;

        Assert.Contains(entity.GetIndexes(), i =>
            i.Properties.Select(p => p.Name).SequenceEqual(new[] { "ClientId", "DayOfWeek", "StartTime" }));
    }

    [Theory]
    [InlineData(typeof(Student))]
    [InlineData(typeof(AvailableSlot))]
    [InlineData(typeof(TimeBlock))]
    [InlineData(typeof(Scheduling))]
    [InlineData(typeof(SchedulingSeries))]
    [InlineData(typeof(MonthlyPayment))]
    public void TabelasDoEstudio_TemClientIdObrigatorioComFkParaClients(Type entityType)
    {
        var entity = BuildModel().FindEntityType(entityType)!;

        var clientId = entity.FindProperty(nameof(ITenantOwned.ClientId))!;
        Assert.False(clientId.IsNullable);
        var fk = entity.GetForeignKeys().Single(f => f.PrincipalEntityType.ClrType == typeof(Client));
        Assert.Equal(DeleteBehavior.Restrict, fk.DeleteBehavior);
    }

    [Fact]
    public void Users_TemClientIdOpcionalETrocaDeSenha()
    {
        var entity = BuildModel().FindEntityType(typeof(User))!;

        Assert.True(entity.FindProperty(nameof(User.ClientId))!.IsNullable);
        Assert.NotNull(entity.FindProperty(nameof(User.MustChangePassword)));
        Assert.NotNull(entity.FindProperty(nameof(User.TokenVersion)));
    }
}
