using Moq;
using VittaNexo.Application.DTOs;
using VittaNexo.Application.Interfaces;
using VittaNexo.Application.Services;
using VittaNexo.Domain.Entities;

namespace VittaNexo.Tests.Unit;

public class AvailableSlotServiceTests
{
    private readonly Mock<IAvailableSlotRepository> _slotRepoMock = new();
    private readonly Mock<IClientRepository> _clientRepoMock = new();
    private readonly Mock<ISchedulingRepository> _schedulingRepoMock = new();
    private readonly Mock<ITimeBlockRepository> _timeBlockRepoMock = new();
    private readonly Mock<IAuditLogRepository> _auditLogRepoMock = new();

    // Quarta, 9/12/2026, 12:00 em São Paulo (15:00 UTC).
    private static readonly DateTime UtcNow = new(2026, 12, 9, 15, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime Wednesday = new(2026, 12, 9);
    private static readonly Guid ClientId = Guid.NewGuid();

    private AvailableSlotService CreateService(Guid? clientId = null) => new(
        _slotRepoMock.Object,
        _clientRepoMock.Object,
        new FixedTenantContext(clientId ?? ClientId),
        _schedulingRepoMock.Object,
        _timeBlockRepoMock.Object,
        _auditLogRepoMock.Object,
        Guid.NewGuid(),
        "testclient",
        () => UtcNow);

    private Client GivenClient(int defaultSlotCapacity)
    {
        var client = new Client { Id = ClientId, TradeName = "Estúdio", DefaultSlotCapacity = defaultSlotCapacity };
        _clientRepoMock.Setup(r => r.GetByIdAsync(ClientId)).ReturnsAsync(client);
        _clientRepoMock.Setup(r => r.UpdateAsync(It.IsAny<Client>())).ReturnsAsync((Client c) => c);
        return client;
    }

    private static AvailableSlot Slot(int startHour, int? capacity = null) => new()
    {
        DayOfWeek = DayOfWeek.Wednesday,
        StartTime = TimeSpan.FromHours(startHour),
        EndTime = TimeSpan.FromHours(startHour + 1),
        Capacity = capacity
    };

    private static Scheduling Booking(int startHour, Guid? studentId = null, DateTime? date = null) => new()
    {
        StudentId = studentId ?? Guid.NewGuid(),
        ScheduledDate = date ?? Wednesday,
        StartTime = TimeSpan.FromHours(startHour),
        EndTime = TimeSpan.FromHours(startHour + 1),
        Status = SchedulingStatus.Scheduled
    };

    [Fact]
    public async Task CreateAsync_Rejects_OverlappingSlotOnSameDay()
    {
        _slotRepoMock.Setup(r => r.FindOverlapAsync(DayOfWeek.Wednesday, It.IsAny<TimeSpan>(), It.IsAny<TimeSpan>(), null))
            .ReturnsAsync(Slot(7));

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => CreateService().CreateAsync(new SaveAvailableSlotRequest
        {
            DayOfWeek = DayOfWeek.Wednesday,
            StartTime = new TimeSpan(7, 30, 0),
            EndTime = new TimeSpan(8, 30, 0)
        }));
        Assert.Contains("07:00–08:00", ex.Message);
    }

