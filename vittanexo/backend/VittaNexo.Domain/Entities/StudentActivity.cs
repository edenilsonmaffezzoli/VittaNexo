namespace VittaNexo.Domain.Entities;

/// <summary>
/// Matrícula: vínculo do Aluno com uma Atividade, com a Frequência_Semanal (aulas por semana
/// que o Aluno pode agendar nessa Atividade). Uma por Aluno e Atividade.
/// </summary>
public class StudentActivity : ITenantOwned
{
    public const int MinWeeklyFrequency = 1;
    public const int MaxWeeklyFrequency = 14;

    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ClientId { get; set; }
    public Guid StudentId { get; set; }
    public Guid ActivityId { get; set; }

    /// <summary>Aulas por semana nesta Atividade: de 1 a 14.</summary>
    public int WeeklyFrequency { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // Relacionamentos
    public Student? Student { get; set; }
    public Activity? Activity { get; set; }
}
