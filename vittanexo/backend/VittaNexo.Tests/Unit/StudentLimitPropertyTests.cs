using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;
using Microsoft.EntityFrameworkCore;
using VittaNexo.Application.DTOs;
using VittaNexo.Application.Interfaces;
using VittaNexo.Application.Services;
using VittaNexo.Domain.Entities;
using VittaNexo.Infrastructure.Data;
using VittaNexo.Infrastructure.Repositories;

namespace VittaNexo.Tests.Unit;

/// <summary>
/// Teste de propriedade do limite de alunos do plano (StudentService com os repositórios reais
/// sobre o EF Core InMemory, para a contagem usar o CountActiveForClientAsync de verdade).
/// </summary>
public class StudentLimitPropertyTests
{
    // ---------- Especificação gerada ----------

    public enum OpKind { Cadastrar, Desativar, Reativar, EditarAtivo, EditarInativo }

    /// <param name="Kind">Operação do Cliente.</param>
    /// <param name="Target">Índice do Aluno alvo (módulo da quantidade de Alunos do Cliente no momento).</param>
    public sealed record Op(OpKind Kind, int Target)
    {
        public override string ToString() => Kind == OpKind.Cadastrar ? "Cadastrar" : $"{Kind}#{Target}";
    }

    /// <param name="Limit">Limite_de_Alunos do Cliente X.</param>
    /// <param name="InitialActive">Alunos ativos iniciais de X (pode passar do limite).</param>
    /// <param name="InitialInactive">Alunos inativos iniciais de X.</param>
    /// <param name="OtherActive">Alunos ativos de outro Cliente, que não podem contar para X.</param>
    public sealed record Scenario(int Limit, int InitialActive, int InitialInactive, int OtherActive, Op[] Ops)
    {
        public override string ToString() =>
            $"L={Limit}; ativos={InitialActive}; inativos={InitialInactive}; outroCliente={OtherActive}; " +
            $"ops=[{string.Join(", ", Ops.Select(o => o.ToString()))}]";
    }

    // Cadastrar pesa menos: cada cadastro aceito calcula um hash BCrypt (fator 12), que é lento
    // (pesos: Cadastrar 1, Desativar 2, Reativar 2, EditarAtivo 1, EditarInativo 1)
    private static readonly Gen<OpKind> OpKindGen = Gen.Elements(
        OpKind.Cadastrar,
        OpKind.Desativar, OpKind.Desativar,
        OpKind.Reativar, OpKind.Reativar,
        OpKind.EditarAtivo,
        OpKind.EditarInativo);

    private static readonly Gen<Op> OpGen =
        from kind in OpKindGen
        from target in Gen.Choose(0, 99)
        select new Op(kind, target);

    private static readonly Gen<Scenario> ScenarioGen =
        from limit in Gen.Choose(1, 10)
        from active in Gen.Choose(0, 12)
        from inactive in Gen.Choose(0, 5)
        from other in Gen.Choose(0, 5)
        from count in Gen.Choose(1, 15)
        from ops in OpGen.ArrayOf(count)
        select new Scenario(limit, active, inactive, other, ops);

    // ---------- Banco ----------

    private static VittaNexoDbContext CreateContext(string databaseName, Guid? clientId)
    {
        var options = new DbContextOptionsBuilder<VittaNexoDbContext>()
            .UseInMemoryDatabase(databaseName)
            .Options;
        return new VittaNexoDbContext(options, new FixedTenantContext(clientId));
    }

    private static Client NewClient(Guid id, int maxStudents) => new()
    {
        Id = id,
        TradeName = $"Estúdio {id:N}",
        ContactName = "Responsável",
        Email = $"{id:N}@teste.local",
        MaxStudents = maxStudents,
        PlanAmount = 100m,
        DueDay = 10
    };

    private static void AddStudent(VittaNexoDbContext context, Guid clientId, bool isActive)
    {
        var student = new Student
        {
            ClientId = clientId,
            Name = $"Aluno {Guid.NewGuid():N}",
            Email = $"{Guid.NewGuid():N}@teste.local",
            IsActive = isActive,
            WeeklyFrequency = 2,
            MonthlyAmount = 150m,
            DueDay = 10
        };
        var user = new User
        {
            Username = $"u{Guid.NewGuid():N}",
            PasswordHash = "hash",
            Role = UserRole.Student,
            ClientId = clientId,
            StudentId = student.Id
        };
        student.UserId = user.Id;
        context.Users.Add(user);
        context.Students.Add(student);
    }

    /// <summary>Grava sem Cliente no token: o ClientId explícito de cada registro é aceito (como no seed).</summary>
    private static async Task SeedAsync(string databaseName, Guid x, Guid other, Scenario scenario)
    {
        await using var context = CreateContext(databaseName, null);
        context.Clients.Add(NewClient(x, scenario.Limit));
        // O outro Cliente tem limite folgado; os alunos dele não podem pesar no limite de X
        context.Clients.Add(NewClient(other, 100));

        for (var i = 0; i < scenario.InitialActive; i++) AddStudent(context, x, true);
        for (var i = 0; i < scenario.InitialInactive; i++) AddStudent(context, x, false);
        for (var i = 0; i < scenario.OtherActive; i++) AddStudent(context, other, true);

        await context.SaveChangesAsync();
    }

