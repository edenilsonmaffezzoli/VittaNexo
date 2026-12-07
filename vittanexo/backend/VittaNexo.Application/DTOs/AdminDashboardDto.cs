namespace VittaNexo.Application.DTOs;

/// <summary>Indicadores e séries do Painel do ADM.</summary>
public class AdminDashboardDto
{
    /// <summary>Quantidade de Clientes ativos.</summary>
    public int ActiveClients { get; set; }

    /// <summary>Soma dos valores pagos das mensalidades do mês da Data_Atual.</summary>
    public decimal ReceivedThisMonth { get; set; }

    /// <summary>Soma dos valores das mensalidades do mês da Data_Atual.</summary>
    public decimal ExpectedThisMonth { get; set; }

    /// <summary>Soma dos valores das mensalidades atrasadas dos Clientes ativos.</summary>
    public decimal OverdueAmount { get; set; }

    /// <summary>Quantidade de Clientes ativos com situação financeira Atrasado.</summary>
    public int OverdueClients { get; set; }

    /// <summary>Um item por mês do período, do mais antigo para o mês da Data_Atual.</summary>
    public List<DashboardRevenueMonthDto> Revenue { get; set; } = new();

    /// <summary>Clientes ativos em cada situação financeira.</summary>
    public DashboardSituationsDto Situations { get; set; } = new();

    /// <summary>Uso do limite de alunos dos Clientes ativos, do maior percentual para o menor.</summary>
    public List<DashboardUsageDto> Usage { get; set; } = new();

    /// <summary>Clientes ativos em atraso, do maior número de dias de atraso para o menor.</summary>
    public List<DashboardOverdueClientDto> Overdue { get; set; } = new();
}

public class DashboardRevenueMonthDto
{
    public int Year { get; set; }
    public int Month { get; set; }
    public decimal Expected { get; set; }
    public decimal Received { get; set; }
}

public class DashboardSituationsDto
{
    public int EmDia { get; set; }
    public int EmAberto { get; set; }
    public int Atrasado { get; set; }
}

public class DashboardUsageDto
{
    public Guid ClientId { get; set; }
    public string TradeName { get; set; } = string.Empty;
    public int ActiveStudents { get; set; }
    public int MaxStudents { get; set; }

    /// <summary>Alunos ativos sobre o limite, em percentual com uma casa decimal.</summary>
    public decimal Percent { get; set; }
}

public class DashboardOverdueClientDto
{
    public Guid ClientId { get; set; }
    public string TradeName { get; set; } = string.Empty;

    /// <summary>Soma dos valores das mensalidades atrasadas do Cliente.</summary>
    public decimal Amount { get; set; }

    /// <summary>Dias de atraso da mensalidade atrasada mais antiga.</summary>
    public int DaysOverdue { get; set; }
}
