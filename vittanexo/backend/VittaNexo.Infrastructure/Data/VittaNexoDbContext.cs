using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using VittaNexo.Domain.Entities;

namespace VittaNexo.Infrastructure.Data;

public class VittaNexoDbContext : DbContext
{
    public VittaNexoDbContext(DbContextOptions<VittaNexoDbContext> options) : base(options) { }

    public DbSet<User> Users => Set<User>();
    public DbSet<Student> Students => Set<Student>();
    public DbSet<Scheduling> Schedulings => Set<Scheduling>();
    public DbSet<SchedulingSeries> SchedulingSeries => Set<SchedulingSeries>();
    public DbSet<TimeBlock> TimeBlocks => Set<TimeBlock>();
    public DbSet<MonthlyPayment> MonthlyPayments => Set<MonthlyPayment>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<AvailableSlot> AvailableSlots => Set<AvailableSlot>();
    public DbSet<SettingParameter> SettingParameters => Set<SettingParameter>();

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
        });

        // Student
        modelBuilder.Entity<Student>(entity =>
        {
            entity.HasKey(e => e.Id);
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
            entity.HasIndex(e => new { e.ScheduledDate, e.StartTime, e.EndTime, e.StudentId })
                  .HasFilter("\"Status\" <> 3")
                  .IsUnique();
            entity.Property(e => e.Status).HasConversion<int>();
            entity.Property(e => e.Type).HasConversion<int>();
            entity.HasOne(e => e.Student).WithMany(s => s.Schedulings).HasForeignKey(e => e.StudentId);
        });

        // SchedulingSeries
        modelBuilder.Entity<SchedulingSeries>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.DayOfWeek).HasConversion<int>();
            entity.HasOne(e => e.Student).WithMany().HasForeignKey(e => e.StudentId);
            entity.HasMany(e => e.Occurrences).WithOne().HasForeignKey(o => o.SeriesId);
        });

        // TimeBlock
        modelBuilder.Entity<TimeBlock>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.DayOfWeek).HasConversion<int>();
            entity.Property(e => e.Reason).HasMaxLength(500);
        });

        // AvailableSlot (grade semanal de horários liberados)
        modelBuilder.Entity<AvailableSlot>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.DayOfWeek).HasConversion<int>();
            entity.HasIndex(e => new { e.DayOfWeek, e.StartTime });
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
}