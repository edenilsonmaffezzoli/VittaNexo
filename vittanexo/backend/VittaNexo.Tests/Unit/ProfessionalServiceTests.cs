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
/// Cadastro de Profissionais (Requisitos 2.1 a 2.7, 10.2 e 13.1) com EF InMemory e os repositórios reais.
/// </summary>
public class ProfessionalServiceTests
{
    private static readonly TimeProvider Clock = new FixedTimeProvider(new DateTimeOffset(2026, 3, 15, 12, 0, 0, TimeSpan.Zero));
    private static readonly Guid ClientA = Guid.NewGuid();
    private static readonly Guid ClientB = Guid.NewGuid();
    private static readonly Guid UserId = Guid.NewGuid();
    private const string Username = "clientedemo";

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }

    private readonly string _databaseName = Guid.NewGuid().ToString();

    private VittaNexoDbContext CreateContext(Guid? clientId) =>
        new(new DbContextOptionsBuilder<VittaNexoDbContext>().UseInMemoryDatabase(_databaseName).Options,
            new FixedTenantContext(clientId));

    private static ProfessionalService CreateService(VittaNexoDbContext context) =>
        new(new ProfessionalRepository(context), new AuditLogRepository(context), Clock, UserId, Username);

    private async Task<ProfessionalDto> CreateAsync(string name, string? email = null, Guid? clientId = null)
    {
        await using var context = CreateContext(clientId ?? ClientA);
        return await CreateService(context).CreateAsync(new SaveProfessionalRequest { Name = name, Email = email });
    }

    private async Task<Activity> AddActivityAsync(string name, Guid? defaultProfessionalId, bool isActive = true)
    {
        await using var context = CreateContext(ClientA);
        var activity = new Activity
        {
            Name = name,
            DefaultDurationMinutes = 60,
            DefaultCapacity = 5,
            DefaultProfessionalId = defaultProfessionalId,
            IsActive = isActive
        };
        context.Activities.Add(activity);
        await context.SaveChangesAsync();
        return activity;
    }

    private async Task AddSlotAsync(Guid activityId, Guid? professionalId, DayOfWeek day, int startHour, int endHour)
    {
        await using var context = CreateContext(ClientA);
        context.AvailableSlots.Add(new AvailableSlot
        {
            ActivityId = activityId,
            ProfessionalId = professionalId,
            DayOfWeek = day,
            StartTime = TimeSpan.FromHours(startHour),
            EndTime = TimeSpan.FromHours(endHour)
        });
        await context.SaveChangesAsync();
    }

    private async Task<List<AuditLog>> AuditsAsync(Guid professionalId)
    {
        await using var context = CreateContext(ClientA);
        return await context.AuditLogs
            .Where(a => a.EntityName == nameof(Professional) && a.EntityId == professionalId)
            .OrderBy(a => a.CreatedAt)
            .ToListAsync();
    }

    // ---------------------------------------------------------------- cadastro e validações

    [Fact]
    public async Task Create_GravaAtivoNoClienteDoTokenComEspacosRetirados()
    {
        var created = await CreateAsync("  Ana Lima  ", " ana@estudio.com ");

        Assert.Equal("Ana Lima", created.Name);
        Assert.Equal("ana@estudio.com", created.Email);
        Assert.True(created.IsActive);
        Assert.Empty(created.Activities);
        Assert.Equal(0, created.SlotCount);

        await using var context = CreateContext(ClientA);
        var stored = await context.Professionals.SingleAsync();
        Assert.Equal(ClientA, stored.ClientId);

        var audit = Assert.Single(await AuditsAsync(created.Id));
        Assert.Equal(AuditOperations.Create, audit.Operation);
        Assert.Equal(UserId, audit.UserId);
        Assert.Equal(Username, audit.Username);
        Assert.Null(audit.PreviousValue);
        Assert.Contains("Ana Lima", audit.NewValue);
    }

    public static TheoryData<string?> InvalidNames => new() { null, "", "   ", new string('a', 201) };

    [Theory]
    [MemberData(nameof(InvalidNames))]
    public async Task Create_NomeVazioOuLongo_Recusado(string? name)
    {
        await using var context = CreateContext(ClientA);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            CreateService(context).CreateAsync(new SaveProfessionalRequest { Name = name }));

        Assert.Equal(ProfessionalService.NameMessage, ex.Message);
    }

    [Fact]
    public async Task Create_NomeCom200Caracteres_Aceito()
    {
        var created = await CreateAsync(new string('a', 200));

        Assert.Equal(200, created.Name.Length);
    }

    [Theory]
    [InlineData("ana")]
    [InlineData("ana@estudio")]
    [InlineData("ana lima@estudio.com")]
    [InlineData("@estudio.com")]
    public async Task Create_EmailInvalido_Recusado(string email)
    {
        await using var context = CreateContext(ClientA);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            CreateService(context).CreateAsync(new SaveProfessionalRequest { Name = "Ana", Email = email }));

        Assert.Equal(ProfessionalService.EmailInvalidMessage, ex.Message);
    }

    [Fact]
    public async Task Create_EmailEmBranco_GravaSemEmail()
    {
        var created = await CreateAsync("Ana", "   ");

        Assert.Null(created.Email);
    }

    [Fact]
    public async Task Create_TelefoneLongo_Recusado()
    {
        await using var context = CreateContext(ClientA);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            CreateService(context).CreateAsync(new SaveProfessionalRequest { Name = "Ana", Phone = new string('9', 21) }));

        Assert.Equal(ProfessionalService.PhoneLengthMessage, ex.Message);
    }

    [Theory]
    [InlineData("Ana Lima")]
    [InlineData("ana lima")]
    [InlineData("  ANA LIMA ")]
    public async Task Create_NomeRepetidoSemDiferenciarMaiusculasEEspacos_Recusado(string name)
    {
        await CreateAsync("Ana Lima");
        await using var context = CreateContext(ClientA);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            CreateService(context).CreateAsync(new SaveProfessionalRequest { Name = name }));

        Assert.Equal(ProfessionalService.DuplicateNameMessage, ex.Message);
    }

    [Fact]
    public async Task Create_MesmoNomeEmOutroCliente_Aceito()
    {
        await CreateAsync("Ana Lima", clientId: ClientB);

        var created = await CreateAsync("Ana Lima");

        Assert.Equal("Ana Lima", created.Name);
    }

    // ---------------------------------------------------------------- edição

    [Fact]
    public async Task Update_ComONomeDeOutro_Recusado_ComOProprioNome_Aceito()
    {
        await CreateAsync("Ana Lima");
        var bruno = await CreateAsync("Bruno");

        await using (var context = CreateContext(ClientA))
        {
            var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
                CreateService(context).UpdateAsync(bruno.Id, new SaveProfessionalRequest { Name = "ANA LIMA" }));
            Assert.Equal(ProfessionalService.DuplicateNameMessage, ex.Message);
        }

        await using (var context = CreateContext(ClientA))
        {
            var updated = await CreateService(context).UpdateAsync(bruno.Id,
                new SaveProfessionalRequest { Name = "bruno", Phone = "11999990000" });
            Assert.Equal("bruno", updated.Name);
            Assert.Equal("11999990000", updated.Phone);
        }

        var audit = (await AuditsAsync(bruno.Id)).Last();
        Assert.Equal(AuditOperations.Update, audit.Operation);
        Assert.Equal("Bruno", JsonDocument.Parse(audit.PreviousValue!).RootElement.GetProperty("Name").GetString());
        Assert.Equal("bruno", JsonDocument.Parse(audit.NewValue!).RootElement.GetProperty("Name").GetString());
    }

    [Fact]
    public async Task ProfissionalDeOutroCliente_ComoInexistente()
    {
        var other = await CreateAsync("Carla", clientId: ClientB);
        await using var context = CreateContext(ClientA);
        var service = CreateService(context);

        var ex = await Assert.ThrowsAsync<KeyNotFoundException>(() => service.GetByIdAsync(other.Id));
        Assert.Equal(ProfessionalService.NotFoundMessage, ex.Message);
        await Assert.ThrowsAsync<KeyNotFoundException>(() =>
            service.UpdateAsync(other.Id, new SaveProfessionalRequest { Name = "Carla" }));
        await Assert.ThrowsAsync<KeyNotFoundException>(() => service.DeactivateAsync(other.Id));
        await Assert.ThrowsAsync<KeyNotFoundException>(() => service.ActivateAsync(other.Id));
    }

    // ---------------------------------------------------------------- desativação e reativação

    [Fact]
    public async Task Deactivate_ComVinculosEmAtividadesAtivas_RecusadoListandoOsVinculos()
    {
        var ana = await CreateAsync("Ana");
        await AddActivityAsync("Pilates", ana.Id);
        var massagem = await AddActivityAsync("Massagem", null);
        await AddSlotAsync(massagem.Id, ana.Id, DayOfWeek.Monday, 18, 19);

        await using var context = CreateContext(ClientA);
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => CreateService(context).DeactivateAsync(ana.Id));

        Assert.Equal(
            "Este profissional é responsável por: Pilates (padrão), Massagem seg 18:00–19:00. Troque o responsável antes de desativar.",
            ex.Message);
        Assert.True((await context.Professionals.SingleAsync()).IsActive);
    }

    [Fact]
    public async Task Deactivate_ComMaisDeCincoVinculos_ListaCincoEMaisN()
    {
        var ana = await CreateAsync("Ana");
        var massagem = await AddActivityAsync("Massagem", null);
        var days = new[] { DayOfWeek.Sunday, DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday,
            DayOfWeek.Thursday, DayOfWeek.Friday, DayOfWeek.Saturday };
        foreach (var day in days)
            await AddSlotAsync(massagem.Id, ana.Id, day, 8, 9);

        await using var context = CreateContext(ClientA);
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => CreateService(context).DeactivateAsync(ana.Id));

        Assert.Equal(
            "Este profissional é responsável por: Massagem seg 08:00–09:00, Massagem ter 08:00–09:00, " +
            "Massagem qua 08:00–09:00, Massagem qui 08:00–09:00, Massagem sex 08:00–09:00 e mais 2. " +
            "Troque o responsável antes de desativar.",
            ex.Message);
    }

    [Fact]
    public async Task Deactivate_SoComVinculosEmAtividadesInativas_DesativaEReativaComAuditoria()
    {
        var ana = await CreateAsync("Ana");
        var inactive = await AddActivityAsync("Depilação", ana.Id, isActive: false);
        await AddSlotAsync(inactive.Id, ana.Id, DayOfWeek.Friday, 10, 11);

        await using (var context = CreateContext(ClientA))
        {
            var deactivated = await CreateService(context).DeactivateAsync(ana.Id);
            Assert.False(deactivated.IsActive);
        }

        await using (var context = CreateContext(ClientA))
        {
            // Requisito 2.6: o registro é mantido
            Assert.False((await context.Professionals.SingleAsync()).IsActive);
            var reactivated = await CreateService(context).ActivateAsync(ana.Id);
            Assert.True(reactivated.IsActive);
        }

        var audits = await AuditsAsync(ana.Id);
        Assert.Equal(
            new[] { AuditOperations.Create, AuditOperations.Deactivate, AuditOperations.Activate },
            audits.Select(a => a.Operation));
        Assert.Contains("\"IsActive\":true", audits[1].PreviousValue);
        Assert.Contains("\"IsActive\":false", audits[1].NewValue);
        Assert.Contains("\"IsActive\":false", audits[2].PreviousValue);
        Assert.Contains("\"IsActive\":true", audits[2].NewValue);
    }

    [Fact]
    public async Task Deactivate_JaInativo_NaoAuditaDeNovo()
    {
        var ana = await CreateAsync("Ana");
        await using (var context = CreateContext(ClientA))
            await CreateService(context).DeactivateAsync(ana.Id);
        await using (var context = CreateContext(ClientA))
            await CreateService(context).DeactivateAsync(ana.Id);

        Assert.Equal(2, (await AuditsAsync(ana.Id)).Count);
    }

    // ---------------------------------------------------------------- lista

    [Fact]
    public async Task GetList_TrazAtividadesAtivasComoPadraoEHorariosProprios_EFiltraPorSituacao()
    {
        var ana = await CreateAsync("Ana");
        var bruno = await CreateAsync("Bruno");
        await AddActivityAsync("Pilates", ana.Id);
        await AddActivityAsync("Yoga", ana.Id, isActive: false);
        var massagem = await AddActivityAsync("Massagem", bruno.Id);
        await AddSlotAsync(massagem.Id, ana.Id, DayOfWeek.Monday, 18, 19);
        await AddSlotAsync(massagem.Id, ana.Id, DayOfWeek.Tuesday, 18, 19);
        await AddSlotAsync(massagem.Id, null, DayOfWeek.Wednesday, 18, 19);

        await using (var context = CreateContext(ClientA))
        {
            var list = await CreateService(context).GetListAsync(null);

            Assert.Equal(new[] { "Ana", "Bruno" }, list.Select(p => p.Name));
            Assert.Equal(new[] { "Pilates" }, list[0].Activities.Select(a => a.Name));
            Assert.Equal(2, list[0].SlotCount);
            Assert.Equal(new[] { "Massagem" }, list[1].Activities.Select(a => a.Name));
            Assert.Equal(0, list[1].SlotCount);
        }

        // Bruno só é padrão de Massagem; com Massagem passando para Ana, ele fica sem vínculos e pode ser desativado
        await using (var context = CreateContext(ClientA))
        {
            var activity = await context.Activities.SingleAsync(a => a.Name == "Massagem");
            activity.DefaultProfessionalId = ana.Id;
            await context.SaveChangesAsync();
            await CreateService(context).DeactivateAsync(bruno.Id);
        }

        await using (var context = CreateContext(ClientA))
        {
            var service = CreateService(context);
            Assert.Equal(new[] { "Ana" }, (await service.GetListAsync(true)).Select(p => p.Name));
            Assert.Equal(new[] { "Bruno" }, (await service.GetListAsync(false)).Select(p => p.Name));
        }
    }
}
