using System.Text.Json;
using System.Text.RegularExpressions;
using VittaNexo.Application.DTOs;
using VittaNexo.Application.Interfaces;
using VittaNexo.Domain.Entities;

namespace VittaNexo.Application.Services;

/// <summary>
/// Gestão dos Clientes pelo ADM: cadastro com o Usuário de acesso, edição, ativação, desativação,
/// redefinição de senha, lista com busca e filtros e detalhe com as mensalidades da plataforma.
/// Erros de regra saem como <see cref="InvalidOperationException"/> (400) e Cliente inexistente
/// como <see cref="KeyNotFoundException"/> (404).
/// </summary>
public interface IClientService
{
    /// <param name="search">Texto procurado no nome fantasia, responsável, e-mail ou nome de usuário, sem diferenciar maiúsculas.</param>
    /// <param name="situation">"EmDia", "EmAberto" ou "Atrasado"; nulo ou vazio para todas.</param>
    /// <param name="active">true para ativos, false para inativos, nulo para todos.</param>
    Task<IReadOnlyList<ClientListItemDto>> GetListAsync(string? search, string? situation, bool? active);

    Task<ClientDetailDto> GetDetailAsync(Guid id);
    Task<ClientDetailDto> CreateAsync(CreateClientRequest request);
    Task<ClientDetailDto> UpdateAsync(Guid id, UpdateClientRequest request);
    Task<ClientDetailDto> DeactivateAsync(Guid id);
    Task<ClientDetailDto> ActivateAsync(Guid id);
    Task ResetPasswordAsync(Guid id, string? temporaryPassword);
}

public class ClientService : IClientService
{
    public const string NotFoundMessage = "Cliente não encontrado";
    public const string ClientUserNotFoundMessage = "Usuário do cliente não encontrado";
    public const string UsernameInUseMessage = "Nome de usuário já está em uso";
    public const string UsernameRequiredMessage = "Informe o nome de usuário";
    public const string UsernameLengthMessage = "O nome de usuário deve ter no máximo 100 caracteres";
    public const string InvalidSituationMessage = "Situação financeira inválida";

    public const string TradeNameRequiredMessage = "Informe o nome fantasia";
    public const string TradeNameLengthMessage = "O nome fantasia deve ter no máximo 200 caracteres";
    public const string LegalNameLengthMessage = "A razão social deve ter no máximo 200 caracteres";
    public const string DocumentInvalidMessage = "CPF ou CNPJ inválido";
    public const string ContactNameRequiredMessage = "Informe o nome do responsável";
    public const string ContactNameLengthMessage = "O nome do responsável deve ter no máximo 200 caracteres";
    public const string EmailRequiredMessage = "Informe o e-mail";
    public const string EmailInvalidMessage = "Informe um e-mail válido";
    public const string PhoneLengthMessage = "O telefone deve ter no máximo 20 caracteres";
    public const string CityLengthMessage = "A cidade deve ter no máximo 100 caracteres";
    public const string StateInvalidMessage = "Informe a UF com 2 letras";
    public const string NotesLengthMessage = "As observações devem ter no máximo 1000 caracteres";
    public const string MaxStudentsRequiredMessage = "Informe o limite de alunos";
    public const string MaxStudentsRangeMessage = "O limite de alunos deve ficar entre 1 e 10000";
    public const string PlanAmountRequiredMessage = "Informe o valor do plano";
    public const string PlanAmountNegativeMessage = "O valor do plano não pode ser negativo";
    public const string PlanAmountTooHighMessage = "O valor do plano deve ser no máximo 99999999,99";
    public const string DueDayRequiredMessage = "Informe o dia de vencimento";
    public const string DueDayRangeMessage = "O dia de vencimento deve ficar entre 1 e 28";

    // Tamanho de Users.Username no banco
    public const int UsernameMaxLength = 100;

    // numeric(10,2) de Clients.PlanAmount
    private const decimal PlanAmountMax = 99_999_999.99m;

    private static readonly Regex EmailPattern = new(@"^[^@\s]+@[^@\s]+\.[^@\s]+$", RegexOptions.CultureInvariant);
    private static readonly Regex StatePattern = new("^[A-Z]{2}$", RegexOptions.CultureInvariant);

