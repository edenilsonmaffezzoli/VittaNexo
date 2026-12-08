using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using VittaNexo.Application.Interfaces;
using VittaNexo.Domain.Entities;

namespace VittaNexo.Infrastructure.Data;

public class VittaNexoDbContext : DbContext
{
    private readonly ITenantContext _tenantContext;

    /// <param name="tenantContext">
    /// Cliente da requisição. Sem contexto (design-time do dotnet-ef, testes de modelo),
    /// vale como Cliente nulo: as tabelas do estúdio não retornam registros.
    /// </param>
    public VittaNexoDbContext(DbContextOptions<VittaNexoDbContext> options, ITenantContext? tenantContext = null)
        : base(options)
    {
        _tenantContext = tenantContext ?? FixedTenantContext.None;
    }

    /// <summary>
    /// Cliente usado pelos filtros globais. O EF lê esta propriedade a cada consulta,
    /// por instância do contexto (o modelo em cache é o mesmo para todos os Clientes).
    /// </summary>
    private Guid? CurrentClientId => _tenantContext.ClientId;

    public DbSet<User> Users => Set<User>();
    public DbSet<Student> Students => Set<Student>();
    public DbSet<Scheduling> Schedulings => Set<Scheduling>();
    public DbSet<SchedulingSeries> SchedulingSeries => Set<SchedulingSeries>();
    public DbSet<TimeBlock> TimeBlocks => Set<TimeBlock>();
    public DbSet<MonthlyPayment> MonthlyPayments => Set<MonthlyPayment>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<AvailableSlot> AvailableSlots => Set<AvailableSlot>();
    public DbSet<SettingParameter> SettingParameters => Set<SettingParameter>();
    public DbSet<Client> Clients => Set<Client>();
    public DbSet<ClientInvoice> ClientInvoices => Set<ClientInvoice>();
    public DbSet<Activity> Activities => Set<Activity>();
    public DbSet<Professional> Professionals => Set<Professional>();
    public DbSet<StudentActivity> StudentActivities => Set<StudentActivity>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // O Npgsql recusa DateTime com Kind=Unspecified em colunas timestamptz.
        // Todo DateTime é tratado como UTC na entrada e na saída do banco.
        configurationBuilder.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>();
        configurationBuilder.Properties<DateTime?>().HaveConversion<NullableUtcDateTimeConverter>();
    }

    private sealed class UtcDateTimeConverter : ValueConverter<DateTime, DateTime>
    {
        public UtcDateTimeConverter() : base(
            v => v.Kind == DateTimeKind.Unspecified ? DateTime.SpecifyKind(v, DateTimeKind.Utc) : v.ToUniversalTime(),
            v => DateTime.SpecifyKind(v, DateTimeKind.Utc))
        { }
    }

    private sealed class NullableUtcDateTimeConverter : ValueConverter<DateTime?, DateTime?>
    {
        public NullableUtcDateTimeConverter() : base(
            v => v.HasValue
                ? (v.Value.Kind == DateTimeKind.Unspecified ? DateTime.SpecifyKind(v.Value, DateTimeKind.Utc) : v.Value.ToUniversalTime())
                : v,
            v => v.HasValue ? DateTime.SpecifyKind(v.Value, DateTimeKind.Utc) : v)
        { }
    }

    /// <summary>
    /// Schema próprio. No Supabase, o schema "public" é exposto pela Data API (REST) a quem tem
    /// a chave anon; tabelas fora dele ficam acessíveis só pela conexão Postgres do backend.
    /// </summary>
    public const string Schema = "vittanexo";

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.HasDefaultSchema(Schema);

        // User
        modelBuilder.Entity<User>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.Username).IsUnique();
            entity.Property(e => e.Username).HasMaxLength(100).IsRequired();
            entity.Property(e => e.PasswordHash).HasMaxLength(255).IsRequired();
            entity.Property(e => e.Role).HasConversion<int>();
            entity.Property(e => e.MustChangePassword).HasDefaultValue(false);
            entity.Property(e => e.TokenVersion).HasDefaultValue(0);
            // Nulo para o ADM; preenchido para o Cliente e para os Alunos
            entity.HasOne(e => e.Client).WithMany().HasForeignKey(e => e.ClientId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(e => e.ClientId);
        });

        // Client (estúdio ou profissional que assina o VittaNexo)
        modelBuilder.Entity<Client>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.TradeName).HasMaxLength(Client.TradeNameMaxLength).IsRequired();
            entity.Property(e => e.LegalName).HasMaxLength(Client.LegalNameMaxLength);
            entity.Property(e => e.Document).HasMaxLength(Client.DocumentMaxLength);
            entity.Property(e => e.ContactName).HasMaxLength(Client.ContactNameMaxLength).IsRequired();
            entity.Property(e => e.Email).HasMaxLength(Client.EmailMaxLength).IsRequired();
            entity.Property(e => e.Phone).HasMaxLength(Client.PhoneMaxLength);
            entity.Property(e => e.City).HasMaxLength(Client.CityMaxLength);
            entity.Property(e => e.State).HasMaxLength(Client.StateLength).IsFixedLength();
            entity.Property(e => e.Notes).HasMaxLength(Client.NotesMaxLength);
            entity.Property(e => e.PlanAmount).HasPrecision(10, 2);
            // IsActive (padrão true) tem o padrão na entidade.
            // Um default no banco faria o EF ignorar o valor false enviado no INSERT.
            // A lotação padrão dos horários passou para a Atividade (Activity.DefaultCapacity).
            entity.ToTable(t =>
            {
                t.HasCheckConstraint("CK_Clients_MaxStudents",
                    $"\"MaxStudents\" BETWEEN {Client.MinMaxStudents} AND {Client.MaxMaxStudents}");
                t.HasCheckConstraint("CK_Clients_PlanAmount", "\"PlanAmount\" >= 0");
                t.HasCheckConstraint("CK_Clients_DueDay",
                    $"\"DueDay\" BETWEEN {Client.MinDueDay} AND {Client.MaxDueDay}");
            });
        });

        // ClientInvoice (mensalidade da plataforma; situação calculada na leitura)
        modelBuilder.Entity<ClientInvoice>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => new { e.ClientId, e.Year, e.Month }).IsUnique();
            entity.Property(e => e.Amount).HasPrecision(10, 2);
            entity.Property(e => e.PaidAmount).HasPrecision(10, 2);
            entity.Property(e => e.PaymentMethod).HasMaxLength(ClientInvoice.PaymentMethodMaxLength);
            entity.Property(e => e.Observation).HasMaxLength(ClientInvoice.ObservationMaxLength);
            entity.HasOne(e => e.Client).WithMany(c => c.Invoices).HasForeignKey(e => e.ClientId)
                  .OnDelete(DeleteBehavior.Restrict);
            entity.ToTable(t =>
            {
                t.HasCheckConstraint("CK_ClientInvoices_Month", "\"Month\" BETWEEN 1 AND 12");
                t.HasCheckConstraint("CK_ClientInvoices_Amount", "\"Amount\" >= 0");
            });
        });

        // Student
        modelBuilder.Entity<Student>(entity =>
        {
            entity.HasKey(e => e.Id);
            ConfigureTenantOwned(entity);
            entity.Property(e => e.Name).HasMaxLength(200).IsRequired();
            entity.Property(e => e.Email).HasMaxLength(200).IsRequired();
            entity.Property(e => e.Phone).HasMaxLength(20);
            entity.Property(e => e.MonthlyAmount).HasPrecision(10, 2);
            entity.HasOne(e => e.User).WithOne(u => u.Student).HasForeignKey<Student>(e => e.UserId);
        });

        // Scheduling
        modelBuilder.Entity<Scheduling>(entity =>
        {
            entity.HasKey(e => e.Id);
            // O índice composto começa por ClientId e já atende às buscas por Cliente
            ConfigureTenantOwned(entity, createClientIndex: false);
            // Sobreposição do próprio Aluno vale entre todas as Atividades: o índice não inclui a Atividade
            entity.HasIndex(e => new { e.ScheduledDate, e.StartTime, e.EndTime, e.StudentId })
                  .HasFilter("\"Status\" <> 3")
                  .IsUnique();
            entity.HasIndex(e => new { e.ClientId, e.ActivityId, e.ScheduledDate });
            entity.HasIndex(e => e.ProfessionalId);
            entity.Property(e => e.Status).HasConversion<int>();
            entity.Property(e => e.Type).HasConversion<int>();
            entity.HasOne(e => e.Student).WithMany(s => s.Schedulings).HasForeignKey(e => e.StudentId);
            entity.HasOne(e => e.Activity).WithMany().HasForeignKey(e => e.ActivityId)
                  .OnDelete(DeleteBehavior.Restrict);
            // Responsável gravado na reserva; o Profissional é desativado, nunca apagado
            entity.HasOne(e => e.Professional).WithMany().HasForeignKey(e => e.ProfessionalId)
                  .OnDelete(DeleteBehavior.Restrict);
        });

        // SchedulingSeries
        modelBuilder.Entity<SchedulingSeries>(entity =>
        {
            entity.HasKey(e => e.Id);
            ConfigureTenantOwned(entity);
            entity.Property(e => e.DayOfWeek).HasConversion<int>();
            entity.HasOne(e => e.Student).WithMany().HasForeignKey(e => e.StudentId);
            entity.HasOne(e => e.Activity).WithMany().HasForeignKey(e => e.ActivityId)
                  .OnDelete(DeleteBehavior.Restrict);
            entity.HasMany(e => e.Occurrences).WithOne().HasForeignKey(o => o.SeriesId);
        });

        // TimeBlock (ActivityId nulo: o Bloqueio vale para o estúdio inteiro)
        modelBuilder.Entity<TimeBlock>(entity =>
        {
            entity.HasKey(e => e.Id);
            ConfigureTenantOwned(entity);
            entity.Property(e => e.DayOfWeek).HasConversion<int>();
            entity.Property(e => e.Reason).HasMaxLength(500);
            entity.HasOne(e => e.Activity).WithMany().HasForeignKey(e => e.ActivityId)
                  .IsRequired(false)
                  .OnDelete(DeleteBehavior.Restrict);
        });

        // AvailableSlot (grade semanal de horários liberados, por Atividade)
        modelBuilder.Entity<AvailableSlot>(entity =>
        {
            entity.HasKey(e => e.Id);
            // O índice composto começa por ClientId e já atende às buscas por Cliente
            ConfigureTenantOwned(entity, createClientIndex: false);
            entity.Property(e => e.DayOfWeek).HasConversion<int>();
            entity.HasIndex(e => new { e.ClientId, e.ActivityId, e.DayOfWeek, e.StartTime });
            entity.HasIndex(e => e.ProfessionalId);
            entity.HasOne(e => e.Activity).WithMany().HasForeignKey(e => e.ActivityId)
                  .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(e => e.Professional).WithMany().HasForeignKey(e => e.ProfessionalId)
                  .OnDelete(DeleteBehavior.Restrict);
        });

        // Activity (serviço do Cliente, com grade, lotação e duração próprias)
        modelBuilder.Entity<Activity>(entity =>
        {
            entity.HasKey(e => e.Id);
            // O índice composto começa por ClientId e já atende às buscas por Cliente.
            // O nome único por Cliente (sem diferenciar maiúsculas) é validado no serviço.
            ConfigureTenantOwned(entity, createClientIndex: false);
            entity.HasIndex(e => new { e.ClientId, e.IsActive });
            entity.Property(e => e.Name).HasMaxLength(Activity.NameMaxLength).IsRequired();
            entity.Property(e => e.Description).HasMaxLength(Activity.DescriptionMaxLength);
            // IsActive (padrão true), duração e lotação têm o padrão na entidade, sem default no banco
            entity.HasOne(e => e.DefaultProfessional).WithMany().HasForeignKey(e => e.DefaultProfessionalId)
                  .OnDelete(DeleteBehavior.Restrict);
            entity.ToTable(t =>
            {
                t.HasCheckConstraint("CK_Activities_DefaultDurationMinutes",
                    $"\"DefaultDurationMinutes\" BETWEEN {Activity.MinDurationMinutes} AND {Activity.MaxDurationMinutes}");
                t.HasCheckConstraint("CK_Activities_DefaultCapacity",
                    $"\"DefaultCapacity\" BETWEEN {Activity.MinCapacity} AND {Activity.MaxCapacity}");
            });
        });

        // Professional (quem executa os atendimentos; sem login)
        modelBuilder.Entity<Professional>(entity =>
        {
            entity.HasKey(e => e.Id);
            // O índice composto começa por ClientId e já atende às buscas por Cliente.
            // O nome único por Cliente (sem diferenciar maiúsculas) é validado no serviço.
            ConfigureTenantOwned(entity, createClientIndex: false);
            entity.HasIndex(e => new { e.ClientId, e.IsActive });
            entity.Property(e => e.Name).HasMaxLength(Professional.NameMaxLength).IsRequired();
            entity.Property(e => e.Phone).HasMaxLength(Professional.PhoneMaxLength);
            entity.Property(e => e.Email).HasMaxLength(Professional.EmailMaxLength);
        });

        // StudentActivity (Matrícula do Aluno numa Atividade)
        modelBuilder.Entity<StudentActivity>(entity =>
        {
            entity.HasKey(e => e.Id);
            ConfigureTenantOwned(entity);
            entity.HasIndex(e => new { e.StudentId, e.ActivityId }).IsUnique();
            entity.HasOne(e => e.Student).WithMany(s => s.Enrollments).HasForeignKey(e => e.StudentId)
                  .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(e => e.Activity).WithMany().HasForeignKey(e => e.ActivityId)
                  .OnDelete(DeleteBehavior.Restrict);
            entity.ToTable(t => t.HasCheckConstraint("CK_StudentActivities_WeeklyFrequency",
                $"\"WeeklyFrequency\" BETWEEN {StudentActivity.MinWeeklyFrequency} AND {StudentActivity.MaxWeeklyFrequency}"));
        });

        // SettingParameter
        modelBuilder.Entity<SettingParameter>(entity =>
        {
            entity.HasKey(e => e.Key);
            entity.Property(e => e.Key).HasMaxLength(100);
            entity.Property(e => e.Value).HasMaxLength(1000).IsRequired();
        });

        // MonthlyPayment
        modelBuilder.Entity<MonthlyPayment>(entity =>
        {
            entity.HasKey(e => e.Id);
            ConfigureTenantOwned(entity);
            entity.HasIndex(e => new { e.StudentId, e.Year, e.Month }).IsUnique();
            entity.Property(e => e.Amount).HasPrecision(10, 2);
            entity.Property(e => e.PaidAmount).HasPrecision(10, 2);
            entity.Property(e => e.Status).HasConversion<int>();
            entity.HasOne(e => e.Student).WithMany(s => s.MonthlyPayments).HasForeignKey(e => e.StudentId);
        });

        // AuditLog
        modelBuilder.Entity<AuditLog>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Username).HasMaxLength(100);
            entity.Property(e => e.Operation).HasMaxLength(50);
            entity.Property(e => e.EntityName).HasMaxLength(100);
            entity.Property(e => e.IpAddress).HasMaxLength(50);
            entity.HasIndex(e => e.CreatedAt);
            entity.HasIndex(e => new { e.EntityName, e.EntityId });
        });
    }

    /// <summary>
    /// Vínculo obrigatório com o Cliente dono do registro: FK para Clients (sem exclusão em cascata,
    /// o Cliente é desativado e nunca apagado), índice por ClientId e filtro global pelo Cliente do token.
    /// </summary>
    private void ConfigureTenantOwned<TEntity>(EntityTypeBuilder<TEntity> entity, bool createClientIndex = true)
        where TEntity : class, ITenantOwned
    {
        entity.Property(nameof(ITenantOwned.ClientId)).IsRequired();
        entity.HasOne<Client>().WithMany().HasForeignKey(nameof(ITenantOwned.ClientId))
              .OnDelete(DeleteBehavior.Restrict);
        if (createClientIndex)
            entity.HasIndex(nameof(ITenantOwned.ClientId));

        // Com CurrentClientId nulo (ADM, anônimo, seed) a comparação é falsa e nada é retornado.
        // As consultas agregadas do ADM usam IgnoreQueryFilters() em métodos específicos.
        entity.HasQueryFilter(e =>
            (Guid?)EF.Property<Guid>(e, nameof(ITenantOwned.ClientId)) == CurrentClientId);
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        ApplyTenantRules();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        ApplyTenantRules();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    /// <summary>
    /// Garante que nenhum registro do estúdio seja gravado no Cliente errado:
    /// <list type="bullet">
    /// <item>registro novo sem ClientId recebe o Cliente do token; sem Cliente no token, a gravação é recusada;</item>
    /// <item>registro novo, alterado ou excluído de outro Cliente é recusado quando há Cliente no token;</item>
    /// <item>o ClientId de um registro existente nunca muda.</item>
    /// </list>
    /// Sem Cliente no token (seed, rotinas do sistema), o ClientId tem de vir preenchido explicitamente.
    /// </summary>
    private void ApplyTenantRules()
    {
        var currentClientId = CurrentClientId;

        foreach (var entry in ChangeTracker.Entries<ITenantOwned>())
        {
            var entityName = entry.Metadata.ClrType.Name;

            switch (entry.State)
            {
                case EntityState.Added:
                    if (entry.Entity.ClientId == Guid.Empty)
                    {
                        if (currentClientId is null)
                            throw new InvalidOperationException(
                                $"Não é possível gravar {entityName} sem Cliente.");
                        entry.Entity.ClientId = currentClientId.Value;
                    }
                    else if (currentClientId is not null && entry.Entity.ClientId != currentClientId.Value)
                    {
                        throw new InvalidOperationException(
                            $"Não é possível gravar {entityName} de outro Cliente.");
                    }
                    break;

                case EntityState.Modified:
                case EntityState.Deleted:
                    var clientIdProperty = entry.Property(nameof(ITenantOwned.ClientId));
                    var originalClientId = (Guid)clientIdProperty.OriginalValue!;
                    if (entry.Entity.ClientId != originalClientId)
                        throw new InvalidOperationException(
                            $"Não é possível mudar o Cliente de {entityName}.");
                    if (currentClientId is not null && originalClientId != currentClientId.Value)
                        throw new InvalidOperationException(
                            $"Não é possível alterar {entityName} de outro Cliente.");
                    break;
            }
        }
    }
}