    [Theory]
    [InlineData(9, 8, null)]  // fim antes do início
    [InlineData(9, 10, 0)]    // lotação zero
    public async Task CreateAsync_Rejects_InvalidInput(int startHour, int endHour, int? capacity)
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() => CreateService().CreateAsync(new SaveAvailableSlotRequest
        {
            DayOfWeek = DayOfWeek.Monday,
            StartTime = TimeSpan.FromHours(startHour),
            EndTime = TimeSpan.FromHours(endHour),
            Capacity = capacity
        }));
        _slotRepoMock.Verify(r => r.CreateAsync(It.IsAny<AvailableSlot>()), Times.Never);
    }

    [Fact]
    public async Task GetDayAsync_ShowsRemainingSpots_UsingSlotCapacityFirstThenDefault()
    {
        var me = Guid.NewGuid();
        GivenClient(defaultSlotCapacity: 2);
        _slotRepoMock.Setup(r => r.GetByDayAsync(DayOfWeek.Wednesday)).ReturnsAsync(new[] { Slot(10), Slot(18, capacity: 4), Slot(19) });
        _schedulingRepoMock.Setup(r => r.GetActiveBetweenAsync(Wednesday, Wednesday)).ReturnsAsync(new[]
        {
            Booking(18), Booking(18, me), Booking(19), Booking(19)
        });
        _timeBlockRepoMock.Setup(r => r.GetByDayOfWeekAsync(DayOfWeek.Wednesday, true)).ReturnsAsync(Array.Empty<TimeBlock>());

        var day = await CreateService().GetDayAsync(Wednesday, me);

        var ten = day.Single(s => s.StartTime.Hours == 10);
        Assert.True(ten.IsPast);          // 10:00 já passou às 12:00
        Assert.False(ten.Available);

        var six = day.Single(s => s.StartTime.Hours == 18);
        Assert.Equal(4, six.Capacity);    // lotação do horário tem prioridade
        Assert.Equal(2, six.Remaining);
        Assert.True(six.BookedByMe);
        Assert.False(six.Available);      // o aluno já está neste horário

        var seven = day.Single(s => s.StartTime.Hours == 19);
        Assert.Equal(2, seven.Capacity);  // sem lotação própria: vale a padrão
        Assert.Equal(0, seven.Remaining);
        Assert.False(seven.Available);    // lotado
    }

    [Fact]
    public async Task GetGridAsync_ReportsFutureBookingsAndDaysOverCapacity()
    {
        // Há um dia com 3 alunos no horário de 18:00, acima da lotação 2: o estúdio precisa ser avisado.
        // Sem Cliente cadastrado para o token, vale a lotação padrão inicial.
        _slotRepoMock.Setup(r => r.GetAllAsync()).ReturnsAsync(new[] { Slot(18, capacity: 2) });
        var nextWeek = Wednesday.AddDays(7);
        _schedulingRepoMock.Setup(r => r.GetActiveBetweenAsync(Wednesday, null)).ReturnsAsync(new[]
        {
            Booking(18), Booking(18), Booking(18),
            Booking(18, date: nextWeek),
            Booking(7)                                    // outro horário: não conta
        });

        var grid = await CreateService().GetGridAsync();

        Assert.Equal(SlotCapacity.InitialDefault, grid.DefaultCapacity);
        var slot = Assert.Single(grid.Slots);
        Assert.Equal(4, slot.FutureBookings);
        Assert.Equal(3, slot.MaxOccupancy);
        Assert.Equal(1, slot.OverCapacityDays);
    }

    [Fact]
    public async Task GetGridAsync_UsesDefaultCapacityOfCurrentClient()
    {
        GivenClient(defaultSlotCapacity: 7);
        _slotRepoMock.Setup(r => r.GetAllAsync()).ReturnsAsync(new[] { Slot(18) });
        _schedulingRepoMock.Setup(r => r.GetActiveBetweenAsync(Wednesday, null)).ReturnsAsync(Array.Empty<Scheduling>());

        var grid = await CreateService().GetGridAsync();

        Assert.Equal(7, grid.DefaultCapacity);
        Assert.Equal(7, Assert.Single(grid.Slots).EffectiveCapacity);
    }

    [Fact]
    public async Task SetDefaultCapacityAsync_SavesOnCurrentClient_AndAudits()
    {
        var client = GivenClient(defaultSlotCapacity: 1);

        var result = await CreateService().SetDefaultCapacityAsync(5);

        Assert.Equal(5, result);
        Assert.Equal(5, client.DefaultSlotCapacity);
        _clientRepoMock.Verify(r => r.UpdateAsync(client), Times.Once);
        _auditLogRepoMock.Verify(r => r.CreateAsync(It.Is<AuditLog>(a =>
            a.EntityName == nameof(Client) && a.EntityId == ClientId
            && a.PreviousValue!.Contains("1") && a.NewValue!.Contains("5"))), Times.Once);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(501)]
    public async Task SetDefaultCapacityAsync_Rejects_OutOfRange(int capacity)
    {
        GivenClient(defaultSlotCapacity: 1);

        await Assert.ThrowsAsync<InvalidOperationException>(() => CreateService().SetDefaultCapacityAsync(capacity));
        _clientRepoMock.Verify(r => r.UpdateAsync(It.IsAny<Client>()), Times.Never);
    }

    [Fact]
    public async Task SetDefaultCapacityAsync_Rejects_WhenRequestHasNoClient()
    {
        var service = new AvailableSlotService(
            _slotRepoMock.Object, _clientRepoMock.Object, FixedTenantContext.None,
            _schedulingRepoMock.Object, _timeBlockRepoMock.Object, _auditLogRepoMock.Object,
            Guid.NewGuid(), "testadmin", () => UtcNow);

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.SetDefaultCapacityAsync(3));
        _clientRepoMock.Verify(r => r.UpdateAsync(It.IsAny<Client>()), Times.Never);
    }
}
