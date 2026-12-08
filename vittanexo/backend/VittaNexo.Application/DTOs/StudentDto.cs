namespace VittaNexo.Application.DTOs;

public class StudentDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? Phone { get; set; }

    /// <summary>Soma das Frequências_Semanais das Matrículas em Atividades ativas.</summary>
    public int WeeklyFrequency { get; set; }

    public decimal MonthlyAmount { get; set; }
    public int DueDay { get; set; }
    public bool IsActive { get; set; }
    public string PaymentStatus { get; set; } = "Regular";
    /// <summary>Soma das aulas agendadas na Semana atual nas Matrículas em Atividades ativas.</summary>
    public int UsedClassesThisWeek { get; set; }

    /// <summary>Soma das aulas restantes na Semana atual nas Matrículas em Atividades ativas.</summary>
    public int RemainingClassesThisWeek { get; set; }

    public DateTime CreatedAt { get; set; }

    /// <summary>Matrículas do Aluno, inclusive em Atividades inativas, com o uso na Semana atual.</summary>
    public List<StudentEnrollmentDto> Enrollments { get; set; } = new();
}

/// <summary>Matrícula do Aluno numa Atividade, com o uso na Semana atual (segunda a domingo).</summary>
public class StudentEnrollmentDto
{
    public Guid ActivityId { get; set; }
    public string ActivityName { get; set; } = string.Empty;
    public bool ActivityIsActive { get; set; }
    public int WeeklyFrequency { get; set; }

    /// <summary>Agendamentos não cancelados do Aluno nesta Atividade na Semana atual.</summary>
    public int UsedThisWeek { get; set; }

    /// <summary>Frequência_Semanal menos as aulas usadas, nunca negativo.</summary>
    public int RemainingThisWeek { get; set; }
}

/// <summary>Matrícula pedida no cadastro ou na edição do Aluno.</summary>
public class EnrollmentRequest
{
    public Guid ActivityId { get; set; }

    /// <summary>Aulas por semana nesta Atividade: de 1 a 14.</summary>
    public int WeeklyFrequency { get; set; }
}

public class CreateStudentRequest
{
    public string Name { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public decimal MonthlyAmount { get; set; }
    public int DueDay { get; set; } = 10;
    public string Username { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;

    /// <summary>Matrículas do Aluno novo. Vazia ou nula: o Aluno fica sem Matrícula.</summary>
    public List<EnrollmentRequest>? Enrollments { get; set; }
}

/// <summary>Redefinição da senha de um Aluno pelo Cliente.</summary>
public class ResetPasswordRequest
{
    public string TemporaryPassword { get; set; } = string.Empty;
}

public class UpdateStudentRequest
{
    public string Name { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public decimal MonthlyAmount { get; set; }
    public int DueDay { get; set; }
    public bool IsActive { get; set; }

    /// <summary>
    /// Nova lista de Matrículas, que substitui a atual (3.1). Nula: as Matrículas ficam como estão.
    /// </summary>
    public List<EnrollmentRequest>? Enrollments { get; set; }
}
