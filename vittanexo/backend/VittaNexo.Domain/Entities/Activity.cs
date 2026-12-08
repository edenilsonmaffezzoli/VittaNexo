namespace VittaNexo.Domain.Entities;

/// <summary>
/// Atividade oferecida pelo Cliente (por exemplo Pilates, Massagem). Cada Atividade tem a própria
/// grade de Horários, a Lotação_Padrão, a Duração_Padrão e um Responsável_Padrão opcional.
/// Nunca é excluída: é desativada.
/// </summary>
public class Activity : ITenantOwned
{
    public const int NameMaxLength = 100;
    public const int DescriptionMaxLength = 500;
    public const int MinDurationMinutes = 5;
    public const int MaxDurationMinutes = 480;
    public const int MinCapacity = 1;
    public const int MaxCapacity = 500;

    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ClientId { get; set; }

    /// <summary>Nome (obrigatório, até 100 caracteres), único por Cliente sem diferenciar maiúsculas.</summary>
    public string Name { get; set; } = string.Empty;

    public string? Description { get; set; }

    /// <summary>Duração sugerida, em minutos, para um novo Horário: de 5 a 480.</summary>
    public int DefaultDurationMinutes { get; set; } = 60;

    /// <summary>Lotação dos Horários sem lotação própria: de 1 a 500.</summary>
    public int DefaultCapacity { get; set; } = 1;

    /// <summary>Profissional dos Horários sem Responsável próprio. Nulo: "A definir".</summary>
    public Guid? DefaultProfessionalId { get; set; }

    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }

    // Relacionamentos
    public Professional? DefaultProfessional { get; set; }
}
