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
/// Cadastro de Atividades (Requisitos 1.1 a 1.10, 4.9, 5.2, 5.3, 7.1, 10.2, 13.1 e 13.3)
/// com EF InMemory e os repositórios reais.
/// </summary>
public class ActivityServiceTests
{
    // Domingo 15/03/2026 09:00 em São Paulo; a Semana atual vai de 09/03 a 15/03
    private static readonly TimeProvider Clock = new FixedTimeProvider(new DateTimeOffset(2026, 3, 15, 12, 0, 0, TimeSpan.Zero));
    private static readonly DateTime Today = new(2026, 3, 15);
    private static readonly Guid ClientA = Guid.NewGuid();
    private static readonly Guid ClientB = Guid.NewGuid();
    private static readonly Guid UserId = Guid.NewGuid();
    private const string Username = "clientedemo";

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }

    private readonly string _databaseName = Guid.NewGuid().ToString();

    private VittaNexoDbContext CreateContext(Guid? clientId = null) =>
        new(new DbContextOptionsBuilder<VittaNexoDbContext>().UseInMemoryDatabase(_databaseName).Options,
            new FixedTenantContext(clientId ?? ClientA));

    private static ActivityService CreateService(VittaNexoDbContext context) =>
        new(new ActivityRepository(context), new ProfessionalRepository(context), new AuditLogRepository(context),
            Clock, UserId, Username);

    private static SaveActivityRequest Request(
        string? name = "Pilates", int? duration = 60, int? capacity = 5, Guid? professionalId = null, string? description = null) =>
        new()
        {
            Name = name,
            DefaultDurationMinutes = duration,
            DefaultCapacity = capacity,
            DefaultProfessionalId = professionalId,
            Description = description
        };

    private async Task<ActivityDto> CreateAsync(SaveActivityRequest request, Guid? clientId = null)
    {
        await using var context = CreateContext(clientId);
        return await CreateService(context).CreateAsync(request);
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
        Guid activityId, Guid? professionalId, DayOfWeek day, TimeSpan start, TimeSpan end)
    {
        await using var context = CreateContext();
        var slot = new AvailableSlot
        {
            ActivityId = activityId,
            ProfessionalId = professionalId,
            DayOfWeek = day,
            StartTime = start,
            EndTime = end
        };
        context.AvailableSlots.Add(slot);
        await context.SaveChangesAsync();
        return slot;
    }

    private async Task<Scheduling> AddBookingAsync(
        Guid activityId, Guid? professionalId, DateTime date, TimeSpan start, TimeSpan end,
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

    private async Task<Student> AddStudentAsync(string name, bool isActive = true)
    {
        await using var context = CreateContext();
        var student = new Student { Name = name, Email = $"{name}@x.com", IsActive = isActive, UserId = Guid.NewGuid() };
        context.Students.Add(student);
        await context.SaveChangesAsync();
        return student;
    }

    private async Task EnrollAsync(Guid studentId, Guid activityId, int weeklyFrequency)
    {
        await using var context = CreateContext();
        context.StudentActivities.Add(new StudentActivity
        {
            StudentId = studentId,
            ActivityId = activityId,
            WeeklyFrequency = weeklyFrequency
        });
        await context.SaveChangesAsync();
    }

    private async Task<List<AuditLog>> AuditsAsync(Guid activityId)
    {
        await using var context = CreateContext();
        return await context.AuditLogs
            .Where(a => a.EntityName == nameof(Activity) && a.EntityId == activityId)
            .OrderBy(a => a.CreatedAt)
            .ToListAsync();
    }

    private static TimeSpan H(int hour, int minute = 0) => new(hour, minute, 0);

    // ---------------------------------------------------------------- cadastro e validações

    [Fact]
    public async Task Create_GravaAtivaNoClienteDoTokenComAuditoria()
    {
        var ana = await AddProfessionalAsync("Ana");

        var created = await CreateAsync(Request("  Pilates  ", 50, 8, ana.Id, " Aulas em grupo "));

        Assert.Equal("Pilates", created.Name);
        Assert.Equal("Aulas em grupo", created.Description);
        Assert.Equal(50, created.DefaultDurationMinutes);
        Assert.Equal(8, created.DefaultCapacity);
        Assert.Equal(ana.Id, created.DefaultProfessionalId);
        Assert.Equal("Ana", created.DefaultProfessionalName);
        Assert.True(created.IsActive);
        Assert.Equal(0, created.SlotCount);
        Assert.Equal(0, created.EnrolledStudents);

        await using var context = CreateContext();
        Assert.Equal(ClientA, (await context.Activities.SingleAsync()).ClientId);

        var audit = Assert.Single(await AuditsAsync(created.Id));
        Assert.Equal(AuditOperations.Create, audit.Operation);
        Assert.Equal(UserId, audit.UserId);
        Assert.Equal(Username, audit.Username);
        Assert.Null(audit.PreviousValue);
        Assert.Contains("Pilates", audit.NewValue);
    }

    public static TheoryData<string?> InvalidNames => new() { null, "", "   ", new string('a', 101) };

    [Theory]
    [MemberData(nameof(InvalidNames))]
    public async Task Create_NomeVazioOuLongo_Recusado(string? name)
    {
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => CreateAsync(Request(name)));

        Assert.Equal(ActivityService.NameMessage, ex.Message);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(4)]
    [InlineData(481)]
    public async Task Create_DuracaoForaDoIntervalo_Recusada(int? duration)
    {
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => CreateAsync(Request(duration: duration)));

        Assert.Equal(ActivityService.DurationMessage, ex.Message);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(0)]
    [InlineData(501)]
    public async Task Create_LotacaoForaDoIntervalo_Recusada(int? capacity)
    {
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => CreateAsync(Request(capacity: capacity)));

        Assert.Equal(ActivityService.CapacityMessage, ex.Message);
    }

    [Fact]
    public async Task Create_LimitesDoIntervalo_Aceitos()
    {
        var shortest = await CreateAsync(Request("A", 5, 1));
        var longest = await CreateAsync(Request(new string('b', 100), 480, 500, description: new string('d', 500)));

        Assert.Equal(5, shortest.DefaultDurationMinutes);
        Assert.Equal(1, shortest.DefaultCapacity);
        Assert.Equal(480, longest.DefaultDurationMinutes);
        Assert.Equal(500, longest.DefaultCapacity);
    }

    [Fact]
    public async Task Create_DescricaoLonga_Recusada()
    {
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            CreateAsync(Request(description: new string('d', 501))));

        Assert.Equal(ActivityService.DescriptionLengthMessage, ex.Message);
    }

    [Theory]
    [InlineData("Pilates")]
    [InlineData("pilates")]
    [InlineData("  PILATES ")]
    public async Task Create_NomeRepetidoSemDiferenciarMaiusculasEEspacos_Recusado(string name)
    {
        await CreateAsync(Request("Pilates"));

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => CreateAsync(Request(name)));

        Assert.Equal(ActivityService.DuplicateNameMessage, ex.Message);
    }

    [Fact]
    public async Task Create_MesmoNomeEmOutroCliente_Aceito()
    {
        await CreateAsync(Request("Pilates"), ClientB);

        var created = await CreateAsync(Request("Pilates"));

        Assert.Equal("Pilates", created.Name);
    }

    [Fact]
    public async Task Create_ResponsavelInativoOuDeOutroCliente_Recusado()
    {
        var inactive = await AddProfessionalAsync("Ana", isActive: false);
        var foreign = await AddProfessionalAsync("Bruno", clientId: ClientB);

        foreach (var professionalId in new[] { inactive.Id, foreign.Id, Guid.NewGuid() })
        {
            var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
                CreateAsync(Request(professionalId: professionalId)));
            Assert.Equal(ActivityService.InactiveProfessionalMessage, ex.Message);
        }

        await using var context = CreateContext();
        Assert.Empty(await context.Activities.ToListAsync());
    }

    // ---------------------------------------------------------------- edição

    [Fact]
    public async Task Update_AplicaAsMesmasValidacoes_ComOProprioNomeAceito()
    {
        await CreateAsync(Request("Pilates"));
        var massagem = await CreateAsync(Request("Massagem"));
        var inactive = await AddProfessionalAsync("Ana", isActive: false);

        await using (var context = CreateContext())
        {
            var service = CreateService(context);
            var duplicate = await Assert.ThrowsAsync<InvalidOperationException>(() =>
                service.UpdateAsync(massagem.Id, Request("PILATES")));
            Assert.Equal(ActivityService.DuplicateNameMessage, duplicate.Message);

            var duration = await Assert.ThrowsAsync<InvalidOperationException>(() =>
                service.UpdateAsync(massagem.Id, Request("Massagem", duration: 481)));
            Assert.Equal(ActivityService.DurationMessage, duration.Message);

            var professional = await Assert.ThrowsAsync<InvalidOperationException>(() =>
                service.UpdateAsync(massagem.Id, Request("Massagem", professionalId: inactive.Id)));
            Assert.Equal(ActivityService.InactiveProfessionalMessage, professional.Message);
        }

        await using (var context = CreateContext())
        {
            var updated = await CreateService(context).UpdateAsync(massagem.Id, Request("massagem", 50, 2));
            Assert.Equal("massagem", updated.Name);
            Assert.Equal(50, updated.DefaultDurationMinutes);
            Assert.Equal(2, updated.DefaultCapacity);
        }

        var audit = (await AuditsAsync(massagem.Id)).Last();
        Assert.Equal(AuditOperations.Update, audit.Operation);
        Assert.Equal("Massagem", JsonDocument.Parse(audit.PreviousValue!).RootElement.GetProperty("Name").GetString());
        Assert.Equal("massagem", JsonDocument.Parse(audit.NewValue!).RootElement.GetProperty("Name").GetString());
    }

    [Fact]
    public async Task AtividadeDeOutroCliente_ComoInexistente()
    {
        var other = await CreateAsync(Request("Yoga"), ClientB);
        await using var context = CreateContext();
        var service = CreateService(context);

        var ex = await Assert.ThrowsAsync<KeyNotFoundException>(() => service.GetByIdAsync(other.Id));
        Assert.Equal(ActivityService.NotFoundMessage, ex.Message);
        await Assert.ThrowsAsync<KeyNotFoundException>(() => service.UpdateAsync(other.Id, Request("Yoga")));
        await Assert.ThrowsAsync<KeyNotFoundException>(() => service.DeactivateAsync(other.Id));
        await Assert.ThrowsAsync<KeyNotFoundException>(() => service.ActivateAsync(other.Id));
        await Assert.ThrowsAsync<KeyNotFoundException>(() => service.PreviewProfessionalChangeAsync(other.Id, null));
    }

    // ---------------------------------------------------------------- desativação e reativação

    [Fact]
    public async Task DesativarEReativar_MantemOsDadosEAudita_RepetirNaoAudita()
    {
        var pilates = await CreateAsync(Request("Pilates"));
        await AddSlotAsync(pilates.Id, null, DayOfWeek.Monday, H(18), H(19));
        var student = await AddStudentAsync("aluno");
        await EnrollAsync(student.Id, pilates.Id, 2);
        await AddBookingAsync(pilates.Id, null, Today.AddDays(1), H(18), H(19), studentId: student.Id);

        await using (var context = CreateContext())
        {
            var service = CreateService(context);
            Assert.False((await service.DeactivateAsync(pilates.Id)).IsActive);
            Assert.False((await service.DeactivateAsync(pilates.Id)).IsActive);
        }

        await using (var context = CreateContext())
        {
            // Requisito 1.8: Horários, Matrículas e agendamentos continuam
            Assert.Single(await context.AvailableSlots.ToListAsync());
            Assert.Single(await context.StudentActivities.ToListAsync());
            Assert.Equal(SchedulingStatus.Scheduled, (await context.Schedulings.SingleAsync()).Status);

            var reactivated = await CreateService(context).ActivateAsync(pilates.Id);
            Assert.True(reactivated.IsActive);
        }

        var audits = await AuditsAsync(pilates.Id);
        Assert.Equal(
            new[] { AuditOperations.Create, AuditOperations.Deactivate, AuditOperations.Activate },
            audits.Select(a => a.Operation));
        Assert.Contains("\"IsActive\":true", audits[1].PreviousValue);
        Assert.Contains("\"IsActive\":false", audits[1].NewValue);
    }

    // ---------------------------------------------------------------- lista

    [Fact]
    public async Task GetList_TrazContagensEResponsavel_EFiltraPorSituacao()
    {
        var ana = await AddProfessionalAsync("Ana");
        var pilates = await CreateAsync(Request("Pilates", professionalId: ana.Id));
        var massagem = await CreateAsync(Request("Massagem"));
        await AddSlotAsync(pilates.Id, null, DayOfWeek.Monday, H(8), H(9));
        await AddSlotAsync(pilates.Id, null, DayOfWeek.Tuesday, H(8), H(9));
        await AddSlotAsync(massagem.Id, null, DayOfWeek.Monday, H(8), H(9));
        var active = await AddStudentAsync("ativo");
        var inactive = await AddStudentAsync("inativo", isActive: false);
        await EnrollAsync(active.Id, pilates.Id, 2);
        await EnrollAsync(inactive.Id, pilates.Id, 1);
        await EnrollAsync(active.Id, massagem.Id, 1);

        await using (var context = CreateContext())
            await CreateService(context).DeactivateAsync(massagem.Id);

        await using (var context = CreateContext())
        {
            var service = CreateService(context);
            var list = await service.GetListAsync(null);

            Assert.Equal(new[] { "Massagem", "Pilates" }, list.Select(a => a.Name));
            Assert.Equal(1, list[0].SlotCount);
            Assert.Equal(1, list[0].EnrolledStudents);
            Assert.Null(list[0].DefaultProfessionalName);
            Assert.Equal(2, list[1].SlotCount);
            Assert.Equal(1, list[1].EnrolledStudents);
            Assert.Equal("Ana", list[1].DefaultProfessionalName);

            Assert.Equal(new[] { "Pilates" }, (await service.GetListAsync(true)).Select(a => a.Name));
            Assert.Equal(new[] { "Massagem" }, (await service.GetListAsync(false)).Select(a => a.Name));
        }
    }

    // ---------------------------------------------------------------- troca do Responsável padrão

    [Fact]
    public async Task TrocaDoPadrao_AtualizaSoAsAulasFuturasDosHorariosSemResponsavelProprio()
    {
        var ana = await AddProfessionalAsync("Ana");
        var bruno = await AddProfessionalAsync("Bruno");
        var carla = await AddProfessionalAsync("Carla");
        var pilates = await CreateAsync(Request("Pilates", professionalId: ana.Id));
        var massagem = await CreateAsync(Request("Massagem"));

        await AddSlotAsync(pilates.Id, null, DayOfWeek.Monday, H(18), H(19));
        await AddSlotAsync(pilates.Id, null, DayOfWeek.Sunday, H(10), H(11));
        await AddSlotAsync(pilates.Id, carla.Id, DayOfWeek.Tuesday, H(18), H(19));
        await AddSlotAsync(massagem.Id, null, DayOfWeek.Monday, H(8), H(9));

        var nextMonday = await AddBookingAsync(pilates.Id, ana.Id, new DateTime(2026, 3, 16), H(18), H(19));
        var laterMonday = await AddBookingAsync(pilates.Id, ana.Id, new DateTime(2026, 3, 23), H(18), H(19));
        var todaySunday = await AddBookingAsync(pilates.Id, ana.Id, Today, H(10), H(11));
        var pastMonday = await AddBookingAsync(pilates.Id, ana.Id, new DateTime(2026, 3, 9), H(18), H(19));
        var cancelled = await AddBookingAsync(pilates.Id, ana.Id, new DateTime(2026, 3, 30), H(18), H(19),
            SchedulingStatus.Cancelled);
        var ownSlot = await AddBookingAsync(pilates.Id, carla.Id, new DateTime(2026, 3, 17), H(18), H(19));
        var otherActivity = await AddBookingAsync(massagem.Id, null, new DateTime(2026, 3, 16), H(8), H(9));

        await using (var context = CreateContext())
        {
            var preview = await CreateService(context).PreviewProfessionalChangeAsync(pilates.Id, bruno.Id);
            Assert.Equal(3, preview.AffectedBookings);
        }

        await using (var context = CreateContext())
        {
            var updated = await CreateService(context).UpdateAsync(pilates.Id, Request("Pilates", professionalId: bruno.Id));
            Assert.Equal(bruno.Id, updated.DefaultProfessionalId);
            Assert.Equal("Bruno", updated.DefaultProfessionalName);
        }

        await using (var context = CreateContext())
        {
            var byId = await context.Schedulings.ToDictionaryAsync(s => s.Id, s => s.ProfessionalId);
            Assert.Equal(bruno.Id, byId[nextMonday.Id]);
            Assert.Equal(bruno.Id, byId[laterMonday.Id]);
            Assert.Equal(bruno.Id, byId[todaySunday.Id]);
            Assert.Equal(ana.Id, byId[pastMonday.Id]);
            Assert.Equal(ana.Id, byId[cancelled.Id]);
            Assert.Equal(carla.Id, byId[ownSlot.Id]);
            Assert.Null(byId[otherActivity.Id]);
        }

        var audits = await AuditsAsync(pilates.Id);
        Assert.Equal(
            new[] { AuditOperations.Create, AuditOperations.Update, AuditOperations.ChangeProfessional },
            audits.Select(a => a.Operation));
        var change = audits[2];
        Assert.Equal(UserId, change.UserId);
        Assert.Equal("Ana", JsonDocument.Parse(change.PreviousValue!).RootElement.GetProperty("ProfessionalName").GetString());
        var newValue = JsonDocument.Parse(change.NewValue!).RootElement;
        Assert.Equal("Bruno", newValue.GetProperty("ProfessionalName").GetString());
        Assert.Equal(3, newValue.GetProperty("AffectedBookings").GetInt32());

        // Depois da troca, a prévia para o mesmo Profissional não tem nada a alterar
        await using (var context = CreateContext())
            Assert.Equal(0, (await CreateService(context).PreviewProfessionalChangeAsync(pilates.Id, bruno.Id)).AffectedBookings);
    }

    [Fact]
    public async Task TrocaDoPadraoParaNenhum_PassaAsAulasFuturasParaADefinir()
    {
        var ana = await AddProfessionalAsync("Ana");
        var pilates = await CreateAsync(Request("Pilates", professionalId: ana.Id));
        await AddSlotAsync(pilates.Id, null, DayOfWeek.Monday, H(18), H(19));
        var booking = await AddBookingAsync(pilates.Id, ana.Id, new DateTime(2026, 3, 16), H(18), H(19));

        await using (var context = CreateContext())
            Assert.Equal(1, (await CreateService(context).PreviewProfessionalChangeAsync(pilates.Id, null)).AffectedBookings);

        await using (var context = CreateContext())
            await CreateService(context).UpdateAsync(pilates.Id, Request("Pilates"));

        await using (var context = CreateContext())
            Assert.Null((await context.Schedulings.SingleAsync(s => s.Id == booking.Id)).ProfessionalId);
    }

    [Fact]
    public async Task TrocaDoPadrao_ComConflitoDeResponsavel_RecusadaSemAlterarNada()
    {
        var ana = await AddProfessionalAsync("Ana");
        var pilates = await CreateAsync(Request("Pilates"));
        var massagem = await CreateAsync(Request("Massagem"));
        await AddSlotAsync(pilates.Id, null, DayOfWeek.Monday, H(18), H(19));
        await AddSlotAsync(massagem.Id, ana.Id, DayOfWeek.Monday, H(18, 30), H(19, 20));
        var booking = await AddBookingAsync(pilates.Id, null, new DateTime(2026, 3, 16), H(18), H(19));

        await using (var context = CreateContext())
        {
            var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
                CreateService(context).UpdateAsync(pilates.Id, Request("Pilates", professionalId: ana.Id)));
            Assert.Equal("Ana já é responsável por Massagem 18:30–19:20 na segunda-feira", ex.Message);
        }

        await using (var context = CreateContext())
        {
            Assert.Null((await context.Activities.SingleAsync(a => a.Id == pilates.Id)).DefaultProfessionalId);
            Assert.Null((await context.Schedulings.SingleAsync(s => s.Id == booking.Id)).ProfessionalId);
        }

        Assert.Single(await AuditsAsync(pilates.Id));
    }

    // ---------------------------------------------------------------- Atividades do Aluno

    [Fact]
    public async Task GetMine_SoAtividadesAtivasComMatricula_ComUsoNaSemanaAtual()
    {
        var pilates = await CreateAsync(Request("Pilates", 50));
        var massagem = await CreateAsync(Request("Massagem", 30));
        var yoga = await CreateAsync(Request("Yoga"));
        await CreateAsync(Request("Depilação"));
        var student = await AddStudentAsync("aluno");
        var other = await AddStudentAsync("outro");
        await EnrollAsync(student.Id, pilates.Id, 2);
        await EnrollAsync(student.Id, massagem.Id, 1);
        await EnrollAsync(student.Id, yoga.Id, 3);
        await EnrollAsync(other.Id, pilates.Id, 1);

        await using (var context = CreateContext())
            await CreateService(context).DeactivateAsync(yoga.Id);

        await AddBookingAsync(pilates.Id, null, new DateTime(2026, 3, 10), H(8), H(9), studentId: student.Id);
        await AddBookingAsync(pilates.Id, null, new DateTime(2026, 3, 12), H(8), H(9), SchedulingStatus.Cancelled, student.Id);
        await AddBookingAsync(pilates.Id, null, new DateTime(2026, 3, 16), H(8), H(9), studentId: student.Id);
        await AddBookingAsync(pilates.Id, null, new DateTime(2026, 3, 11), H(8), H(9), studentId: other.Id);
        await AddBookingAsync(massagem.Id, null, Today, H(10), H(11), SchedulingStatus.Completed, student.Id);

        await using var ctx = CreateContext();
        var mine = await CreateService(ctx).GetMineAsync(student.Id);

        Assert.Equal(new[] { "Massagem", "Pilates" }, mine.Select(m => m.ActivityName));
        Assert.Equal(30, mine[0].DefaultDurationMinutes);
        Assert.Equal((1, 1, 0), (mine[0].WeeklyFrequency, mine[0].UsedThisWeek, mine[0].RemainingThisWeek));
        Assert.Equal(pilates.Id, mine[1].ActivityId);
        Assert.Equal((2, 1, 1), (mine[1].WeeklyFrequency, mine[1].UsedThisWeek, mine[1].RemainingThisWeek));
    }

    [Fact]
    public async Task GetMine_SemMatricula_ListaVazia()
    {
        await CreateAsync(Request("Pilates"));
        var student = await AddStudentAsync("aluno");

        await using var context = CreateContext();
        Assert.Empty(await CreateService(context).GetMineAsync(student.Id));
    }
}
