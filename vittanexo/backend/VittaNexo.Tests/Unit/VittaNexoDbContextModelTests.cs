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

    private static bool HasIndex(IEntityType entity, params string[] columns) =>
        entity.GetIndexes().Any(i => i.Properties.Select(p => p.Name).SequenceEqual(columns));

    [Fact]
    public void AvailableSlots_TemIndicePorClienteAtividadeDiaEInicio()
    {
        var entity = BuildModel().FindEntityType(typeof(AvailableSlot))!;

        Assert.True(HasIndex(entity, "ClientId", "ActivityId", "DayOfWeek", "StartTime"));
        Assert.False(HasIndex(entity, "ClientId", "DayOfWeek", "StartTime"));
        Assert.True(HasIndex(entity, "ProfessionalId"));
    }

    [Fact]
    public void Schedulings_TemIndicePorClienteAtividadeEData_EIndiceUnicoDoAlunoSemAtividade()
    {
        var entity = BuildModel().FindEntityType(typeof(Scheduling))!;

        Assert.True(HasIndex(entity, "ClientId", "ActivityId", "ScheduledDate"));
        Assert.True(HasIndex(entity, "ProfessionalId"));
        // A sobreposição do próprio Aluno vale entre todas as Atividades
        var unique = entity.GetIndexes().Single(i => i.IsUnique);
        Assert.Equal(new[] { "ScheduledDate", "StartTime", "EndTime", "StudentId" }, unique.Properties.Select(p => p.Name));
    }

    [Theory]
    [InlineData(typeof(AvailableSlot), false)]
    [InlineData(typeof(Scheduling), false)]
    [InlineData(typeof(SchedulingSeries), false)]
    [InlineData(typeof(TimeBlock), true)]
    [InlineData(typeof(StudentActivity), false)]
    public void TabelasDaAgenda_TemActivityIdComFkRestrictParaActivities(Type entityType, bool optional)
    {
        var entity = BuildModel().FindEntityType(entityType)!;

        Assert.Equal(optional, entity.FindProperty("ActivityId")!.IsNullable);
        var fk = entity.GetForeignKeys().Single(f => f.PrincipalEntityType.ClrType == typeof(Activity));
        Assert.Equal("ActivityId", fk.Properties.Single().Name);
        Assert.Equal(!optional, fk.IsRequired);
        Assert.Equal(DeleteBehavior.Restrict, fk.DeleteBehavior);
    }

    [Theory]
    [InlineData(typeof(AvailableSlot), "ProfessionalId")]
    [InlineData(typeof(Scheduling), "ProfessionalId")]
    [InlineData(typeof(Activity), "DefaultProfessionalId")]
    public void ResponsavelOpcional_TemFkRestrictParaProfessionals(Type entityType, string column)
    {
        var entity = BuildModel().FindEntityType(entityType)!;

        Assert.True(entity.FindProperty(column)!.IsNullable);
        var fk = entity.GetForeignKeys().Single(f => f.PrincipalEntityType.ClrType == typeof(Professional));
        Assert.Equal(column, fk.Properties.Single().Name);
        Assert.Equal(DeleteBehavior.Restrict, fk.DeleteBehavior);
    }

    [Fact]
    public void Activities_TemTamanhosLimitesEIndicePorClienteESituacao()
    {
        var entity = BuildModel().FindEntityType(typeof(Activity))!;

        Assert.True(HasIndex(entity, "ClientId", "IsActive"));
        Assert.Equal(Activity.NameMaxLength, entity.FindProperty(nameof(Activity.Name))!.GetMaxLength());
        Assert.False(entity.FindProperty(nameof(Activity.Name))!.IsNullable);
        Assert.Equal(Activity.DescriptionMaxLength, entity.FindProperty(nameof(Activity.Description))!.GetMaxLength());
        var checks = entity.GetCheckConstraints().ToDictionary(c => c.ModelName, c => c.Sql);
        Assert.Equal("\"DefaultDurationMinutes\" BETWEEN 5 AND 480", checks["CK_Activities_DefaultDurationMinutes"]);
        Assert.Equal("\"DefaultCapacity\" BETWEEN 1 AND 500", checks["CK_Activities_DefaultCapacity"]);
    }

    [Fact]
    public void Professionals_TemTamanhosEIndicePorClienteESituacao()
    {
        var entity = BuildModel().FindEntityType(typeof(Professional))!;

        Assert.True(HasIndex(entity, "ClientId", "IsActive"));
        Assert.Equal(200, entity.FindProperty(nameof(Professional.Name))!.GetMaxLength());
        Assert.Equal(20, entity.FindProperty(nameof(Professional.Phone))!.GetMaxLength());
        Assert.Equal(200, entity.FindProperty(nameof(Professional.Email))!.GetMaxLength());
    }

    [Fact]
    public void StudentActivities_TemIndiceUnicoPorAlunoEAtividade_EFrequenciaDe1a14()
    {
        var entity = BuildModel().FindEntityType(typeof(StudentActivity))!;

        var index = entity.GetIndexes().Single(i =>
            i.Properties.Select(p => p.Name).SequenceEqual(new[] { "StudentId", "ActivityId" }));
        Assert.True(index.IsUnique);
        var studentFk = entity.GetForeignKeys().Single(f => f.PrincipalEntityType.ClrType == typeof(Student));
        Assert.Equal(DeleteBehavior.Restrict, studentFk.DeleteBehavior);
        var check = entity.GetCheckConstraints().Single(c => c.ModelName == "CK_StudentActivities_WeeklyFrequency");
        Assert.Equal("\"WeeklyFrequency\" BETWEEN 1 AND 14", check.Sql);
    }

    [Fact]
    public void ColunasAntigas_SairamDoModelo()
    {
        var model = BuildModel();

        Assert.Null(model.FindEntityType(typeof(Student))!.FindProperty("WeeklyFrequency"));
        Assert.Null(model.FindEntityType(typeof(Client))!.FindProperty("DefaultSlotCapacity"));
        Assert.DoesNotContain(model.FindEntityType(typeof(Client))!.GetCheckConstraints(),
            c => c.ModelName == "CK_Clients_DefaultSlotCapacity");
    }

    [Theory]
    [InlineData(typeof(Activity))]
    [InlineData(typeof(Professional))]
    [InlineData(typeof(StudentActivity))]
    public void EntidadesNovas_TemFiltroGlobalPorCliente(Type entityType)
    {
        var entity = BuildModel().FindEntityType(entityType)!;

        Assert.NotEmpty(entity.GetDeclaredQueryFilters());
    }

    [Theory]
    [InlineData(typeof(Activity))]
    [InlineData(typeof(Professional))]
    [InlineData(typeof(StudentActivity))]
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
