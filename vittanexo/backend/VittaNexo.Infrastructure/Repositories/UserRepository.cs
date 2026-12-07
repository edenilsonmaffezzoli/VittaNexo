using Microsoft.EntityFrameworkCore;
using VittaNexo.Application.Interfaces;
using VittaNexo.Domain.Entities;
using VittaNexo.Infrastructure.Data;

namespace VittaNexo.Infrastructure.Repositories;

public class UserRepository : IUserRepository
{
    private readonly VittaNexoDbContext _context;

    public UserRepository(VittaNexoDbContext context)
    {
        _context = context;
    }

    // O Client não tem filtro global: vem carregado mesmo sem Cliente no contexto (login, ADM),
    // o que permite conferir se o Cliente do usuário está ativo.
    public async Task<User?> GetByIdAsync(Guid id)
    {
        return await _context.Users
            .Include(u => u.Student)
            .Include(u => u.Client)
            .FirstOrDefaultAsync(u => u.Id == id);
    }

    public async Task<User?> GetByUsernameAsync(string username)
    {
        return await _context.Users
            .Include(u => u.Student)
            .Include(u => u.Client)
            .FirstOrDefaultAsync(u => u.Username == username);
    }

    public async Task<IEnumerable<User>> GetAllAsync()
    {
        return await _context.Users
            .Include(u => u.Student)
            .ToListAsync();
    }

    public async Task<User> CreateAsync(User user)
    {
        _context.Users.Add(user);
        await _context.SaveChangesAsync();
        return user;
    }

    public async Task<User> UpdateAsync(User user)
    {
        _context.Users.Update(user);
        await _context.SaveChangesAsync();
        return user;
    }

    public async Task<bool> ExistsAsync(string username)
    {
        return await _context.Users.AnyAsync(u => u.Username == username);
    }
}