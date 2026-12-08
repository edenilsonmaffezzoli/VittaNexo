namespace VittaNexo.Application.DTOs;

/// <summary>
/// Atividade do Cliente, com o nome do Responsável_Padrão, a quantidade de Horários da grade
/// e a quantidade de Alunos ativos matriculados.
/// </summary>
public class ActivityDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public int DefaultDurationMinutes { get; set; }
    public int DefaultCapacity { get; set; }
    public Guid? DefaultProfessionalId { get; set; }

    /// <summary>Nome do Responsável_Padrão; nulo quando não há ("A definir").</summary>
    public string? DefaultProfessionalName { get; set; }

    public bool IsActive { get; set; }

    /// <summary>Horários da grade semanal da Atividade.</summary>
    public int SlotCount { get; set; }

    /// <summary>Alunos ativos com Matrícula na Atividade.</summary>
    public int EnrolledStudents { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
}

/// <summary>Cadastro e edição de Atividade. Descrição e Responsável_Padrão são opcionais.</summary>
public class SaveActivityRequest
{
    public string? Name { get; set; }
    public string? Description { get; set; }
    public int? DefaultDurationMinutes { get; set; }
    public int? DefaultCapacity { get; set; }
    public Guid? DefaultProfessionalId { get; set; }
}

/// <summary>Prévia da troca do Responsável_Padrão: quantas Aulas_Futuras passam para o novo Responsável (5.4).</summary>
public class ProfessionalChangePreviewDto
{
    public int AffectedBookings { get; set; }
}

/// <summary>Atividade ativa em que o Aluno tem Matrícula, com o uso na Semana atual (7.1).</summary>
public class MyActivityDto
{
    public Guid ActivityId { get; set; }
    public string ActivityName { get; set; } = string.Empty;
    public string? Description { get; set; }
    public int DefaultDurationMinutes { get; set; }
    public int WeeklyFrequency { get; set; }
    public int UsedThisWeek { get; set; }
    public int RemainingThisWeek { get; set; }
}
