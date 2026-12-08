using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VittaNexo.Api.Controllers;
using VittaNexo.Application.DTOs;
using VittaNexo.Application.Interfaces;
using VittaNexo.Application.Services;
using VittaNexo.Domain.Entities;
using VittaNexo.Infrastructure.Data;
using VittaNexo.Infrastructure.Repositories;

namespace VittaNexo.Tests.Unit;

/// <summary>
/// Grade por Atividade, troca do Responsável próprio, horários do dia e escopo dos Bloqueios
/// (Requisitos 1.9, 4.1 a 4.10, 4.14, 5.1, 5.3, 6.1 a 6.4, 7.2, 7.3 e 13.3), com EF InMemory e os
/// repositórios reais.
/// </summary>
public class AvailableSlotServiceTests
{
    // Quarta, 9/12/2026, 12:00 em São Paulo (15:00 UTC)
    private static readonly DateTime UtcNow = new(2026, 12, 9, 15, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime Wednesday = new(2026, 12, 9, 0, 0, 0, DateTimeKind.Utc);
    private static readonly Guid ClientA = Guid.NewGuid();
    private static readonly Guid ClientB = Guid.NewGuid();
    private static readonly Guid UserId = Guid.NewGuid();

    private readonly string _databaseName = Guid.NewGuid().ToString();

    private VittaNexoDbContext CreateContext(Guid? clientId = null) =>
        new(new DbContextOptionsBuilder<VittaNexoDbContext>().UseInMemoryDatabase(_databaseName).Options,
            new FixedTenantContext(clientId ?? ClientA));

    private static AvailableSlotService CreateService(VittaNexoDbContext context) =>
        new(new AvailableSlotRepository(context),
            new ActivityRepository(context),
            new ProfessionalRepository(context),
            new SchedulingRepository(context),
            new TimeBlockRepository(context),
            new AuditLogRepository(context),
            UserId,
            "clientedemo",
            () => UtcNow);

    private async Task<T> WithServiceAsync<T>(Func<AvailableSlotService, Task<T>> action)
    {
        await using var context = CreateContext();
        return await action(CreateService(context));
    }

    private async Task<Activity> AddActivityAsync(
        string name, int defaultCapacity = 2, Guid? defaultProfessionalId = null, bool isActive = true, Guid? clientId = null)
    {
        await using var context = CreateContext(clientId);
        var activity = new Activity
        {
            Name = name,
            DefaultDurationMinutes = 60,
            DefaultCapacity = defaultCapacity,
            DefaultProfessionalId = defaultProfessionalId,
            IsActive = isActive
        };
        context.Activities.Add(activity);
        await context.SaveChangesAsync();
        return activity;
    }

    private async Task<Professional> AddProfessionalAsync(string name, bool isActive = true, Guid? clientId = null)
    {
        await using var context = CreateContext(clientId);
        var professional = new Professional { Name = name, IsActive = isActive };
        context.Professionals.Add(professional);
        await context.SaveChangesAsync();
        return professional;
    }

    private async Task<AvailableSlot> AddSlotAsync(
        Guid activityId, DayOfWeek day, TimeSpan start, TimeSpan end, int? capacity = null, Guid? professionalId = null)
    {
        await using var context = CreateContext();
        var slot = new AvailableSlot
        {
            ActivityId = activityId,
            DayOfWeek = day,
            StartTime = start,
            EndTime = end,
            Capacity = capacity,
            ProfessionalId = professionalId
        };
        context.AvailableSlots.Add(slot);
        await context.SaveChangesAsync();
        return slot;
    }

    private async Task<Scheduling> AddBookingAsync(
        Guid activityId, DateTime date, TimeSpan start, TimeSpan end, Guid? professionalId = null,
        SchedulingStatus status = SchedulingStatus.Scheduled, Guid? studentId = null)
    {
        await using var context = CreateContext();
        var booking = new Scheduling
        {
            ActivityId = activityId,
            ProfessionalId = professionalId,
            StudentId = studentId ?? Guid.NewGuid(),
            ScheduledDate = DateTime.SpecifyKind(date, DateTimeKind.Utc),
            StartTime = start,
            EndTime = end,
            Status = status
        };
        context.Schedulings.Add(booking);
        await context.SaveChangesAsync();
        return booking;
    }

    private async Task AddBlockAsync(DayOfWeek day, TimeSpan start, TimeSpan end, Guid? activityId, bool isActive = true)
    {
        await using var context = CreateContext();
        context.TimeBlocks.Add(new TimeBlock
        {
            ActivityId = activityId,
            DayOfWeek = day,
            StartTime = start,
            EndTime = end,
            IsActive = isActive
        });
        await context.SaveChangesAsync();
    }

    private static SaveAvailableSlotRequest Request(
        Guid activityId, DayOfWeek day, TimeSpan start, TimeSpan end, int? capacity = null, Guid? professionalId = null) =>
        new()
        {
            ActivityId = activityId,
            DayOfWeek = day,
            StartTime = start,
            EndTime = end,
            Capacity = capacity,
            ProfessionalId = professionalId
        };

    private static TimeSpan H(int hour, int minute = 0) => new(hour, minute, 0);

    // ---------------------------------------------------------------- criação: validações

    [Theory]
    [InlineData(9, 8, null)]  // fim antes do início
    [InlineData(9, 10, 0)]    // lotação zero
    public async Task Create_RecusaHorarioOuLotacaoInvalidos(int startHour, int endHour, int? capacity)
    {
        var pilates = await AddActivityAsync("Pilates");

        await Assert.ThrowsAsync<InvalidOperationException>(() => WithServiceAsync(s =>
            s.CreateAsync(Request(pilates.Id, DayOfWeek.Monday, H(startHour), H(endHour), capacity))));

        await using var context = CreateContext();
        Assert.Empty(await context.AvailableSlots.ToListAsync());
    }

    [Fact]
    public async Task Create_SemAtividade_PedeAtividadeAtiva()
    {
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => WithServiceAsync(s =>
            s.CreateAsync(Request(Guid.Empty, DayOfWeek.Monday, H(9), H(10)))));

        Assert.Equal("Escolha uma atividade ativa", ex.Message);
    }

