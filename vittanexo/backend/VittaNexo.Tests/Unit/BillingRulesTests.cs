using VittaNexo.Application.Services;
using VittaNexo.Domain.Entities;

namespace VittaNexo.Tests.Unit;

public class BillingRulesTests
{
    private static readonly DateOnly Hoje = new(2026, 5, 15);

    // Relógio fixo para conferir a conversão de fuso
    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }

    private static ClientInvoice Fatura(DateOnly vencimento, DateOnly? pagaEm = null) => new()
    {
        Year = vencimento.Year,
        Month = vencimento.Month,
        Amount = 100m,
        DueDate = vencimento,
        PaidAt = pagaEm,
        PaidAmount = pagaEm.HasValue ? 100m : null
    };

    [Fact]
    public void Today_ConverteUtcParaSaoPaulo()
    {
        // 02:00 UTC de 01/03 ainda é 23:00 de 28/02 em São Paulo (UTC-3)
        var relogio = new FixedTimeProvider(new DateTimeOffset(2026, 3, 1, 2, 0, 0, TimeSpan.Zero));

        Assert.Equal(new DateOnly(2026, 2, 28), BillingRules.Today(relogio));
    }

    [Theory]
    [InlineData(2026, 2, 1)]
    [InlineData(2026, 2, 28)]
    [InlineData(2026, 12, 10)]
    public void DueDate_UsaDiaDeVencimentoDoMes(int ano, int mes, int dia)
    {
        Assert.Equal(new DateOnly(ano, mes, dia), BillingRules.DueDate(ano, mes, dia));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(29)]
    public void DueDate_DiaForaDoIntervalo_Lanca(int dia)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => BillingRules.DueDate(2026, 5, dia));
    }

    [Fact]
    public void InvoiceStatus_ComPagamento_EhPaga_MesmoVencida()
    {
        var status = BillingRules.InvoiceStatus(new DateOnly(2026, 4, 20), new DateOnly(2026, 4, 10), Hoje);

        Assert.Equal(ClientInvoiceStatus.Paga, status);
    }

    [Fact]
    public void InvoiceStatus_SemPagamento_VencimentoAntesDeHoje_EhAtrasada()
    {
        Assert.Equal(ClientInvoiceStatus.Atrasada, BillingRules.InvoiceStatus(null, Hoje.AddDays(-1), Hoje));
    }

    [Fact]
    public void InvoiceStatus_SemPagamento_VenceHoje_EhEmAberto()
    {
        Assert.Equal(ClientInvoiceStatus.EmAberto, BillingRules.InvoiceStatus(null, Hoje, Hoje));
    }

    [Fact]
    public void ClientSituation_SemFaturas_EhEmDia()
    {
        Assert.Equal(ClientFinancialSituation.EmDia, BillingRules.ClientSituation([], Hoje));
    }

    [Fact]
    public void ClientSituation_ComFaturaAtrasada_EhAtrasado()
    {
        var faturas = new[]
        {
            Fatura(new DateOnly(2026, 3, 10), pagaEm: new DateOnly(2026, 3, 10)),
            Fatura(new DateOnly(2026, 4, 10)),
            Fatura(new DateOnly(2026, 5, 20))
        };

        Assert.Equal(ClientFinancialSituation.Atrasado, BillingRules.ClientSituation(faturas, Hoje));
    }

    [Fact]
    public void ClientSituation_EmAbertoNoMesAtual_EhEmAberto()
    {
        var faturas = new[] { Fatura(new DateOnly(2026, 5, 20)) };

        Assert.Equal(ClientFinancialSituation.EmAberto, BillingRules.ClientSituation(faturas, Hoje));
    }

    [Fact]
    public void ClientSituation_SoEmAbertoEmMesFuturo_EhEmDia()
    {
        var faturas = new[]
        {
            Fatura(new DateOnly(2026, 5, 10), pagaEm: new DateOnly(2026, 5, 8)),
            Fatura(new DateOnly(2026, 6, 10))
        };

        Assert.Equal(ClientFinancialSituation.EmDia, BillingRules.ClientSituation(faturas, Hoje));
    }

    [Theory]
    [InlineData(2026, 5, 15, 0)]
    [InlineData(2026, 5, 20, 0)]
    [InlineData(2026, 5, 14, 1)]
    [InlineData(2026, 4, 10, 35)]
    public void DaysOverdue_ContaDiasCorridosDesdeOVencimento(int ano, int mes, int dia, int esperado)
    {
        Assert.Equal(esperado, BillingRules.DaysOverdue(new DateOnly(ano, mes, dia), Hoje));
    }
}
