using Microsoft.EntityFrameworkCore;
using VittaNexo.Application.Interfaces;
using VittaNexo.Domain.Entities;
using VittaNexo.Infrastructure.Data;

namespace VittaNexo.Infrastructure.Repositories;

public class AdminDashboardReadRepository : IAdminDashboardReadRepository
{
    private readonly VittaNexoDbContext _context;

    public AdminDashboardReadRepository(VittaNexoDbContext context)
    {
        _context = context;
    }

    public async Task<IReadOnlyList<Client>> GetAllClientsAsync()
    {
        return await _context.Clients.AsNoTracking().ToListAsync();
    }

    public async Task<IReadOnlyList<ClientInvoice>> GetAllInvoicesAsync()
    {
        return await _context.ClientInvoices.AsNoTracking().ToListAsync();
    }
}
