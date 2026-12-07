namespace VittaNexo.Application.DTOs;

public class StudentDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public int WeeklyFrequency { get; set; }
    public decimal MonthlyAmount { get; set; }
    public int DueDay { get; set; }
    public bool IsActive { get; set; }
    public string PaymentStatus { get; set; } = "Regular";
    public int UsedClassesThisWeek { get; set; }
    public int RemainingClassesThisWeek { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class CreateStudentRequest
{
    public string Name { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public int WeeklyFrequency { get; set; } = 2;
    public decimal MonthlyAmount { get; set; }
    public int DueDay { get; set; } = 10;
    public string Username { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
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
    public int WeeklyFrequency { get; set; }
    public decimal MonthlyAmount { get; set; }
    public int DueDay { get; set; }
    public bool IsActive { get; set; }
}