    private readonly IClientRepository _clientRepository;
    private readonly IUserRepository _userRepository;
    private readonly IStudentRepository _studentRepository;
    private readonly IClientInvoiceService _invoiceService;
    private readonly IAuditLogRepository _auditLogRepository;
    private readonly TimeProvider _timeProvider;
    private readonly Guid _currentUserId;
    private readonly string _currentUsername;

    public ClientService(
        IClientRepository clientRepository,
        IUserRepository userRepository,
        IStudentRepository studentRepository,
        IClientInvoiceService invoiceService,
        IAuditLogRepository auditLogRepository,
        TimeProvider timeProvider,
        Guid currentUserId,
        string currentUsername)
    {
        _clientRepository = clientRepository;
        _userRepository = userRepository;
        _studentRepository = studentRepository;
        _invoiceService = invoiceService;
        _auditLogRepository = auditLogRepository;
        _timeProvider = timeProvider;
        _currentUserId = currentUserId;
        _currentUsername = currentUsername;
    }

    public async Task<IReadOnlyList<ClientListItemDto>> GetListAsync(string? search, string? situation, bool? active)
    {
        var situationFilter = ParseSituation(situation);
        var term = search?.Trim();

        var today = BillingRules.Today(_timeProvider);
        var clients = await _clientRepository.GetAllWithInvoicesAsync();
        var usernames = await _clientRepository.GetClientUsernamesAsync();
        var activeStudents = await _studentRepository.CountActiveByClientAsync();

        var items = new List<ClientListItemDto>();
        foreach (var client in clients)
        {
            if (active.HasValue && client.IsActive != active.Value)
                continue;

            var username = usernames.TryGetValue(client.Id, out var u) ? u : string.Empty;
            if (!string.IsNullOrEmpty(term) && !Matches(client, username, term))
                continue;

            var clientSituation = BillingRules.ClientSituation(client.Invoices, today);
            if (situationFilter.HasValue && clientSituation != situationFilter.Value)
                continue;

            items.Add(new ClientListItemDto
            {
                Id = client.Id,
                TradeName = client.TradeName,
                ContactName = client.ContactName,
                Email = client.Email,
                Username = username,
                ActiveStudents = activeStudents.TryGetValue(client.Id, out var count) ? count : 0,
                MaxStudents = client.MaxStudents,
                PlanAmount = client.PlanAmount,
                DueDay = client.DueDay,
                Situation = clientSituation.ToString(),
                IsActive = client.IsActive,
                OverdueAmount = OverdueAmount(client.Invoices, today)
            });
        }

        return items
            .OrderBy(i => i.TradeName, StringComparer.InvariantCultureIgnoreCase)
            .ToList();
    }

    public async Task<ClientDetailDto> GetDetailAsync(Guid id)
    {
        var client = await _clientRepository.GetByIdAsync(id)
            ?? throw new KeyNotFoundException(NotFoundMessage);

        return await BuildDetailAsync(client);
    }

    public async Task<ClientDetailDto> CreateAsync(CreateClientRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var data = ValidateData(request);
        var username = ValidateUsername(request.Username);
        // Senha provisória validada antes de qualquer gravação
        PasswordService.ValidateTemporary(request.TemporaryPassword);

        if (await _userRepository.ExistsAsync(username))
            throw new InvalidOperationException(UsernameInUseMessage);

        var now = _timeProvider.GetUtcNow().UtcDateTime;
        var client = new Client { CreatedAt = now };
        data.ApplyTo(client);

        // Acesso do Cliente com senha provisória: troca obrigatória no primeiro login
        var user = new User
        {
            Username = username,
            Role = UserRole.Client,
            ClientId = client.Id,
            CreatedAt = now
        };
        PasswordService.SetTemporary(user, request.TemporaryPassword);

        if (!await _clientRepository.TryCreateWithUserAsync(client, user))
            throw new InvalidOperationException(UsernameInUseMessage);

        // Mensalidade da plataforma do mês da Data_Atual (Requisito 2.7)
        var today = BillingRules.Today(_timeProvider);
        await _invoiceService.EnsureMonthForClientAsync(client, today.Year, today.Month);

        await AuditAsync(AuditOperations.Create, client.Id, null, Snapshot(client, username));

        return await BuildDetailAsync(client);
    }