    /// <summary>Estado atual de um Cliente, lido direto do banco sem filtro: (ativos, total).</summary>
    private static async Task<(int Active, int Total)> CountAsync(string databaseName, Guid clientId)
    {
        await using var context = CreateContext(databaseName, null);
        var students = context.Students.IgnoreQueryFilters().Where(s => s.ClientId == clientId);
        return (await students.CountAsync(s => s.IsActive), await students.CountAsync());
    }

    private static async Task<List<(Guid Id, bool IsActive)>> StudentsOfAsync(string databaseName, Guid clientId)
    {
        await using var context = CreateContext(databaseName, null);
        var rows = await context.Students.IgnoreQueryFilters()
            .Where(s => s.ClientId == clientId)
            .OrderBy(s => s.CreatedAt).ThenBy(s => s.Id)
            .Select(s => new { s.Id, s.IsActive })
            .ToListAsync();
        return rows.Select(r => (r.Id, r.IsActive)).ToList();
    }

    private static UpdateStudentRequest UpdateRequest(bool isActive) => new()
    {
        Name = "Aluno editado",
        Email = "editado@teste.local",
        WeeklyFrequency = 2,
        MonthlyAmount = 150m,
        DueDay = 10,
        IsActive = isActive
    };

    // ---------- Propriedade ----------

    private static async Task CheckLimitAsync(Scenario scenario)
    {
        var databaseName = Guid.NewGuid().ToString();
        var x = Guid.NewGuid();
        var other = Guid.NewGuid();
        await SeedAsync(databaseName, x, other, scenario);

        var ceiling = Math.Max(scenario.Limit, scenario.InitialActive);
        var (otherActive, otherTotal) = await CountAsync(databaseName, other);

        // Um contexto por "requisição" do Cliente X, como no escopo da API
        await using var context = CreateContext(databaseName, x);
        var service = new StudentService(
            new StudentRepository(context),
            new UserRepository(context),
            new MonthlyPaymentRepository(context),
            new SchedulingRepository(context),
            new AuditLogRepository(context),
            new ClientRepository(context),
            new FixedTenantContext(x),
            Guid.NewGuid(),
            "clientedemo");

        var created = 0;
        for (var step = 0; step < scenario.Ops.Length; step++)
        {
            var op = scenario.Ops[step];
            var (activeBefore, totalBefore) = await CountAsync(databaseName, x);
            var students = await StudentsOfAsync(databaseName, x);
            var where = $"passo {step} ({op}), ativos antes={activeBefore}";

            // Operações que podem acrescentar um Aluno ativo e por isso passam pelo limite
            bool addsActive;
            Func<Task> run;
            if (op.Kind == OpKind.Cadastrar)
            {
                addsActive = true;
                var n = created++;
                run = () => service.CreateAsync(new CreateStudentRequest
                {
                    Name = $"Novo {n}",
                    Email = $"novo{n}@teste.local",
                    WeeklyFrequency = 2,
                    MonthlyAmount = 150m,
                    DueDay = 10,
                    Username = $"novo{n}-{Guid.NewGuid():N}",
                    Password = "provisoria"
                });
            }
            else
            {
                if (students.Count == 0)
                    continue;
                var target = students[op.Target % students.Count];
                switch (op.Kind)
                {
                    case OpKind.Desativar:
                        addsActive = false;
                        run = () => service.DeactivateAsync(target.Id);
                        break;
                    case OpKind.Reativar:
                        addsActive = !target.IsActive;
                        run = () => service.ActivateAsync(target.Id);
                        break;
                    case OpKind.EditarAtivo:
                        addsActive = !target.IsActive;
                        run = () => service.UpdateAsync(target.Id, UpdateRequest(true));
                        break;
                    default:
                        addsActive = false;
                        run = () => service.UpdateAsync(target.Id, UpdateRequest(false));
                        break;
                }
            }

            var shouldRefuse = addsActive && activeBefore >= scenario.Limit;
            string? refusal = null;
            try
            {
                await run();
            }
            catch (InvalidOperationException ex)
            {
                refusal = ex.Message;
            }

            var (activeAfter, totalAfter) = await CountAsync(databaseName, x);

            if (shouldRefuse)
            {
                Assert.True(refusal == StudentService.StudentLimitReachedMessage,
                    $"{where}: esperava recusa por limite, obtido [{refusal ?? "aceita"}]");
                Assert.True(activeAfter == activeBefore && totalAfter == totalBefore,
                    $"{where}: operação recusada mudou os alunos (ativos {activeAfter}, total {totalAfter} de {totalBefore})");
            }
            else
            {
                // Toda recusa por limite acontece exatamente quando ativos >= L antes da operação
                Assert.True(refusal is null,
                    $"{where}: operação recusada sem estar no limite: [{refusal}]");
                Assert.True(activeAfter <= ceiling,
                    $"{where}: ativos depois={activeAfter} passou de max(L, ativos iniciais)={ceiling}");
            }

            // Alunos do outro Cliente não mudam
            Assert.Equal((otherActive, otherTotal), await CountAsync(databaseName, other));
        }
    }

    // Property 2: O Cliente nunca passa do limite de alunos
    // **Validates: Requirements 4.1, 4.2**
    [Property(MaxTest = 200)]
    public Property Property2_ClienteNuncaPassaDoLimiteDeAlunos()
    {
        return Prop.ForAll(Arb.From(ScenarioGen),
            scenario => CheckLimitAsync(scenario).GetAwaiter().GetResult());
    }
}
