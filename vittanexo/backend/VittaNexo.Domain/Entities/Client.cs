namespace VittaNexo.Domain.Entities;

/// <summary>
/// Cliente do VittaNexo: estúdio ou profissional que assina a plataforma.
/// Tem um único usuário com perfil <see cref="UserRole.Client"/>.
/// </summary>
public class Client
{
    public const int TradeNameMaxLength = 200;
    public const int LegalNameMaxLength = 200;
    public const int DocumentMaxLength = 20;
    public const int ContactNameMaxLength = 200;
    public const int EmailMaxLength = 200;
    public const int PhoneMaxLength = 20;
    public const int CityMaxLength = 100;
    public const int StateLength = 2;
    public const int NotesMaxLength = 1000;

    public const int MinMaxStudents = 1;
    public const int MaxMaxStudents = 10000;
    public const int MinDueDay = 1;
    public const int MaxDueDay = 28;
    public const int MinSlotCapacity = 1;
    public const int MaxSlotCapacity = 500;

    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>Nome fantasia (obrigatório).</summary>
    public string TradeName { get; set; } = string.Empty;

    /// <summary>Razão social (opcional).</summary>
    public string? LegalName { get; set; }

    /// <summary>CPF ou CNPJ, só dígitos (opcional).</summary>
    public string? Document { get; set; }

    /// <summary>Nome do responsável (obrigatório).</summary>
    public string ContactName { get; set; } = string.Empty;

    public string Email { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public string? City { get; set; }

    /// <summary>UF com 2 letras (opcional).</summary>
    public string? State { get; set; }

    public string? Notes { get; set; }

    /// <summary>Limite de alunos ativos, de 1 a 10000.</summary>
    public int MaxStudents { get; set; }

    /// <summary>Valor mensal pago ao VittaNexo, maior ou igual a zero.</summary>
    public decimal PlanAmount { get; set; }

    /// <summary>Dia de vencimento da mensalidade da plataforma, de 1 a 28.</summary>
    public int DueDay { get; set; }

    /// <summary>Lotação usada pelos horários liberados que não têm lotação própria, de 1 a 500.</summary>
    public int DefaultSlotCapacity { get; set; } = 1;

    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }

    // Relacionamentos
    public ICollection<ClientInvoice> Invoices { get; set; } = new List<ClientInvoice>();
}