    public async Task<ClientDetailDto> UpdateAsync(Guid id, UpdateClientRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var client = await _clientRepository.GetByIdAsync(id)
            ?? throw new KeyNotFoundException(NotFoundMessage);

        var data = ValidateData(request);
        var previousValue = Snapshot(client);

        // Só os Dados_do_Cliente mudam: o Usuário, a senha e as mensalidades já geradas ficam como estão.
        // Valor_do_Plano e Dia_de_Vencimento novos valem para as mensalidades geradas a partir de agora.
        // Um Limite_de_Alunos menor que os alunos ativos é aceito sem desativar ninguém (Requisito 4.3).
        data.ApplyTo(client);
        client.UpdatedAt = _timeProvider.GetUtcNow().UtcDateTime;

        client = await _clientRepository.UpdateAsync(client);
        await AuditAsync(AuditOperations.Update, client.Id, previousValue, Snapshot(client));

        return await BuildDetailAsync(client);
    }

    public async Task<ClientDetailDto> DeactivateAsync(Guid id)
    {
        var client = await _clientRepository.GetByIdAsync(id)
            ?? throw new KeyNotFoundException(NotFoundMessage);

        // Já inativo: nada muda. Os registros do Cliente são mantidos; o login e o middleware
        // recusam o acesso do Cliente e dos Alunos dele.
        if (client.IsActive)
        {
            client.IsActive = false;
            client.UpdatedAt = _timeProvider.GetUtcNow().UtcDateTime;
            client = await _clientRepository.UpdateAsync(client);

            await AuditAsync(AuditOperations.Deactivate, client.Id,
                JsonSerializer.Serialize(new { IsActive = true }),
                JsonSerializer.Serialize(new { IsActive = false }));
        }

        return await BuildDetailAsync(client);
    }

    public async Task<ClientDetailDto> ActivateAsync(Guid id)
    {
        var client = await _clientRepository.GetByIdAsync(id)
            ?? throw new KeyNotFoundException(NotFoundMessage);

        if (!client.IsActive)
        {
            client.IsActive = true;
            client.UpdatedAt = _timeProvider.GetUtcNow().UtcDateTime;
            client = await _clientRepository.UpdateAsync(client);

            await AuditAsync(AuditOperations.Activate, client.Id,
                JsonSerializer.Serialize(new { IsActive = false }),
                JsonSerializer.Serialize(new { IsActive = true }));
        }

        // A geração do mês ignora Clientes inativos (Requisito 3.6): ao reativar, a mensalidade
        // do mês atual é criada se ainda não existir. Meses em que o Cliente ficou inativo não são gerados.
        var today = BillingRules.Today(_timeProvider);
        await _invoiceService.EnsureMonthForClientAsync(client, today.Year, today.Month);

        return await BuildDetailAsync(client);
    }

    public async Task ResetPasswordAsync(Guid id, string? temporaryPassword)
    {
        var client = await _clientRepository.GetByIdAsync(id)
            ?? throw new KeyNotFoundException(NotFoundMessage);

        PasswordService.ValidateTemporary(temporaryPassword);

        var user = await _clientRepository.GetClientUserAsync(client.Id)
            ?? throw new InvalidOperationException(ClientUserNotFoundMessage);

        // Grava o hash, liga a troca obrigatória e incrementa o TokenVersion (tokens antigos deixam de valer)
        PasswordService.SetTemporary(user, temporaryPassword);
        await _userRepository.UpdateAsync(user);

        // Auditoria sem a senha e sem o hash (Requisito 16.3); a data e hora ficam em CreatedAt
        await _auditLogRepository.CreateAsync(new AuditLog
        {
            UserId = _currentUserId,
            Username = _currentUsername,
            Operation = AuditOperations.ResetPassword,
            EntityName = nameof(User),
            EntityId = user.Id,
            NewValue = JsonSerializer.Serialize(new
            {
                ClientId = client.Id,
                user.Username,
                user.MustChangePassword
            })
        });
    }

    // ---------- Montagem do detalhe ----------