    [Fact]
    public async Task Create_AtividadeDeOutroCliente_NaoEncontrada()
    {
        var foreign = await AddActivityAsync("Pilates", clientId: ClientB);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => WithServiceAsync(s =>
            s.CreateAsync(Request(foreign.Id, DayOfWeek.Monday, H(9), H(10)))));

        Assert.Equal("Atividade não encontrada", ex.Message);
    }

    [Fact]
    public async Task Create_AtividadeInativa_Recusada()
    {
        var inactive = await AddActivityAsync("Pilates", isActive: false);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => WithServiceAsync(s =>
            s.CreateAsync(Request(inactive.Id, DayOfWeek.Monday, H(9), H(10)))));

        Assert.Equal("Esta atividade está inativa", ex.Message);
    }

    [Fact]
    public async Task Create_ResponsavelInativoOuDeOutroCliente_Recusado()
    {
        var pilates = await AddActivityAsync("Pilates");
        var inactive = await AddProfessionalAsync("Ana", isActive: false);
        var foreign = await AddProfessionalAsync("Bia", clientId: ClientB);

        foreach (var professionalId in new[] { inactive.Id, foreign.Id })
        {
            var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => WithServiceAsync(s =>
                s.CreateAsync(Request(pilates.Id, DayOfWeek.Monday, H(9), H(10), professionalId: professionalId))));
            Assert.Equal("Escolha um profissional ativo", ex.Message);
        }
    }

    // ---------------------------------------------------------------- criação: conflitos da grade

    [Fact]
    public async Task Create_SobreposicaoNaMesmaAtividade_Recusada()
    {
        var pilates = await AddActivityAsync("Pilates");
        await AddSlotAsync(pilates.Id, DayOfWeek.Wednesday, H(7), H(8));

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => WithServiceAsync(s =>
            s.CreateAsync(Request(pilates.Id, DayOfWeek.Wednesday, H(7, 30), H(8, 30)))));

        Assert.Equal("Já existe o horário 07:00–08:00 de Pilates neste dia, que se sobrepõe a este", ex.Message);
    }

    [Fact]
    public async Task Create_SobreposicaoComOutraAtividadeSemResponsavelEmComum_Aceita()
    {
        var pilates = await AddActivityAsync("Pilates");
        var massagem = await AddActivityAsync("Massagem");
        await AddSlotAsync(massagem.Id, DayOfWeek.Wednesday, H(18), H(19));

        var dto = await WithServiceAsync(s => s.CreateAsync(Request(pilates.Id, DayOfWeek.Wednesday, H(18), H(19))));

        Assert.Equal(pilates.Id, dto.ActivityId);
    }

    [Fact]
    public async Task Create_ResponsavelJaOcupadoEmOutraAtividade_Recusada()
    {
        var ana = await AddProfessionalAsync("Ana");
        var pilates = await AddActivityAsync("Pilates");
        var massagem = await AddActivityAsync("Massagem", defaultProfessionalId: ana.Id);
        await AddSlotAsync(massagem.Id, DayOfWeek.Wednesday, H(18, 30), H(19, 30));

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => WithServiceAsync(s =>
            s.CreateAsync(Request(pilates.Id, DayOfWeek.Wednesday, H(18), H(19), professionalId: ana.Id))));

        Assert.Equal("Ana já é responsável por Massagem 18:30–19:30 na quarta-feira", ex.Message);
    }

    [Fact]
    public async Task Create_GravaAtividadeEResponsavel_ComPadroesDaAtividadeNoRetorno()
    {
        var carla = await AddProfessionalAsync("Carla");
        var pilates = await AddActivityAsync("Pilates", defaultCapacity: 4, defaultProfessionalId: carla.Id);

        var dto = await WithServiceAsync(s => s.CreateAsync(Request(pilates.Id, DayOfWeek.Friday, H(18), H(19))));

        Assert.Equal(4, dto.EffectiveCapacity);          // sem lotação própria: vale a da Atividade (4.4)
        Assert.Null(dto.ProfessionalId);
        Assert.Equal(carla.Id, dto.EffectiveProfessionalId); // sem Responsável próprio: vale o padrão (4.5)
        Assert.Equal("Carla", dto.ProfessionalName);

        await using var context = CreateContext();
        var saved = await context.AvailableSlots.SingleAsync();
        Assert.Equal(pilates.Id, saved.ActivityId);
        Assert.Null(saved.ProfessionalId);
    }

    // ---------------------------------------------------------------- edição

    [Fact]
    public async Task Update_MudarAtividade_Recusada()
    {
        var pilates = await AddActivityAsync("Pilates");
        var massagem = await AddActivityAsync("Massagem");
        var slot = await AddSlotAsync(pilates.Id, DayOfWeek.Monday, H(9), H(10));

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => WithServiceAsync(s =>
            s.UpdateAsync(slot.Id, Request(massagem.Id, DayOfWeek.Monday, H(9), H(10)))));

        Assert.Equal(AvailableSlotService.ActivityChangeMessage, ex.Message);
    }

    [Fact]
    public async Task Update_IgnoraOProprioHorarioNaSobreposicao()
    {
        var pilates = await AddActivityAsync("Pilates");
        var slot = await AddSlotAsync(pilates.Id, DayOfWeek.Monday, H(9), H(10));

        var dto = await WithServiceAsync(s =>
            s.UpdateAsync(slot.Id, Request(pilates.Id, DayOfWeek.Monday, H(9, 30), H(10, 30), capacity: 6)));

        Assert.NotNull(dto);
        Assert.Equal(H(9, 30), dto!.StartTime);
        Assert.Equal(6, dto.EffectiveCapacity);
    }

    [Fact]
    public async Task Update_TrocaDoResponsavelProprio_AlteraSoAsAulasFuturasDoHorario()
    {
        var ana = await AddProfessionalAsync("Ana");
        var bia = await AddProfessionalAsync("Bia");
        var pilates = await AddActivityAsync("Pilates");
        var massagem = await AddActivityAsync("Massagem");
        var slot = await AddSlotAsync(pilates.Id, DayOfWeek.Wednesday, H(18), H(19), professionalId: ana.Id);

        var nextWeek = Wednesday.AddDays(7);
        var future = await AddBookingAsync(pilates.Id, nextWeek, H(18), H(19), ana.Id);
        var today = await AddBookingAsync(pilates.Id, Wednesday, H(18), H(19), ana.Id);
        var past = await AddBookingAsync(pilates.Id, Wednesday.AddDays(-7), H(18), H(19), ana.Id);
        var cancelled = await AddBookingAsync(pilates.Id, nextWeek, H(18), H(19), ana.Id, SchedulingStatus.Cancelled);
        var otherActivity = await AddBookingAsync(massagem.Id, nextWeek, H(18), H(19), ana.Id);
        var otherWindow = await AddBookingAsync(pilates.Id, nextWeek, H(19), H(20), ana.Id);
        var otherDay = await AddBookingAsync(pilates.Id, nextWeek.AddDays(1), H(18), H(19), ana.Id);

        // Prévia (5.4): as duas Aulas_Futuras do horário
        var preview = await WithServiceAsync(s => s.PreviewProfessionalChangeAsync(slot.Id, bia.Id));
        Assert.Equal(2, preview!.AffectedBookings);
        Assert.Equal(0, (await WithServiceAsync(s => s.PreviewProfessionalChangeAsync(slot.Id, ana.Id)))!.AffectedBookings);

        var dto = await WithServiceAsync(s =>
            s.UpdateAsync(slot.Id, Request(pilates.Id, DayOfWeek.Wednesday, H(18), H(19), professionalId: bia.Id)));
        Assert.Equal("Bia", dto!.ProfessionalName);

        await using var context = CreateContext();
        var byId = await context.Schedulings.ToDictionaryAsync(b => b.Id, b => b.ProfessionalId);
        Assert.Equal(bia.Id, byId[future.Id]);
        Assert.Equal(bia.Id, byId[today.Id]);
        foreach (var kept in new[] { past, cancelled, otherActivity, otherWindow, otherDay })
            Assert.Equal(ana.Id, byId[kept.Id]);

        // Requisito 13.3: registro da troca com a quantidade alterada
        var audit = await context.AuditLogs.SingleAsync(a =>
            a.EntityName == nameof(AvailableSlot) && a.Operation == AuditOperations.ChangeProfessional);
        Assert.Equal(slot.Id, audit.EntityId);
        using var previous = JsonDocument.Parse(audit.PreviousValue!);
        using var next = JsonDocument.Parse(audit.NewValue!);
        Assert.Equal("Ana", previous.RootElement.GetProperty("ProfessionalName").GetString());
        Assert.Equal("Bia", next.RootElement.GetProperty("ProfessionalName").GetString());
        Assert.Equal(2, next.RootElement.GetProperty("AffectedBookings").GetInt32());
    }

    [Fact]
    public async Task Update_LimparResponsavelProprio_AulasFuturasPassamParaOPadraoDaAtividade()
    {
        var ana = await AddProfessionalAsync("Ana");
        var carla = await AddProfessionalAsync("Carla");
        var pilates = await AddActivityAsync("Pilates", defaultProfessionalId: carla.Id);
        var slot = await AddSlotAsync(pilates.Id, DayOfWeek.Wednesday, H(18), H(19), professionalId: ana.Id);
        var booking = await AddBookingAsync(pilates.Id, Wednesday.AddDays(7), H(18), H(19), ana.Id);

        var preview = await WithServiceAsync(s => s.PreviewProfessionalChangeAsync(slot.Id, null));
        Assert.Equal(1, preview!.AffectedBookings);

        var dto = await WithServiceAsync(s =>
            s.UpdateAsync(slot.Id, Request(pilates.Id, DayOfWeek.Wednesday, H(18), H(19), professionalId: null)));

        Assert.Null(dto!.ProfessionalId);
        Assert.Equal(carla.Id, dto.EffectiveProfessionalId);
        await using var context = CreateContext();
        Assert.Equal(carla.Id, (await context.Schedulings.SingleAsync(b => b.Id == booking.Id)).ProfessionalId);
    }

    [Fact]
    public async Task Update_SemTrocaDeResponsavel_NaoMexeNasAulasNemAudita()
    {
        var ana = await AddProfessionalAsync("Ana");
        var pilates = await AddActivityAsync("Pilates");
        var slot = await AddSlotAsync(pilates.Id, DayOfWeek.Wednesday, H(18), H(19), professionalId: ana.Id);
        var booking = await AddBookingAsync(pilates.Id, Wednesday.AddDays(7), H(18), H(19), professionalId: null);

        await WithServiceAsync(s =>
            s.UpdateAsync(slot.Id, Request(pilates.Id, DayOfWeek.Wednesday, H(18), H(19), capacity: 5, professionalId: ana.Id)));

        await using var context = CreateContext();
        Assert.Null((await context.Schedulings.SingleAsync(b => b.Id == booking.Id)).ProfessionalId);
        Assert.False(await context.AuditLogs.AnyAsync(a => a.Operation == AuditOperations.ChangeProfessional));
    }

    // ---------------------------------------------------------------- grade

    [Fact]
    public async Task GetGrid_SoHorariosEOcupacaoDaAtividade()
    {
        var carla = await AddProfessionalAsync("Carla");
        var pilates = await AddActivityAsync("Pilates", defaultCapacity: 2, defaultProfessionalId: carla.Id);
        var massagem = await AddActivityAsync("Massagem");
        await AddSlotAsync(pilates.Id, DayOfWeek.Wednesday, H(18), H(19));
        await AddSlotAsync(massagem.Id, DayOfWeek.Wednesday, H(18), H(19));

        var nextWeek = Wednesday.AddDays(7);
        await AddBookingAsync(pilates.Id, Wednesday, H(18), H(19));
        await AddBookingAsync(pilates.Id, Wednesday, H(18), H(19));
        await AddBookingAsync(pilates.Id, Wednesday, H(18), H(19));
        await AddBookingAsync(pilates.Id, nextWeek, H(18), H(19));
        await AddBookingAsync(pilates.Id, nextWeek, H(18), H(19), status: SchedulingStatus.Cancelled);
        await AddBookingAsync(massagem.Id, nextWeek, H(18), H(19)); // outra Atividade: não conta (4.14)

        var grid = await WithServiceAsync(s => s.GetGridAsync(pilates.Id));

        Assert.Equal(pilates.Id, grid.Activity.Id);
        Assert.Equal(2, grid.Activity.DefaultCapacity);
        Assert.Equal("Carla", grid.Activity.DefaultProfessionalName);
        var slot = Assert.Single(grid.Slots);
        Assert.Equal(2, slot.EffectiveCapacity);
        Assert.Equal("Carla", slot.ProfessionalName);
        Assert.Equal(4, slot.FutureBookings);
        Assert.Equal(3, slot.MaxOccupancy);
        Assert.Equal(1, slot.OverCapacityDays);
    }

    [Fact]
    public async Task GetGrid_AtividadeDeOutroCliente_NaoEncontrada()
    {
        var foreign = await AddActivityAsync("Pilates", clientId: ClientB);

        await Assert.ThrowsAsync<KeyNotFoundException>(() => WithServiceAsync(s => s.GetGridAsync(foreign.Id)));
    }

    // ---------------------------------------------------------------- dia

    [Fact]
    public async Task GetDay_VagasContadasSoNaAtividade()
    {
        var me = Guid.NewGuid();
        var ana = await AddProfessionalAsync("Ana");
        var pilates = await AddActivityAsync("Pilates", defaultCapacity: 2);
        var massagem = await AddActivityAsync("Massagem");
        await AddSlotAsync(pilates.Id, DayOfWeek.Wednesday, H(10), H(11));
        await AddSlotAsync(pilates.Id, DayOfWeek.Wednesday, H(18), H(19), capacity: 4, professionalId: ana.Id);
        await AddSlotAsync(pilates.Id, DayOfWeek.Wednesday, H(19), H(20));
        await AddSlotAsync(massagem.Id, DayOfWeek.Wednesday, H(14), H(15));

        await AddBookingAsync(pilates.Id, Wednesday, H(18), H(19));
        await AddBookingAsync(pilates.Id, Wednesday, H(18), H(19), studentId: me);
        await AddBookingAsync(pilates.Id, Wednesday, H(19), H(20));
        await AddBookingAsync(massagem.Id, Wednesday, H(19), H(20)); // outra Atividade: não ocupa vaga

        var day = await WithServiceAsync(s => s.GetDayAsync(Wednesday, pilates.Id, me));

        Assert.Equal(3, day.Count); // só os Horários da Atividade (7.2)

        var ten = day.Single(s => s.StartTime == H(10));
        Assert.True(ten.IsPast);          // 10:00 já passou às 12:00
        Assert.False(ten.Available);
        Assert.Null(ten.ProfessionalName);

        var six = day.Single(s => s.StartTime == H(18));
        Assert.Equal(4, six.Capacity);    // lotação do horário tem prioridade
        Assert.Equal(2, six.Remaining);
        Assert.True(six.BookedByMe);
        Assert.False(six.Available);
        Assert.Equal(ana.Id, six.ProfessionalId);
        Assert.Equal("Ana", six.ProfessionalName);

        var seven = day.Single(s => s.StartTime == H(19));
        Assert.Equal(2, seven.Capacity);  // sem lotação própria: a padrão da Atividade
        Assert.Equal(1, seven.Booked);    // a aula de Massagem não conta (7.3)
        Assert.True(seven.Available);
    }

    [Fact]
    public async Task GetDay_BloqueioDoEstudioOuDaAtividade()
    {
        var pilates = await AddActivityAsync("Pilates");
        var massagem = await AddActivityAsync("Massagem");
        await AddSlotAsync(pilates.Id, DayOfWeek.Wednesday, H(14), H(15));
        await AddSlotAsync(pilates.Id, DayOfWeek.Wednesday, H(16), H(17));
        await AddSlotAsync(pilates.Id, DayOfWeek.Wednesday, H(18), H(19));
        await AddSlotAsync(pilates.Id, DayOfWeek.Wednesday, H(20), H(21));

        await AddBlockAsync(DayOfWeek.Wednesday, H(14), H(15), activityId: null);        // estúdio inteiro (6.1)
        await AddBlockAsync(DayOfWeek.Wednesday, H(16), H(17), activityId: pilates.Id);  // só Pilates (6.2)
        await AddBlockAsync(DayOfWeek.Wednesday, H(18), H(19), activityId: massagem.Id); // outra Atividade
        await AddBlockAsync(DayOfWeek.Wednesday, H(20), H(21), activityId: null, isActive: false);

        var day = await WithServiceAsync(s => s.GetDayAsync(Wednesday, pilates.Id, null));

        Assert.True(day.Single(s => s.StartTime == H(14)).IsBlocked);
        Assert.True(day.Single(s => s.StartTime == H(16)).IsBlocked);
        Assert.False(day.Single(s => s.StartTime == H(18)).IsBlocked);
        Assert.False(day.Single(s => s.StartTime == H(20)).IsBlocked);
    }

    [Fact]
    public async Task GetDay_AtividadeInativaOuDesconhecida_Recusada()
    {
        var inactive = await AddActivityAsync("Pilates", isActive: false);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            WithServiceAsync(s => s.GetDayAsync(Wednesday, inactive.Id, null)));
        Assert.Equal("Esta atividade está inativa", ex.Message);

        await Assert.ThrowsAsync<KeyNotFoundException>(() =>
            WithServiceAsync(s => s.GetDayAsync(Wednesday, Guid.NewGuid(), null)));
    }

    // ---------------------------------------------------------------- repositórios usados na reserva

    [Fact]
    public async Task Repositorios_OcupacaoEBloqueioNoEscopoDaAtividade()
    {
        var pilates = await AddActivityAsync("Pilates");
        var massagem = await AddActivityAsync("Massagem");
        await AddBookingAsync(pilates.Id, Wednesday, H(18), H(19));
        await AddBookingAsync(massagem.Id, Wednesday, H(18), H(19));
        await AddBookingAsync(massagem.Id, Wednesday, H(18), H(19));
        await AddBlockAsync(DayOfWeek.Wednesday, H(18), H(19), activityId: massagem.Id);

        await using var context = CreateContext();
        var schedulings = new SchedulingRepository(context);
        var blocks = new TimeBlockRepository(context);

        Assert.Equal(1, await schedulings.CountActiveInWindowAsync(Wednesday, H(18), H(19), pilates.Id));
        Assert.Equal(2, await schedulings.CountActiveInWindowAsync(Wednesday, H(18), H(19), massagem.Id));
        Assert.False(await blocks.IsTimeBlockedAsync(DayOfWeek.Wednesday, H(18), H(19), pilates.Id));
        Assert.True(await blocks.IsTimeBlockedAsync(DayOfWeek.Wednesday, H(18), H(19), massagem.Id));
    }

    // ---------------------------------------------------------------- Bloqueios (controller)

    private static CreateTimeBlockRequest BlockRequest(Guid? activityId) => new()
    {
        ActivityId = activityId,
        DayOfWeek = DayOfWeek.Monday,
        StartTime = H(9),
        EndTime = H(10),
        Reason = "Manutenção"
    };

    [Fact]
    public async Task TimeBlocks_AtividadeDeOutroCliente_Recusada()
    {
        var foreign = await AddActivityAsync("Pilates", clientId: ClientB);

        await using var context = CreateContext();
        var controller = new TimeBlocksController(new TimeBlockRepository(context), new ActivityRepository(context));
        var result = await controller.Create(BlockRequest(foreign.Id));

        var badRequest = Assert.IsType<BadRequestObjectResult>(result.Result);
        Assert.Equal("Escolha uma atividade do estúdio",
            badRequest.Value!.GetType().GetProperty("message")!.GetValue(badRequest.Value));
        Assert.Empty(await context.TimeBlocks.ToListAsync());
    }

    [Fact]
    public async Task TimeBlocks_ComAtividadeDoEstudioOuSemAtividade_Criados()
    {
        var pilates = await AddActivityAsync("Pilates");

        await using var context = CreateContext();
        var controller = new TimeBlocksController(new TimeBlockRepository(context), new ActivityRepository(context));

        var scoped = Assert.IsType<TimeBlockDto>(Assert.IsType<CreatedAtActionResult>((await controller.Create(BlockRequest(pilates.Id))).Result).Value);
        Assert.Equal(pilates.Id, scoped.ActivityId);
        Assert.Equal("Pilates", scoped.ActivityName);

        var global = Assert.IsType<TimeBlockDto>(Assert.IsType<CreatedAtActionResult>((await controller.Create(BlockRequest(Guid.Empty))).Result).Value);
        Assert.Null(global.ActivityId);
        Assert.Null(global.ActivityName);
    }
}
