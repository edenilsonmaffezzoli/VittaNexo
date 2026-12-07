using VittaNexo.Application.Services;
using VittaNexo.Domain.Entities;

namespace VittaNexo.Tests.Unit;

public class DashboardCalculatorTests
{
    private static readonly DateOnly Hoje = new(2026, 5, 15);

    private static readonly IReadOnlyDictionary<Guid, int> SemAlunos = new Dictionary<Guid, int>();

    private static Client Cliente(string nome, bool ativo = true, int limite = 10) => new()
    {
        TradeName = nome,
        ContactName = "Responsável",
        Email = "contato@exemplo.com",
        MaxStudents = limite,
        PlanAmount = 100m,
        DueDay = 10,
        IsActive = ativo
    };

    private static ClientInvoice Fatura(Client cliente, int ano, int mes, decimal valor, DateOnly? pagaEm = null, decimal? valorPago = null) => new()
    {
        ClientId = cliente.Id,
        Year = ano,
        Month = mes,
        Amount = valor,
        DueDate = new DateOnly(ano, mes, cliente.DueDay),
        PaidAt = pagaEm,
        PaidAmount = pagaEm.HasValue ? valorPago ?? valor : null
    };

    [Fact]
    public void Build_SemDados_RetornaMesesZeradosEListasVazias()
    {
        var dto = DashboardCalculator.Build([], [], SemAlunos, Hoje, 6);

        Assert.Equal(0, dto.ActiveClients);
        Assert.Equal(0m, dto.ExpectedThisMonth);
        Assert.Equal(0m, dto.ReceivedThisMonth);
        Assert.Equal(0m, dto.OverdueAmount);
        Assert.Equal(0, dto.OverdueClients);
        Assert.Equal(6, dto.Revenue.Count);
        Assert.All(dto.Revenue, m => { Assert.Equal(0m, m.Expected); Assert.Equal(0m, m.Received); });
        Assert.Equal(0, dto.Situations.EmDia + dto.Situations.EmAberto + dto.Situations.Atrasado);
        Assert.Empty(dto.Usage);
        Assert.Empty(dto.Overdue);
    }

    [Theory]
    [InlineData(6)]
    [InlineData(12)]
    public void Build_PeriodoAtravessaAVirada_DoAno_DoMaisAntigoAoMesAtual(int meses)
    {
        var hoje = new DateOnly(2026, 2, 3);

        var dto = DashboardCalculator.Build([], [], SemAlunos, hoje, meses);

        Assert.Equal(meses, dto.Revenue.Count);
        var primeiro = new DateOnly(2026, 2, 1).AddMonths(-(meses - 1));
        for (var i = 0; i < meses; i++)
        {
            var esperado = primeiro.AddMonths(i);
            Assert.Equal(esperado.Year, dto.Revenue[i].Year);
            Assert.Equal(esperado.Month, dto.Revenue[i].Month);
        }
        Assert.Equal((2026, 2), (dto.Revenue[^1].Year, dto.Revenue[^1].Month));
        Assert.Equal((2025, 12), (dto.Revenue[^3].Year, dto.Revenue[^3].Month));
    }

    [Fact]
    public void Build_Receita_SomaPrevistoERecebidoPorMesEIgnoraForaDoPeriodo()
    {
        var a = Cliente("A");
        var b = Cliente("B");
        var faturas = new[]
        {
            Fatura(a, 2026, 5, 100m, new DateOnly(2026, 5, 5), 90m),
            Fatura(b, 2026, 5, 200m),
            Fatura(a, 2026, 4, 100m, new DateOnly(2026, 4, 10)),
            Fatura(a, 2025, 11, 999m) // fora dos 6 meses (dez/2025 a mai/2026)
        };

        var dto = DashboardCalculator.Build([a, b], faturas, SemAlunos, Hoje, 6);

        Assert.Equal(300m, dto.ExpectedThisMonth);
        Assert.Equal(90m, dto.ReceivedThisMonth);
        var abril = dto.Revenue.Single(m => m.Year == 2026 && m.Month == 4);
        Assert.Equal(100m, abril.Expected);
        Assert.Equal(100m, abril.Received);
        Assert.DoesNotContain(dto.Revenue, m => m.Expected == 999m);
        Assert.Equal(400m, dto.Revenue.Sum(m => m.Expected));
    }

    [Fact]
    public void Build_ClienteInativo_EntraNaReceitaMasNaoNasSituacoesUsoEAtrasos()
    {
        var ativo = Cliente("Ativo");
        var inativo = Cliente("Inativo", ativo: false);
        ativo.DueDay = 20; // vence depois de hoje: o Cliente ativo não está atrasado
        var faturas = new[]
        {
            Fatura(ativo, 2026, 5, 100m),
            Fatura(inativo, 2026, 4, 50m), // atrasada, mas do Cliente inativo
            Fatura(inativo, 2026, 5, 50m, new DateOnly(2026, 5, 1))
        };

        var dto = DashboardCalculator.Build([ativo, inativo], faturas, SemAlunos, Hoje, 6);

        Assert.Equal(1, dto.ActiveClients);
        Assert.Equal(150m, dto.ExpectedThisMonth);
        Assert.Equal(50m, dto.ReceivedThisMonth);
        Assert.Equal(50m, dto.Revenue.Single(m => m.Month == 4).Expected);
        Assert.Equal(0m, dto.OverdueAmount);
        Assert.Equal(0, dto.OverdueClients);
        Assert.Empty(dto.Overdue);
        Assert.Single(dto.Usage);
        Assert.Equal(1, dto.Situations.EmDia + dto.Situations.EmAberto + dto.Situations.Atrasado);
    }