    private async Task<ClientDetailDto> BuildDetailAsync(Client client)
    {
        var today = BillingRules.Today(_timeProvider);
        var invoices = await _clientRepository.GetInvoicesAsync(client.Id);
        var user = await _clientRepository.GetClientUserAsync(client.Id);
        var activeStudents = await _studentRepository.CountActiveForClientAsync(client.Id);

        return new ClientDetailDto
        {
            Id = client.Id,
            TradeName = client.TradeName,
            LegalName = client.LegalName,
            Document = client.Document,
            ContactName = client.ContactName,
            Email = client.Email,
            Phone = client.Phone,
            City = client.City,
            State = client.State,
            Notes = client.Notes,
            MaxStudents = client.MaxStudents,
            PlanAmount = client.PlanAmount,
            DueDay = client.DueDay,
            DefaultSlotCapacity = client.DefaultSlotCapacity,
            IsActive = client.IsActive,
            CreatedAt = client.CreatedAt,
            UpdatedAt = client.UpdatedAt,
            Username = user?.Username ?? string.Empty,
            ActiveStudents = activeStudents,
            Situation = BillingRules.ClientSituation(invoices, today).ToString(),
            OverdueAmount = OverdueAmount(invoices, today),
            Invoices = invoices
                .OrderByDescending(i => i.Year).ThenByDescending(i => i.Month)
                .Select(i => ClientInvoiceDto.From(i, today))
                .ToList()
        };
    }

    private static decimal OverdueAmount(IEnumerable<ClientInvoice> invoices, DateOnly today) =>
        invoices
            .Where(i => BillingRules.InvoiceStatus(i, today) == ClientInvoiceStatus.Atrasada)
            .Sum(i => i.Amount);

    private static bool Matches(Client client, string username, string term) =>
        client.TradeName.Contains(term, StringComparison.OrdinalIgnoreCase)
        || client.ContactName.Contains(term, StringComparison.OrdinalIgnoreCase)
        || client.Email.Contains(term, StringComparison.OrdinalIgnoreCase)
        || username.Contains(term, StringComparison.OrdinalIgnoreCase);

    private static ClientFinancialSituation? ParseSituation(string? situation)
    {
        if (string.IsNullOrWhiteSpace(situation))
            return null;

        // Aceita só os nomes ("EmDia", "EmAberto", "Atrasado"), sem diferenciar maiúsculas; números são recusados
        foreach (var value in Enum.GetValues<ClientFinancialSituation>())
        {
            if (string.Equals(value.ToString(), situation.Trim(), StringComparison.OrdinalIgnoreCase))
                return value;
        }

        throw new InvalidOperationException(InvalidSituationMessage);
    }

    // ---------- Validação ----------

    /// <summary>Dados_do_Cliente já validados e normalizados (espaços retirados, documento só com dígitos, UF em maiúsculas).</summary>
    private sealed record ClientData(
        string TradeName,
        string? LegalName,
        string? Document,
        string ContactName,
        string Email,
        string? Phone,
        string? City,
        string? State,
        string? Notes,
        int MaxStudents,
        decimal PlanAmount,
        int DueDay)
    {
        public void ApplyTo(Client client)
        {
            client.TradeName = TradeName;
            client.LegalName = LegalName;
            client.Document = Document;
            client.ContactName = ContactName;
            client.Email = Email;
            client.Phone = Phone;
            client.City = City;
            client.State = State;
            client.Notes = Notes;
            client.MaxStudents = MaxStudents;
            client.PlanAmount = PlanAmount;
            client.DueDay = DueDay;
        }
    }

