namespace VittaNexo.Domain.Entities;

/// <summary>
/// Usuário do sistema.
/// </summary>
public class User
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Username { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public UserRole Role { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }

    // Relacionamento com Student (para usuários com perfil STUDENT)
    public Student? Student { get; set; }
    public Guid? StudentId { get; set; }
}

public enum UserRole
{
    Student = 1,
    Admin = 2
}