    [Fact]
    public void Build_Situacoes_ContaCadaClienteAtivoUmaVez()
    {
        var emDia = Cliente("Em dia");
        var emAberto = Cliente("Em aberto");
        var atrasado = Cliente("Atrasado");
        emAberto.DueDay = 20; // vence 20/05, depois de hoje (15/05)
        var faturas = new[]
        {
            Fatura(emDia, 2026, 5, 100m, new DateOnly(2026, 5, 9)),
            Fatura(emAberto, 2026, 5, 100m),
            Fatura(atrasado, 2026, 5, 100m) // venceu 10/05
        };

        var dto = DashboardCalculator.Build([emDia, emAberto, atrasado], faturas, SemAlunos, Hoje, 6);

        Assert.Equal(1, dto.Situations.EmDia);
        Assert.Equal(1, dto.Situations.EmAberto);
        Assert.Equal(1, dto.Situations.Atrasado);
        Assert.Equal(1, dto.OverdueClients);
    }

    [Fact]
    public void Build_Atrasados_SomaValoresUsaFaturaMaisAntigaEOrdenaPorDias()
    {
        var recente = Cliente("Recente");
        var antigo = Cliente("Antigo");
        var faturas = new[]
        {
            Fatura(recente, 2026, 5, 100m),            // 5 dias (10/05)
            Fatura(antigo, 2026, 4, 80m),              // 35 dias (10/04)
            Fatura(antigo, 2026, 3, 70m),              // 66 dias (10/03), a mais antiga
            Fatura(antigo, 2026, 2, 60m, new DateOnly(2026, 2, 10))
        };

        var dto = DashboardCalculator.Build([recente, antigo], faturas, SemAlunos, Hoje, 6);

        Assert.Equal(["Antigo", "Recente"], dto.Overdue.Select(o => o.TradeName));
        Assert.Equal(150m, dto.Overdue[0].Amount);
        Assert.Equal(66, dto.Overdue[0].DaysOverdue);
        Assert.Equal(5, dto.Overdue[1].DaysOverdue);
        Assert.Equal(250m, dto.OverdueAmount);
        Assert.Equal(2, dto.OverdueClients);
    }

    [Fact]
    public void Build_VencimentoHoje_NaoEstaAtrasado()
    {
        var cliente = Cliente("Hoje");
        cliente.DueDay = 15;

        var dto = DashboardCalculator.Build([cliente], [Fatura(cliente, 2026, 5, 100m)], SemAlunos, Hoje, 6);

        Assert.Empty(dto.Overdue);
        Assert.Equal(1, dto.Situations.EmAberto);
    }

    [Fact]
    public void Build_Uso_OrdenaPorPercentualDecrescenteEDesempataPeloNome()
    {
        var cheio = Cliente("Cheio", limite: 10);
        var acima = Cliente("Acima", limite: 4);
        var metadeB = Cliente("Beta", limite: 20);
        var metadeA = Cliente("alfa", limite: 2);
        var vazio = Cliente("Vazio", limite: 3);
        var alunos = new Dictionary<Guid, int>
        {
            [cheio.Id] = 10,
            [acima.Id] = 5,
            [metadeB.Id] = 10,
            [metadeA.Id] = 1
        };

        var dto = DashboardCalculator.Build([vazio, metadeB, cheio, metadeA, acima], [], alunos, Hoje, 6);

        Assert.Equal(["Acima", "Cheio", "alfa", "Beta", "Vazio"], dto.Usage.Select(u => u.TradeName));
        Assert.Equal(125m, dto.Usage[0].Percent);
        Assert.Equal(0m, dto.Usage[^1].Percent);
        Assert.Equal(0, dto.Usage[^1].ActiveStudents);
        Assert.Equal(3, dto.Usage[^1].MaxStudents);
    }

    [Theory]
    [InlineData(1, 3, 33.3)]
    [InlineData(2, 3, 66.7)]
    [InlineData(1, 8, 12.5)]
    [InlineData(0, 5, 0)]
    public void UsagePercent_ArredondaParaUmaCasa(int alunos, int limite, double esperado)
    {
        Assert.Equal((decimal)esperado, DashboardCalculator.UsagePercent(alunos, limite));
    }

    [Theory]
    [InlineData(6, true)]
    [InlineData(12, true)]
    [InlineData(0, false)]
    [InlineData(3, false)]
    [InlineData(24, false)]
    public void IsValidPeriod_AceitaSo6Ou12(int meses, bool valido)
    {
        Assert.Equal(valido, DashboardCalculator.IsValidPeriod(meses));
    }
}
