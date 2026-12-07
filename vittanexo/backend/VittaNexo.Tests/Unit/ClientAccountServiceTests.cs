using Moq;
using VittaNexo.Application.Interfaces;
using VittaNexo.Application.Services;
using VittaNexo.Domain.Entities;

namespace VittaNexo.Tests.Unit;

public class ClientAccountServiceTests
{
    // 15/03/2026 12:00 UTC = 09:00 em São Paulo
    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }

    private static readonly TimeProvider Clock = new FixedTimeProvider(new DateTimeOffset(2026, 3, 15, 12, 0, 0, TimeSpan.Zero));
    private static readonly Guid ClientId = Guid.NewGuid();

    private readonly Mock<IClientRepository> _clientRepoMock = new();
    private readonly Mock<IStudentRepository> _studentRepoMock = new();

    private ClientAccountService CreateService() =>
        new(_clientRepoMock.Object, _studentRepoMock.Object, Clock);

    private static ClientInvoice Invoice(int month, int dueDay, DateOnly? paidAt = null) => new()
    {
        ClientId = ClientId,
        Year = 2026,
        Month = month,
        Amount = 100m + month,
        DueDate = new DateOnly(2026, month, dueDay),
        PaidAt = paidAt,
        PaidAmount = paidAt.HasValue ? 100m + month : null
    };

    [Fact]
    public async Task GetAsync_ReturnsSituationUsageAndOnlyOpenOrOverdueInvoices()
    {
        _clientRepoMock.Setup(r => r.GetByIdAsync(ClientId))
            .ReturnsAsync(new Client { Id = ClientId, TradeName = "Studio Demo", MaxStudents = 50 });
        _clientRepoMock.Setup(r => r.GetInvoicesAsync(ClientId)).ReturnsAsync(new List<ClientInvoice>
        {
            Invoice(1, 10, paidAt: new DateOnly(2026, 1, 9)), // Paga
            Invoice(2, 10),                                    // Atrasada (venceu em 10/02)
            Invoice(3, 20)                                     // Em aberto (vence em 20/03)
        });
        _studentRepoMock.Setup(r => r.CountActiveForClientAsync(ClientId)).ReturnsAsync(12);

        var account = await CreateService().GetAsync(ClientId);

        Assert.NotNull(account);
        Assert.Equal("Studio Demo", account!.TradeName);
        Assert.Equal("Atrasado", account.Situation);
        Assert.Equal(12, account.ActiveStudents);
        Assert.Equal(50, account.MaxStudents);

        Assert.Collection(account.Invoices,
            overdue =>
            {
                Assert.Equal(2, overdue.Month);
                Assert.Equal("Atrasada", overdue.Status);
                Assert.Equal(33, overdue.DaysOverdue); // 10/02 a 15/03
                Assert.Equal(102m, overdue.Amount);
            },
            open =>
            {
                Assert.Equal(3, open.Month);
                Assert.Equal("EmAberto", open.Status);
                Assert.Equal(0, open.DaysOverdue);
            });
    }

    [Fact]
    public async Task GetAsync_ReturnsEmDiaWithoutInvoices_WhenAllPaid()
    {
        _clientRepoMock.Setup(r => r.GetByIdAsync(ClientId))
            .ReturnsAsync(new Client { Id = ClientId, TradeName = "Studio", MaxStudents = 5 });
        _clientRepoMock.Setup(r => r.GetInvoicesAsync(ClientId)).ReturnsAsync(new List<ClientInvoice>
        {
            Invoice(3, 10, paidAt: new DateOnly(2026, 3, 10))
        });

        var account = await CreateService().GetAsync(ClientId);

        Assert.Equal("EmDia", account!.Situation);
        Assert.Empty(account.Invoices);
    }

    [Fact]
    public async Task GetAsync_ReturnsNull_WhenClientDoesNotExist()
    {
        _clientRepoMock.Setup(r => r.GetByIdAsync(It.IsAny<Guid>())).ReturnsAsync((Client?)null);

        Assert.Null(await CreateService().GetAsync(ClientId));
    }
}
