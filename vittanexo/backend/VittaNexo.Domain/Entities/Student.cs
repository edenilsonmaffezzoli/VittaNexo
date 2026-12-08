namespace VittaNexo.Domain.Entities;

/// <summary>
/// Aluno do sistema.
/// </summary>
public class Student : ITenantOwned
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ClientId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public decimal MonthlyAmount { get; set; }
    public int DueDay { get; set; } = 10; // Dia de vencimento padrão
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }

    // Relacionamentos
    public User? User { get; set; }
    public Guid UserId { get; set; }
    public ICollection<Scheduling> Schedulings { get; set; } = new List<Scheduling>();
    public ICollection<MonthlyPayment> MonthlyPayments { get; set; } = new List<MonthlyPayment>();

    /// <summary>Matrículas nas Atividades, cada uma com a sua Frequência_Semanal.</summary>
    public ICollection<StudentActivity> Enrollments { get; set; } = new List<StudentActivity>();
}