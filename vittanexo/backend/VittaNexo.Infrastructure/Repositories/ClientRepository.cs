using Microsoft.EntityFrameworkCore;
using Npgsql;
using VittaNexo.Application.Interfaces;
using VittaNexo.Domain.Entities;
using VittaNexo.Infrastructure.Data;

namespace VittaNexo.Infrastructure.Repositories;

public class ClientRepository : IClientRepository
{
    private readonly VittaNexoDbContext _context;

    public ClientRepository(VittaNexoDbContext context)
    {
        _context = context;
    }

    public async Task<Client?> GetByIdAsync(Guid id)
    {
        return await _context.Clients.FirstOrDefaultAsync(c => c.Id == id);
    }

    public async Task<Client> UpdateAsync(Client client)
    {
        _context.Clients.Update(client);
        await _context.SaveChangesAsync();
        return client;
    }

    public async Task<IReadOnlyList<ClientInvoice>> GetInvoicesAsync(Guid clientId)
    {
        return await _context.ClientInvoices
            .AsNoTracking()
            .Where(i => i.ClientId == clientId)
            .OrderBy(i => i.Year)
            .ThenBy(i => i.Month)
            .ToListAsync();
    }

    public async Task<bool> TryCreateWithUserAsync(Client client, User user)
    {
        _context.Clients.Add(client);
        _context.Users.Add(user);
        try
        {
            await _context.SaveChangesAsync();
            return true;
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            // Nome de usuário gravado por outra requisição: tira as entidades do contexto
            // para não tentar gravá-las de novo no próximo SaveChanges.
            _context.Entry(user).State = EntityState.Detached;
            _context.Entry(client).State = EntityState.Detached;
            return false;
        }
    }

    public async Task<IReadOnlyList<Client>> GetAllWithInvoicesAsync()
    {
        return await _context.Clients
            .AsNoTracking()
            .Include(c => c.Invoices)
            .ToListAsync();
    }

    public async Task<User?> GetClientUserAsync(Guid clientId)
    {
        return await _context.Users
            .FirstOrDefaultAsync(u => u.ClientId == clientId && u.Role == UserRole.Client);
    }

    public async Task<IReadOnlyDictionary<Guid, string>> GetClientUsernamesAsync()
    {
        var pairs = await _context.Users
            .AsNoTracking()
            .Where(u => u.Role == UserRole.Client && u.ClientId != null)
            .Select(u => new { ClientId = u.ClientId!.Value, u.Username })
            .ToListAsync();

        // D-7: um login por Cliente; se houver mais de um, vale o primeiro encontrado
        var result = new Dictionary<Guid, string>();
        foreach (var pair in pairs)
            result.TryAdd(pair.ClientId, pair.Username);
        return result;
    }

    private static bool IsUniqueViolation(DbUpdateException ex) =>
        ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation };
}
