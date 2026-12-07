using Microsoft.EntityFrameworkCore;
using Npgsql;
using VittaNexo.Application.Interfaces;
using VittaNexo.Domain.Entities;
using VittaNexo.Infrastructure.Data;

namespace VittaNexo.Infrastructure.Repositories;

public class ClientInvoiceRepository : IClientInvoiceRepository
{
    private readonly VittaNexoDbContext _context;

    public ClientInvoiceRepository(VittaNexoDbContext context)
    {
        _context = context;
    }

    public async Task<ClientInvoice?> GetByIdAsync(Guid id)
    {
        return await _context.ClientInvoices.FirstOrDefaultAsync(i => i.Id == id);
    }

    public async Task<ClientInvoice?> GetByClientYearMonthAsync(Guid clientId, int year, int month)
    {
        return await _context.ClientInvoices
            .FirstOrDefaultAsync(i => i.ClientId == clientId && i.Year == year && i.Month == month);
    }

    public async Task<IReadOnlyList<ClientInvoice>> GetByClientAsync(Guid clientId)
    {
        return await _context.ClientInvoices
            .Where(i => i.ClientId == clientId)
            .OrderByDescending(i => i.Year)
            .ThenByDescending(i => i.Month)
            .ToListAsync();
    }

    public async Task<IReadOnlyList<Client>> GetActiveClientsWithoutInvoiceAsync(int year, int month)
    {
        return await _context.Clients
            .Where(c => c.IsActive && !c.Invoices.Any(i => i.Year == year && i.Month == month))
            .OrderBy(c => c.TradeName)
            .ToListAsync();
    }

    public async Task<bool> TryAddAsync(ClientInvoice invoice)
    {
        _context.ClientInvoices.Add(invoice);
        try
        {
            await _context.SaveChangesAsync();
            return true;
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            // Outra requisição gravou a mesma mensalidade primeiro: tira a entidade do contexto
            // para não tentar gravá-la de novo no próximo SaveChanges.
            _context.Entry(invoice).State = EntityState.Detached;
            return false;
        }
    }

    public async Task<ClientInvoice> UpdateAsync(ClientInvoice invoice)
    {
        _context.ClientInvoices.Update(invoice);
        await _context.SaveChangesAsync();
        return invoice;
    }

    private static bool IsUniqueViolation(DbUpdateException ex) =>
        ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation };
}
