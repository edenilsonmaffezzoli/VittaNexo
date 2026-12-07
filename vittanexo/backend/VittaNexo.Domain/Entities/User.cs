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

    /// <summary>
    /// Ligado quando o usuário entra com senha provisória e precisa criar uma senha nova
    /// antes de usar o sistema.
    /// </summary>
    public bool MustChangePassword { get; set; }

    /// <summary>
    /// Versão dos tokens do usuário. Incrementada a cada troca ou redefinição de senha;
    /// tokens emitidos com versão anterior deixam de valer.
    /// </summary>
    public int TokenVersion { get; set; }

    // Relacionamento com Student (para usuários com perfil STUDENT)
    public Student? Student { get; set; }
    public Guid? StudentId { get; set; }

    // Cliente ao qual o usuário pertence: preenchido para Client e Student, nulo para Admin (ADM)
    public Guid? ClientId { get; set; }
    public Client? Client { get; set; }
}

public enum UserRole
{
    Student = 1,
    /// <summary>ADM: dono da plataforma, gerencia os Clientes.</summary>
    Admin = 2,
    /// <summary>Cliente: estúdio ou profissional que assina o VittaNexo.</summary>
    Client = 3
}