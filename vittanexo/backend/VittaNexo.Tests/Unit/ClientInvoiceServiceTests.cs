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
/// Mensalidade da plataforma (Requisitos 3.6, 5.1 a 5.3, 5.5 a 5.8 e 16.2): geração do mês
/// só para Clientes ativos e sem duplicar, registro e desfazer pagamento com validação e auditoria.
/// </summary>
public class ClientInvoiceServiceTests
{
    // 01/04/2026 02:00 UTC = 31/03/2026 23:00 em São Paulo: a Data_Atual é 31/03/2026
    private static readonly DateOnly Hoje = new(2026, 3, 31);
    private static readonly TimeProvider Clock = new FixedTimeProvider(new DateTimeOffset(2026, 4, 1, 2, 0, 0, TimeSpan.Zero));

    private static readonly Guid AdminId = Guid.NewGuid();
    private const string AdminUsername = "usuarioadm";

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }

    private readonly string _databaseName = Guid.NewGuid().ToString();

    private VittaNexoDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<VittaNexoDbContext>().UseInMemoryDatabase(_databaseName).Options,
            FixedTenantContext.None);

    private static ClientInvoiceService CreateService(VittaNexoDbContext context) =>
        new(new ClientInvoiceRepository(context), new AuditLogRepository(context), Clock, AdminId, AdminUsername);

    private async Task<Client> AddClientAsync(bool isActive = true, decimal planAmount = 199.90m, int dueDay = 10)
    {
        await using var context = CreateContext();
        var client = new Client
        {
            TradeName = "Studio " + Guid.NewGuid().ToString("N")[..6],
            ContactName = "Responsável",
            Email = "studio@example.com",
            MaxStudents = 50,
            PlanAmount = planAmount,
            DueDay = dueDay,
            IsActive = isActive
        };
        context.Clients.Add(client);
        await context.SaveChangesAsync();
        return client;
    }

    private async Task<ClientInvoice> AddInvoiceAsync(Guid clientId, DateOnly? paidAt = null)
    {
        await using var context = CreateContext();
        var invoice = new ClientInvoice
        {
            ClientId = clientId,
            Year = 2026,
            Month = 3,
            Amount = 199.90m,
            DueDate = new DateOnly(2026, 3, 10),
            PaidAt = paidAt,
            PaidAmount = paidAt is null ? null : 199.90m,
            PaymentMethod = paidAt is null ? null : "Pix"
        };
        context.ClientInvoices.Add(invoice);
        await context.SaveChangesAsync();
        return invoice;
    }

    private static RegisterClientInvoicePaymentRequest ValidPayment() => new()
    {
        PaidAt = Hoje,
        PaidAmount = 199.90m,
        PaymentMethod = "Pix",
        Observation = "Pago via chave CNPJ"
    };

    // ---------- Geração do mês ----------

    [Fact]
    public async Task EnsureMonth_CriaSoParaClientesAtivos_ComPlanoEVencimentoVigentes()
    {
        var ativo = await AddClientAsync(planAmount: 250m, dueDay: 28);
        await AddClientAsync(isActive: false);

        await using var context = CreateContext();
        var created = await CreateService(context).EnsureMonthAsync(2026, 2);

        Assert.Equal(1, created);
        var invoice = await context.ClientInvoices.SingleAsync();
        Assert.Equal(ativo.Id, invoice.ClientId);
        Assert.Equal((2026, 2), (invoice.Year, invoice.Month));
        Assert.Equal(250m, invoice.Amount);
        Assert.Equal(new DateOnly(2026, 2, 28), invoice.DueDate);
        Assert.Null(invoice.PaidAt);
    }

    [Fact]
    public async Task EnsureMonth_ChamadasRepetidas_NaoDuplicamEMantemAsExistentes()
    {
        var cliente = await AddClientAsync();
        var existente = await AddInvoiceAsync(cliente.Id, paidAt: new DateOnly(2026, 3, 5));
        var outro = await AddClientAsync();

        await using (var context = CreateContext())
        {
            Assert.Equal(1, await CreateService(context).EnsureMonthAsync(2026, 3));
        }
        await using (var context = CreateContext())
        {
            Assert.Equal(0, await CreateService(context).EnsureMonthAsync(2026, 3));
        }

        await using var check = CreateContext();
        var faturas = await check.ClientInvoices.ToListAsync();
        Assert.Equal(2, faturas.Count);
        Assert.Single(faturas, f => f.ClientId == outro.Id);
        var mantida = Assert.Single(faturas, f => f.ClientId == cliente.Id);
        Assert.Equal(existente.Id, mantida.Id);
        Assert.Equal(new DateOnly(2026, 3, 5), mantida.PaidAt);
    }

    [Fact]
    public async Task EnsureCurrentMonth_UsaODiaDeHojeEmSaoPaulo()
    {
        await AddClientAsync();

        await using var context = CreateContext();
        var result = await CreateService(context).EnsureCurrentMonthAsync();

        Assert.Equal((2026, 3, 1), (result.Year, result.Month, result.Created));
        var invoice = await context.ClientInvoices.SingleAsync();
        Assert.Equal((2026, 3), (invoice.Year, invoice.Month));
    }

    [Fact]
    public async Task EnsureMonthForClient_CriaUmaVez_EIgnoraClienteInativo()
    {
        var ativo = await AddClientAsync();
        var inativo = await AddClientAsync(isActive: false);

        await using var context = CreateContext();
        var service = CreateService(context);

        Assert.True(await service.EnsureMonthForClientAsync(ativo, 2026, 3));
        Assert.False(await service.EnsureMonthForClientAsync(ativo, 2026, 3));
        Assert.False(await service.EnsureMonthForClientAsync(inativo, 2026, 3));
        Assert.Equal(1, await context.ClientInvoices.CountAsync());
    }

    // ---------- Registrar pagamento ----------

    [Fact]
    public async Task RegisterPayment_Valido_GravaPagamentoEAuditoria()
    {
        var cliente = await AddClientAsync();
        var invoice = await AddInvoiceAsync(cliente.Id);

        await using var context = CreateContext();
        var dto = await CreateService(context).RegisterPaymentAsync(invoice.Id, ValidPayment());

        Assert.Equal(nameof(ClientInvoiceStatus.Paga), dto.Status);
        Assert.Equal(cliente.Id, dto.ClientId);
        Assert.Equal(Hoje, dto.PaidAt);
        Assert.Equal(199.90m, dto.PaidAmount);
        Assert.Equal("Pix", dto.PaymentMethod);
        Assert.Equal(0, dto.DaysOverdue);

        await using var check = CreateContext();
        var saved = await check.ClientInvoices.SingleAsync();
        Assert.Equal(Hoje, saved.PaidAt);
        Assert.Equal("Pago via chave CNPJ", saved.Observation);

        var log = await check.AuditLogs.SingleAsync();
        Assert.Equal(AuditOperations.RegisterPayment, log.Operation);
        Assert.Equal(nameof(ClientInvoice), log.EntityName);
        Assert.Equal(invoice.Id, log.EntityId);
        Assert.Equal((AdminId, AdminUsername), (log.UserId, log.Username));
        Assert.Equal("Atrasada", Json(log.PreviousValue).GetProperty("Status").GetString());
        Assert.Equal(JsonValueKind.Null, Json(log.PreviousValue).GetProperty("PaidAt").ValueKind);
        Assert.Equal("Paga", Json(log.NewValue).GetProperty("Status").GetString());
        Assert.Equal(199.90m, Json(log.NewValue).GetProperty("PaidAmount").GetDecimal());
    }

    [Fact]
    public async Task RegisterPayment_MensalidadeJaPaga_Recusa()
    {
        var cliente = await AddClientAsync();
        var invoice = await AddInvoiceAsync(cliente.Id, paidAt: new DateOnly(2026, 3, 9));

        await using var context = CreateContext();
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => CreateService(context).RegisterPaymentAsync(invoice.Id, ValidPayment()));

        Assert.Equal("Mensalidade já está paga", ex.Message);
        Assert.Empty(await context.AuditLogs.ToListAsync());
    }

    public static TheoryData<decimal, int, string, string> PagamentosInvalidos => new()
    {
        { 0m, 0, "Pix", "O valor pago deve ser maior que zero" },
        { -10m, 0, "Pix", "O valor pago deve ser maior que zero" },
        { 100m, 1, "Pix", "A data do pagamento não pode ser futura" },
        { 100m, 0, "  ", "Informe a forma de pagamento" },
        { 100m, 0, new string('x', 51), "A forma de pagamento deve ter no máximo 50 caracteres" }
    };

    [Theory]
    [MemberData(nameof(PagamentosInvalidos))]
    public async Task RegisterPayment_DadosInvalidos_RecusaComAMensagemDoCampo(
        decimal valor, int diasDepoisDeHoje, string forma, string mensagem)
    {
        var cliente = await AddClientAsync();
        var invoice = await AddInvoiceAsync(cliente.Id);
        var request = new RegisterClientInvoicePaymentRequest
        {
            PaidAt = Hoje.AddDays(diasDepoisDeHoje),
            PaidAmount = valor,
            PaymentMethod = forma
        };

        await using var context = CreateContext();
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => CreateService(context).RegisterPaymentAsync(invoice.Id, request));

        Assert.Equal(mensagem, ex.Message);
        await using var check = CreateContext();
        Assert.Null((await check.ClientInvoices.SingleAsync()).PaidAt);
    }

    [Fact]
    public async Task RegisterPayment_SemData_Recusa()
    {
        var cliente = await AddClientAsync();
        var invoice = await AddInvoiceAsync(cliente.Id);
        var request = ValidPayment();
        request.PaidAt = null;

        await using var context = CreateContext();
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => CreateService(context).RegisterPaymentAsync(invoice.Id, request));

        Assert.Equal("Informe a data do pagamento", ex.Message);
    }

    [Fact]
    public async Task RegisterPayment_MensalidadeInexistente_LancaNaoEncontrada()
    {
        await using var context = CreateContext();
        var ex = await Assert.ThrowsAsync<KeyNotFoundException>(
            () => CreateService(context).RegisterPaymentAsync(Guid.NewGuid(), ValidPayment()));

        Assert.Equal("Mensalidade não encontrada", ex.Message);
    }

    // ---------- Desfazer pagamento ----------

    [Fact]
    public async Task UndoPayment_RemoveOPagamento_RecalculaASituacaoEAudita()
    {
        var cliente = await AddClientAsync();
        var invoice = await AddInvoiceAsync(cliente.Id);

        await using (var context = CreateContext())
        {
            await CreateService(context).RegisterPaymentAsync(invoice.Id, ValidPayment());
        }

        await using (var context = CreateContext())
        {
            var dto = await CreateService(context).UndoPaymentAsync(invoice.Id);

            // Venceu em 10/03 e hoje é 31/03: volta a ser Atrasada, com 21 dias de atraso
            Assert.Equal(nameof(ClientInvoiceStatus.Atrasada), dto.Status);
            Assert.Equal(21, dto.DaysOverdue);
            Assert.Null(dto.PaidAt);
        }

        await using var check = CreateContext();
        var saved = await check.ClientInvoices.SingleAsync();
        Assert.Null(saved.PaidAt);
        Assert.Null(saved.PaidAmount);
        Assert.Null(saved.PaymentMethod);
        Assert.Null(saved.Observation);
        Assert.Equal(199.90m, saved.Amount);
        Assert.Equal(new DateOnly(2026, 3, 10), saved.DueDate);

        var log = await check.AuditLogs.SingleAsync(a => a.Operation == AuditOperations.UndoPayment);
        Assert.Equal(nameof(ClientInvoice), log.EntityName);
        Assert.Equal(invoice.Id, log.EntityId);
        Assert.Equal(AdminId, log.UserId);
        Assert.Equal("Paga", Json(log.PreviousValue).GetProperty("Status").GetString());
        Assert.Equal("Atrasada", Json(log.NewValue).GetProperty("Status").GetString());
    }

    [Fact]
    public async Task UndoPayment_MensalidadeSemPagamento_Recusa()
    {
        var cliente = await AddClientAsync();
        var invoice = await AddInvoiceAsync(cliente.Id);

        await using var context = CreateContext();
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => CreateService(context).UndoPaymentAsync(invoice.Id));

        Assert.Equal("Mensalidade não está paga", ex.Message);
    }

    [Fact]
    public async Task UndoPayment_MensalidadeInexistente_LancaNaoEncontrada()
    {
        await using var context = CreateContext();
        await Assert.ThrowsAsync<KeyNotFoundException>(() => CreateService(context).UndoPaymentAsync(Guid.NewGuid()));
    }

    private static JsonElement Json(string? value) => JsonDocument.Parse(value!).RootElement;
}
