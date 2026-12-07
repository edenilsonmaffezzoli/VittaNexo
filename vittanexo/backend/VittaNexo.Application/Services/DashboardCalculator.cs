using VittaNexo.Application.DTOs;
using VittaNexo.Domain.Entities;

namespace VittaNexo.Application.Services;

/// <summary>
/// Monta o Painel do ADM a partir dos Clientes, das mensalidades da plataforma e da contagem
/// de alunos ativos. Função pura: a Data_Atual e o período chegam como parâmetros.
/// </summary>
/// <remarks>
/// Regra para Clientes inativos:
/// <list type="bullet">
/// <item>A receita (<c>revenue</c>, <c>expectedThisMonth</c> e <c>receivedThisMonth</c>) soma as
/// mensalidades de todos os Clientes, ativos ou não. Uma mensalidade gerada ou paga antes da
/// desativação continua sendo dinheiro previsto ou recebido naquele mês, e o histórico não muda
/// quando um Cliente é desativado.</item>
/// <item><c>situations</c>, <c>usage</c>, <c>overdue</c>, <c>overdueClients</c> e <c>overdueAmount</c>
/// consideram só os Clientes ativos. O valor em atraso é a soma da lista de atrasados, para o
/// cartão e a tabela do painel mostrarem o mesmo total.</item>
/// </list>
/// </remarks>
public static class DashboardCalculator
{
    /// <summary>Períodos aceitos pelo painel, em meses.</summary>
    public static readonly IReadOnlyList<int> AllowedPeriods = [6, 12];

    public static bool IsValidPeriod(int months) => AllowedPeriods.Contains(months);

    public static AdminDashboardDto Build(
        IEnumerable<Client> clients,
        IEnumerable<ClientInvoice> invoices,
        IReadOnlyDictionary<Guid, int> activeStudentsByClient,
        DateOnly today,
        int months)
    {
        ArgumentNullException.ThrowIfNull(clients);
        ArgumentNullException.ThrowIfNull(invoices);
        ArgumentNullException.ThrowIfNull(activeStudentsByClient);
        if (months < 1)
            throw new ArgumentOutOfRangeException(nameof(months), months, "O período deve ter ao menos um mês");

        var clientList = clients.ToList();
        var invoiceList = invoices.ToList();
        var activeClients = clientList.Where(c => c.IsActive).ToList();
        var invoicesByClient = invoiceList
            .GroupBy(i => i.ClientId)
            .ToDictionary(g => g.Key, g => g.ToList());

        var dto = new AdminDashboardDto
        {
            ActiveClients = activeClients.Count,
            Revenue = BuildRevenue(invoiceList, today, months)
        };

        var currentMonth = dto.Revenue[^1];
        dto.ExpectedThisMonth = currentMonth.Expected;
        dto.ReceivedThisMonth = currentMonth.Received;

        foreach (var client in activeClients)
        {
            var clientInvoices = invoicesByClient.TryGetValue(client.Id, out var list) ? list : [];
            var situation = BillingRules.ClientSituation(clientInvoices, today);

            switch (situation)
            {
                case ClientFinancialSituation.Atrasado:
                    dto.Situations.Atrasado++;
                    break;
                case ClientFinancialSituation.EmAberto:
                    dto.Situations.EmAberto++;
                    break;
                default:
                    dto.Situations.EmDia++;
                    break;
            }

            if (situation == ClientFinancialSituation.Atrasado)
            {
                var overdueInvoices = clientInvoices
                    .Where(i => BillingRules.InvoiceStatus(i, today) == ClientInvoiceStatus.Atrasada)
                    .ToList();
                var oldestDueDate = overdueInvoices.Min(i => i.DueDate);

                dto.Overdue.Add(new DashboardOverdueClientDto
                {
                    ClientId = client.Id,
                    TradeName = client.TradeName,
                    Amount = overdueInvoices.Sum(i => i.Amount),
                    DaysOverdue = BillingRules.DaysOverdue(oldestDueDate, today)
                });
            }

            var activeStudents = activeStudentsByClient.TryGetValue(client.Id, out var count) ? count : 0;
            dto.Usage.Add(new DashboardUsageDto
            {
                ClientId = client.Id,
                TradeName = client.TradeName,
                ActiveStudents = activeStudents,
                MaxStudents = client.MaxStudents,
                Percent = UsagePercent(activeStudents, client.MaxStudents)
            });
        }

        dto.Usage = dto.Usage
            .OrderByDescending(u => u.Percent)
            .ThenBy(u => u.TradeName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(u => u.ClientId)
            .ToList();

        dto.Overdue = dto.Overdue
            .OrderByDescending(o => o.DaysOverdue)
            .ThenBy(o => o.TradeName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(o => o.ClientId)
            .ToList();

        dto.OverdueClients = dto.Overdue.Count;
        dto.OverdueAmount = dto.Overdue.Sum(o => o.Amount);

        return dto;
    }

    /// <summary>Alunos ativos sobre o limite, em percentual com uma casa decimal.</summary>
    public static decimal UsagePercent(int activeStudents, int maxStudents)
    {
        if (maxStudents <= 0)
            return 0m;

        return Math.Round(activeStudents * 100m / maxStudents, 1, MidpointRounding.AwayFromZero);
    }

    /// <summary>Um item por mês do período, do mais antigo ao mês de hoje, inclusive os meses zerados.</summary>
    private static List<DashboardRevenueMonthDto> BuildRevenue(
        IReadOnlyCollection<ClientInvoice> invoices, DateOnly today, int months)
    {
        var totals = invoices
            .GroupBy(i => (i.Year, i.Month))
            .ToDictionary(
                g => g.Key,
                g => (Expected: g.Sum(i => i.Amount), Received: g.Sum(i => i.PaidAmount ?? 0m)));

        var firstMonth = new DateOnly(today.Year, today.Month, 1).AddMonths(-(months - 1));
        var revenue = new List<DashboardRevenueMonthDto>(months);
        for (var offset = 0; offset < months; offset++)
        {
            var month = firstMonth.AddMonths(offset);
            totals.TryGetValue((month.Year, month.Month), out var total);
            revenue.Add(new DashboardRevenueMonthDto
            {
                Year = month.Year,
                Month = month.Month,
                Expected = total.Expected,
                Received = total.Received
            });
        }

        return revenue;
    }
}
