using System.Collections.Concurrent;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using VittaNexo.Application.DTOs;
using VittaNexo.Application.Services;
using VittaNexo.Domain.Entities;
using VittaNexo.Infrastructure.Data;

namespace VittaNexo.Tests.Integration;

/// <summary>Cliente semeado com o Usuário de perfil <c>Client</c>.</summary>
public sealed record SeededClient(Guid ClientId, Guid UserId, string Username, string Password);

/// <summary>Aluno semeado com o Usuário de perfil <c>Student</c>.</summary>
public sealed record SeededStudent(Guid StudentId, Guid UserId, Guid ClientId, string Username, string Password);

/// <summary>ADM semeado (perfil <c>Admin</c>, sem Cliente).</summary>
public sealed record SeededAdmin(Guid UserId, string Username, string Password);

/// <summary>
/// Sobe a API inteira em memória (TestServer) com o EF Core InMemory no lugar do PostgreSQL.
/// <list type="bullet">
/// <item>Ambiente "Testing": sem user-secrets (só carregados em Development) e sem seed de demonstração.</item>
/// <item>Jwt:Secret aleatório e connection string local fictícia; a factory recusa qualquer conexão do Supabase.</item>
/// <item>Banco InMemory exclusivo por instância da factory. Cada teste semeia os próprios dados com nomes únicos.</item>
/// </list>
/// Reutilizável pelos testes de perfis por rota (tarefa 3.4): use os métodos Seed*, <see cref="LoginAsync"/>
/// e <see cref="CreateClientWithToken"/>.
/// </summary>
public sealed class ApiFactory : WebApplicationFactory<Program>
{
    public const string DefaultPassword = "senha-teste-123";

    /// <summary>Opções JSON iguais às da API (camelCase, sem diferenciar maiúsculas na leitura).</summary>
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    // BCrypt com custo 12 é lento: o hash de cada senha é calculado uma vez por execução
    private static readonly ConcurrentDictionary<string, string> HashCache = new();

    private readonly string _databaseName = $"vittanexo-it-{Guid.NewGuid():N}";
    private readonly InMemoryDatabaseRoot _databaseRoot = new();
    private readonly string _jwtSecret = Convert.ToBase64String(RandomNumberGenerator.GetBytes(36)); // 48 caracteres

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");

        // UseSetting entra antes do código do Program ler a configuração (Jwt:Secret é lido antes do Build)
        builder.UseSetting("Jwt:Secret", _jwtSecret);
        builder.UseSetting("ConnectionStrings:DefaultConnection", "Host=localhost;Port=5432;Database=vittanexo_it_unused;Username=unused");
        builder.UseSetting("Seed:DemoData", "false");

