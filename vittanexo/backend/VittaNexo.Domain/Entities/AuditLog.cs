namespace VittaNexo.Domain.Entities;

/// <summary>
/// Log de auditoria.
/// </summary>
public class AuditLog
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public string Username { get; set; } = string.Empty;
    public string Operation { get; set; } = string.Empty;
    public string EntityName { get; set; } = string.Empty;
    public Guid? EntityId { get; set; }
    public string? PreviousValue { get; set; }
    public string? NewValue { get; set; }
    public string? IpAddress { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>
/// Operações de auditoria.
/// </summary>
public static class AuditOperations
{
    public const string Create = "CREATE";
    public const string Update = "UPDATE";
    public const string Delete = "DELETE";
    public const string Cancel = "CANCEL";
    public const string Transfer = "TRANSFER";
    public const string Login = "LOGIN";
    public const string Logout = "LOGOUT";
    public const string RegisterPayment = "REGISTER_PAYMENT";
    public const string UndoPayment = "UNDO_PAYMENT";
    public const string ChangePassword = "CHANGE_PASSWORD";
    public const string ResetPassword = "RESET_PASSWORD";
    public const string UpdateEnrollments = "UPDATE_ENROLLMENTS";
    public const string Activate = "ACTIVATE";
    public const string Deactivate = "DEACTIVATE";

    /// <summary>Troca de Responsável que alterou Aulas_Futuras (com a quantidade alterada).</summary>
    public const string ChangeProfessional = "CHANGE_PROFESSIONAL";
}