    private static ClientData ValidateData(ClientDataRequest request)
    {
        var tradeName = Required(request.TradeName, TradeNameRequiredMessage);
        MaxLength(tradeName, Client.TradeNameMaxLength, TradeNameLengthMessage);

        var legalName = Optional(request.LegalName);
        MaxLength(legalName, Client.LegalNameMaxLength, LegalNameLengthMessage);

        var document = NormalizeDocument(request.Document);

        var contactName = Required(request.ContactName, ContactNameRequiredMessage);
        MaxLength(contactName, Client.ContactNameMaxLength, ContactNameLengthMessage);

        var email = Required(request.Email, EmailRequiredMessage);
        if (email.Length > Client.EmailMaxLength || !EmailPattern.IsMatch(email))
            throw new InvalidOperationException(EmailInvalidMessage);

        var phone = Optional(request.Phone);
        MaxLength(phone, Client.PhoneMaxLength, PhoneLengthMessage);

        var city = Optional(request.City);
        MaxLength(city, Client.CityMaxLength, CityLengthMessage);

        var state = Optional(request.State)?.ToUpperInvariant();
        if (state is not null && !StatePattern.IsMatch(state))
            throw new InvalidOperationException(StateInvalidMessage);

        var notes = Optional(request.Notes);
        MaxLength(notes, Client.NotesMaxLength, NotesLengthMessage);

        if (request.MaxStudents is not { } maxStudents)
            throw new InvalidOperationException(MaxStudentsRequiredMessage);
        if (maxStudents is < Client.MinMaxStudents or > Client.MaxMaxStudents)
            throw new InvalidOperationException(MaxStudentsRangeMessage);

        if (request.PlanAmount is not { } planAmount)
            throw new InvalidOperationException(PlanAmountRequiredMessage);
        if (planAmount < 0)
            throw new InvalidOperationException(PlanAmountNegativeMessage);
        // Centavos: o banco guarda duas casas decimais
        planAmount = Math.Round(planAmount, 2, MidpointRounding.AwayFromZero);
        if (planAmount > PlanAmountMax)
            throw new InvalidOperationException(PlanAmountTooHighMessage);

        if (request.DueDay is not { } dueDay)
            throw new InvalidOperationException(DueDayRequiredMessage);
        if (dueDay is < Client.MinDueDay or > Client.MaxDueDay)
            throw new InvalidOperationException(DueDayRangeMessage);

        return new ClientData(tradeName, legalName, document, contactName, email, phone, city, state, notes,
            maxStudents, planAmount, dueDay);
    }

    private static string ValidateUsername(string? username)
    {
        var value = Required(username, UsernameRequiredMessage);
        MaxLength(value, UsernameMaxLength, UsernameLengthMessage);
        return value;
    }

    /// <summary>CPF (11 dígitos) ou CNPJ (14 dígitos); a formatação (pontos, traços, barras, espaços) é retirada.</summary>
    private static string? NormalizeDocument(string? document)
    {
        var value = Optional(document);
        if (value is null)
            return null;

        if (value.Any(c => !char.IsAsciiDigit(c) && c is not ('.' or '-' or '/' or ' ')))
            throw new InvalidOperationException(DocumentInvalidMessage);

        var digits = new string(value.Where(char.IsAsciiDigit).ToArray());
        if (digits.Length is not (11 or 14))
            throw new InvalidOperationException(DocumentInvalidMessage);

        return digits;
    }

    private static string Required(string? value, string message)
    {
        var trimmed = value?.Trim();
        if (string.IsNullOrEmpty(trimmed))
            throw new InvalidOperationException(message);
        return trimmed;
    }

    private static string? Optional(string? value)
    {
        var trimmed = value?.Trim();
        return string.IsNullOrEmpty(trimmed) ? null : trimmed;
    }

    private static void MaxLength(string? value, int maxLength, string message)
    {
        if (value is not null && value.Length > maxLength)
            throw new InvalidOperationException(message);
    }

    // ---------- Auditoria ----------

    private static string Snapshot(Client client, string? username = null) =>
        JsonSerializer.Serialize(new
        {
            client.TradeName,
            client.LegalName,
            client.Document,
            client.ContactName,
            client.Email,
            client.Phone,
            client.City,
            client.State,
            client.Notes,
            client.MaxStudents,
            client.PlanAmount,
            client.DueDay,
            client.IsActive,
            Username = username
        });

    private Task AuditAsync(string operation, Guid clientId, string? previousValue, string? newValue) =>
        _auditLogRepository.CreateAsync(new AuditLog
        {
            UserId = _currentUserId,
            Username = _currentUsername,
            Operation = operation,
            EntityName = nameof(Client),
            EntityId = clientId,
            PreviousValue = previousValue,
            NewValue = newValue
        });
}