        // Fontes adicionadas aqui têm prioridade sobre variáveis de ambiente e appsettings
        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:Secret"] = _jwtSecret,
                ["ConnectionStrings:DefaultConnection"] = "Host=localhost;Port=5432;Database=vittanexo_it_unused;Username=unused",
                ["Seed:DemoData"] = "false"
            });
        });

        builder.ConfigureServices((context, services) =>
        {
            // Trava de segurança: o host de testes nunca pode apontar para o banco de produção
            var connectionString = context.Configuration.GetConnectionString("DefaultConnection") ?? string.Empty;
            if (connectionString.Contains("supabase", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("O host de testes recebeu a connection string do Supabase. Testes abortados.");

            // Troca o Npgsql pelo InMemory (remove também as configurações acumuladas do AddDbContext original)
            services.RemoveAll<DbContextOptions<VittaNexoDbContext>>();
            services.RemoveAll<DbContextOptions>();
            services.RemoveAll<IDbContextOptionsConfiguration<VittaNexoDbContext>>();
            services.AddDbContext<VittaNexoDbContext>(options => options
                .UseInMemoryDatabase(_databaseName, _databaseRoot)
                .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning)));
        });
    }

    // ---------------------------------------------------------------- banco

    /// <summary>
    /// Executa uma ação com o DbContext da API, sem Cliente no contexto (como o seed):
    /// as tabelas do estúdio exigem <c>ClientId</c> explícito e as consultas delas precisam de IgnoreQueryFilters().
    /// </summary>
    public async Task UseDbAsync(Func<VittaNexoDbContext, Task> action)
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<VittaNexoDbContext>();
        if (!db.Database.IsInMemory())
            throw new InvalidOperationException("O DbContext dos testes de integração precisa ser o InMemory.");
        await action(db);
    }

    public async Task<T> UseDbAsync<T>(Func<VittaNexoDbContext, Task<T>> action)
    {
        T result = default!;
        // Corpo em bloco: a lambda tem de ser Func<_, Task>, senão cai de novo nesta sobrecarga
        Func<VittaNexoDbContext, Task> run = async db => { result = await action(db); };
        await UseDbAsync(run);
        return result;
    }

    private static string HashOf(string password) => HashCache.GetOrAdd(password, PasswordService.Hash);

    private static string UniqueName(string prefix) => $"{prefix}-{Guid.NewGuid():N}"[..(prefix.Length + 13)];

    public Task<SeededAdmin> SeedAdminAsync(string password = DefaultPassword) =>
        UseDbAsync(async db =>
        {
            var user = new User
            {
                Username = UniqueName("adm"),
                PasswordHash = HashOf(password),
                Role = UserRole.Admin
            };
            db.Users.Add(user);
            await db.SaveChangesAsync();
            return new SeededAdmin(user.Id, user.Username, password);
        });

    public Task<SeededClient> SeedClientAsync(
        bool isActive = true,
        bool mustChangePassword = false,
        string password = DefaultPassword,
        int maxStudents = 50) =>
        UseDbAsync(async db =>
        {
            var client = new Client
            {
                TradeName = UniqueName("Studio"),
                ContactName = "Responsável Teste",
                Email = "contato@teste.local",
                MaxStudents = maxStudents,
                PlanAmount = 99.90m,
                DueDay = 10,
                IsActive = isActive
            };
            var user = new User
            {
                Username = UniqueName("cli"),
                PasswordHash = HashOf(password),
                Role = UserRole.Client,
                ClientId = client.Id,
                MustChangePassword = mustChangePassword
            };
            db.Clients.Add(client);
            db.Users.Add(user);
            await db.SaveChangesAsync();
            return new SeededClient(client.Id, user.Id, user.Username, password);
        });

    public Task<SeededStudent> SeedStudentAsync(
        Guid clientId,
        bool mustChangePassword = false,
        string password = DefaultPassword,
        bool isActive = true) =>
        UseDbAsync(async db =>
        {
            var user = new User
            {
                Username = UniqueName("alu"),
                PasswordHash = HashOf(password),
                Role = UserRole.Student,
                ClientId = clientId,
                MustChangePassword = mustChangePassword,
                IsActive = isActive
            };
            var student = new Student
            {
                ClientId = clientId, // sem Cliente no contexto, o ClientId é obrigatório
                Name = "Aluno " + user.Username,
                Email = $"{user.Username}@teste.local",
                MonthlyAmount = 150m,
                UserId = user.Id,
                IsActive = isActive
            };
            user.StudentId = student.Id;
            db.Users.Add(user);
            db.Students.Add(student);
            await db.SaveChangesAsync();
            return new SeededStudent(student.Id, user.Id, clientId, user.Username, password);
        });

    /// <summary>Ativa ou desativa o Cliente direto no banco.</summary>
    public Task SetClientActiveAsync(Guid clientId, bool isActive) =>
        UseDbAsync(async db =>
        {
            var client = await db.Clients.SingleAsync(c => c.Id == clientId);
            client.IsActive = isActive;
            await db.SaveChangesAsync();
        });

    /// <summary>Define senha provisória direto no banco, pela mesma regra da API (<see cref="PasswordService.SetTemporary"/>).</summary>
    public Task SetTemporaryPasswordAsync(Guid userId, string temporaryPassword) =>
        UseDbAsync(async db =>
        {
            var user = await db.Users.SingleAsync(u => u.Id == userId);
            PasswordService.SetTemporary(user, temporaryPassword);
            await db.SaveChangesAsync();
        });

    public Task<User> GetUserAsync(Guid userId) =>
        UseDbAsync(db => db.Users.AsNoTracking().SingleAsync(u => u.Id == userId));

    // ---------------------------------------------------------------- HTTP

    public Task<HttpResponseMessage> PostLoginAsync(string username, string password) =>
        CreateClient().PostAsJsonAsync("/api/auth/login", new LoginRequest { Username = username, Password = password }, Json);

    /// <summary>Faz login e falha o teste se a API não responder 200.</summary>
    public async Task<LoginResponse> LoginAsync(string username, string password)
    {
        var response = await PostLoginAsync(username, password);
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, $"Login de {username} falhou: {(int)response.StatusCode} {body}");
        return JsonSerializer.Deserialize<LoginResponse>(body, Json)!;
    }

    public async Task<string> LoginTokenAsync(string username, string password) =>
        (await LoginAsync(username, password)).Token;

    /// <summary>HttpClient com o cabeçalho Authorization: Bearer.</summary>
    public HttpClient CreateClientWithToken(string token)
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    /// <summary>Lê o corpo de erro <c>{ code, message }</c>; campos ausentes voltam nulos.</summary>
    public static async Task<(string? Code, string? Message)> ReadErrorAsync(HttpResponseMessage response)
    {
        var text = await response.Content.ReadAsStringAsync();
        if (string.IsNullOrWhiteSpace(text))
            return (null, null);

        using var doc = JsonDocument.Parse(text);
        var root = doc.RootElement;
        string? Read(string name) =>
            root.ValueKind == JsonValueKind.Object && root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
                ? value.GetString()
                : null;
        return (Read("code"), Read("message"));
    }
}
