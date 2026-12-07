namespace VittaNexo.Application.DTOs;

/// <summary>
/// Dados_do_Cliente enviados pelo ADM no cadastro e na edição.
/// Os campos numéricos são anuláveis para distinguir "não informado" (400 com a mensagem do campo)
/// de um valor fora do intervalo.
/// </summary>
public class ClientDataRequest
{
    /// <summary>Nome fantasia (obrigatório, até 200 caracteres).</summary>
    public string? TradeName { get; set; }

    /// <summary>Razão social (opcional, até 200 caracteres).</summary>
    public string? LegalName { get; set; }

    /// <summary>CPF ou CNPJ (opcional). Pontos, traços e barras são removidos; sobram 11 ou 14 dígitos.</summary>
    public string? Document { get; set; }

    /// <summary>Nome do responsável (obrigatório, até 200 caracteres).</summary>
    public string? ContactName { get; set; }

    /// <summary>E-mail (obrigatório, até 200 caracteres).</summary>
    public string? Email { get; set; }

    public string? Phone { get; set; }
    public string? City { get; set; }

    /// <summary>UF com 2 letras (opcional); gravada em maiúsculas.</summary>
    public string? State { get; set; }

    public string? Notes { get; set; }

    /// <summary>Limite_de_Alunos, de 1 a 10000.</summary>
    public int? MaxStudents { get; set; }

    /// <summary>Valor_do_Plano em reais, maior ou igual a zero.</summary>
    public decimal? PlanAmount { get; set; }

    /// <summary>Dia_de_Vencimento, de 1 a 28.</summary>
    public int? DueDay { get; set; }
}

/// <summary>Cadastro de Cliente: dados, nome de usuário e Senha_Provisória do acesso do Cliente.</summary>
public class CreateClientRequest : ClientDataRequest
{
    public string? Username { get; set; }

    /// <summary>Senha provisória, de 6 a 100 caracteres. O Cliente cria a própria senha no primeiro acesso.</summary>
    public string? TemporaryPassword { get; set; }
}

/// <summary>Edição dos Dados_do_Cliente. Não altera o usuário nem a senha.</summary>
public class UpdateClientRequest : ClientDataRequest
{
}

/// <summary>Redefinição da senha de um Cliente (ADM) ou de um Aluno (Cliente) com senha provisória.</summary>
public class ResetClientPasswordRequest
{
    public string? TemporaryPassword { get; set; }
}

/// <summary>Linha da lista de Clientes do ADM.</summary>
public class ClientListItemDto
{
    public Guid Id { get; set; }
    public string TradeName { get; set; } = string.Empty;
    public string ContactName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Username { get; set; } = string.Empty;
    public int ActiveStudents { get; set; }
    public int MaxStudents { get; set; }
    public decimal PlanAmount { get; set; }
    public int DueDay { get; set; }

    /// <summary>"EmDia", "EmAberto" ou "Atrasado".</summary>
    public string Situation { get; set; } = string.Empty;

    public bool IsActive { get; set; }

    /// <summary>Soma dos valores das mensalidades Atrasadas.</summary>
    public decimal OverdueAmount { get; set; }
}

/// <summary>Detalhe de um Cliente para o ADM, com o histórico de mensalidades do mais recente para o mais antigo.</summary>
public class ClientDetailDto
{
    public Guid Id { get; set; }
    public string TradeName { get; set; } = string.Empty;
    public string? LegalName { get; set; }
    public string? Document { get; set; }
    public string ContactName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public string? City { get; set; }
    public string? State { get; set; }
    public string? Notes { get; set; }
    public int MaxStudents { get; set; }
    public decimal PlanAmount { get; set; }
    public int DueDay { get; set; }
    public int DefaultSlotCapacity { get; set; }
    public bool IsActive { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }

    public string Username { get; set; } = string.Empty;
    public int ActiveStudents { get; set; }

    /// <summary>"EmDia", "EmAberto" ou "Atrasado".</summary>
    public string Situation { get; set; } = string.Empty;

    public decimal OverdueAmount { get; set; }

    /// <summary>Mensalidades da plataforma, da mais recente para a mais antiga.</summary>
    public List<ClientInvoiceDto> Invoices { get; set; } = new();
}
