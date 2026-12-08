namespace VittaNexo.Domain.Entities;

/// <summary>
/// Profissional que executa os atendimentos do Cliente. Não tem login.
/// Nunca é excluído: é desativado, e o histórico de agendamentos em que foi Responsável é mantido.
/// </summary>
public class Professional : ITenantOwned
{
    public const int NameMaxLength = 200;
    public const int PhoneMaxLength = 20;
    public const int EmailMaxLength = 200;

    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ClientId { get; set; }

    /// <summary>Nome (obrigatório, até 200 caracteres), único por Cliente sem diferenciar maiúsculas.</summary>
    public string Name { get; set; } = string.Empty;

    public string? Phone { get; set; }
    public string? Email { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }
}
