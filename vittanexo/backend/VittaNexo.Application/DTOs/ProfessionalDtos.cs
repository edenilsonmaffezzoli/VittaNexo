namespace VittaNexo.Application.DTOs;

/// <summary>
/// Profissional do Cliente, com as Atividades ativas em que é Responsável_Padrão e a quantidade
/// de Horários de Atividades ativas em que é Responsável próprio.
/// </summary>
public class ProfessionalDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public bool IsActive { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }

    /// <summary>Atividades ativas em que o Profissional é Responsável_Padrão, por nome.</summary>
    public List<ProfessionalActivityDto> Activities { get; set; } = [];

    /// <summary>Horários de Atividades ativas em que o Profissional é Responsável próprio.</summary>
    public int SlotCount { get; set; }
}

public class ProfessionalActivityDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
}

/// <summary>Cadastro e edição de Profissional. Telefone e e-mail são opcionais.</summary>
public class SaveProfessionalRequest
{
    public string? Name { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }
}
