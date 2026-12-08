using System.Text.Json;
using System.Text.RegularExpressions;
using VittaNexo.Application.DTOs;
using VittaNexo.Application.Interfaces;
using VittaNexo.Domain.Entities;

namespace VittaNexo.Application.Services;

/// <summary>
/// Cadastro de Profissionais do Cliente (Requisito 2): lista, cadastro, edição, ativação e desativação.
/// Não existe exclusão. Erros de regra saem como <see cref="InvalidOperationException"/> (400)
/// e Profissional inexistente ou de outro Cliente como <see cref="KeyNotFoundException"/> (404).
/// </summary>
public interface IProfessionalService
{
    /// <param name="active">true para ativos, false para inativos, nulo para todos.</param>
    Task<IReadOnlyList<ProfessionalDto>> GetListAsync(bool? active);

    Task<ProfessionalDto> GetByIdAsync(Guid id);
    Task<ProfessionalDto> CreateAsync(SaveProfessionalRequest request);
    Task<ProfessionalDto> UpdateAsync(Guid id, SaveProfessionalRequest request);
    Task<ProfessionalDto> DeactivateAsync(Guid id);
    Task<ProfessionalDto> ActivateAsync(Guid id);
}

public class ProfessionalService : IProfessionalService
{
    public const string NotFoundMessage = "Profissional não encontrado";
    public const string NameMessage = "Informe o nome do profissional (até 200 caracteres)";
    public const string EmailInvalidMessage = "Informe um e-mail válido";
    public const string PhoneLengthMessage = "O telefone deve ter no máximo 20 caracteres";
    public const string DuplicateNameMessage = "Já existe um profissional com este nome";
    public const string LinksPrefix = "Este profissional é responsável por: ";
    public const string LinksSuffix = ". Troque o responsável antes de desativar.";

    /// <summary>Quantidade máxima de vínculos listados na recusa de desativação.</summary>
    public const int MaxLinksListed = 5;

    private static readonly Regex EmailPattern = new(@"^[^@\s]+@[^@\s]+\.[^@\s]+$", RegexOptions.CultureInvariant);

    private readonly IProfessionalRepository _repository;
    private readonly IAuditLogRepository _auditLogRepository;
    private readonly TimeProvider _timeProvider;
    private readonly Guid _currentUserId;
    private readonly string _currentUsername;

    public ProfessionalService(
        IProfessionalRepository repository,
        IAuditLogRepository auditLogRepository,
        TimeProvider timeProvider,
        Guid currentUserId,
        string currentUsername)
    {
        _repository = repository;
        _auditLogRepository = auditLogRepository;
        _timeProvider = timeProvider;
        _currentUserId = currentUserId;
        _currentUsername = currentUsername;
    }

    public async Task<IReadOnlyList<ProfessionalDto>> GetListAsync(bool? active)
    {
        var professionals = await _repository.GetAllAsync(active);
        var ids = professionals.Select(p => p.Id).ToList();
        var activities = await _repository.GetActiveActivitiesWithDefaultAsync(ids);
        var slots = await _repository.GetActiveSlotsWithOwnProfessionalAsync(ids);

        return professionals
            .OrderBy(p => p.Name, StringComparer.InvariantCultureIgnoreCase)
            .Select(p => ToDto(p, activities, slots))
            .ToList();
    }

    public async Task<ProfessionalDto> GetByIdAsync(Guid id)
    {
        var professional = await _repository.GetByIdAsync(id)
            ?? throw new KeyNotFoundException(NotFoundMessage);
        return await BuildDtoAsync(professional);
    }

    public async Task<ProfessionalDto> CreateAsync(SaveProfessionalRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var data = Validate(request);
        await EnsureUniqueNameAsync(data.Name, null);

        var professional = new Professional
        {
            Name = data.Name,
            Phone = data.Phone,
            Email = data.Email,
            IsActive = true,
            CreatedAt = _timeProvider.GetUtcNow().UtcDateTime
        };

        // O ClientId vem do token na gravação (VittaNexoDbContext.ApplyTenantRules)
        professional = await _repository.CreateAsync(professional);
        await AuditAsync(AuditOperations.Create, professional.Id, null, Snapshot(professional));

        return await BuildDtoAsync(professional);
    }

    public async Task<ProfessionalDto> UpdateAsync(Guid id, SaveProfessionalRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var professional = await _repository.GetByIdAsync(id)
            ?? throw new KeyNotFoundException(NotFoundMessage);

        var data = Validate(request);
        await EnsureUniqueNameAsync(data.Name, professional.Id);

        var previousValue = Snapshot(professional);
        professional.Name = data.Name;
        professional.Phone = data.Phone;
        professional.Email = data.Email;
        professional.UpdatedAt = _timeProvider.GetUtcNow().UtcDateTime;

        professional = await _repository.UpdateAsync(professional);
        await AuditAsync(AuditOperations.Update, professional.Id, previousValue, Snapshot(professional));

        return await BuildDtoAsync(professional);
    }

    public async Task<ProfessionalDto> DeactivateAsync(Guid id)
    {
        var professional = await _repository.GetByIdAsync(id)
            ?? throw new KeyNotFoundException(NotFoundMessage);

        if (professional.IsActive)
        {
            // Requisito 2.5: com vínculos em Atividades ativas, a desativação é recusada
            var ids = new[] { professional.Id };
            var activities = await _repository.GetActiveActivitiesWithDefaultAsync(ids);
            var slots = await _repository.GetActiveSlotsWithOwnProfessionalAsync(ids);
            var links = DescribeLinks(activities, slots);
            if (links.Count > 0)
                throw new InvalidOperationException(BuildLinksMessage(links));

            // Requisito 2.6: o registro e o histórico de agendamentos são mantidos
            var previousValue = Snapshot(professional);
            professional.IsActive = false;
            professional.UpdatedAt = _timeProvider.GetUtcNow().UtcDateTime;
            professional = await _repository.UpdateAsync(professional);

            await AuditAsync(AuditOperations.Deactivate, professional.Id, previousValue, Snapshot(professional));
        }

        return await BuildDtoAsync(professional);
    }

    public async Task<ProfessionalDto> ActivateAsync(Guid id)
    {
        var professional = await _repository.GetByIdAsync(id)
            ?? throw new KeyNotFoundException(NotFoundMessage);

        if (!professional.IsActive)
        {
            var previousValue = Snapshot(professional);
            professional.IsActive = true;
            professional.UpdatedAt = _timeProvider.GetUtcNow().UtcDateTime;
            professional = await _repository.UpdateAsync(professional);

            await AuditAsync(AuditOperations.Activate, professional.Id, previousValue, Snapshot(professional));
        }

        return await BuildDtoAsync(professional);
    }

    // ---------- Vínculos ----------

    /// <summary>
    /// Vínculos que impedem a desativação: primeiro as Atividades em que é Responsável_Padrão,
    /// depois os Horários em que é Responsável próprio, por Atividade, dia (segunda primeiro) e início.
    /// </summary>
    public static IReadOnlyList<string> DescribeLinks(
        IEnumerable<Activity> defaultActivities, IEnumerable<AvailableSlot> ownSlots)
    {
        var links = defaultActivities
            .OrderBy(a => a.Name, StringComparer.InvariantCultureIgnoreCase)
            .Select(a => $"{a.Name} (padrão)")
            .ToList();

        links.AddRange(ownSlots
            .OrderBy(s => s.Activity?.Name ?? string.Empty, StringComparer.InvariantCultureIgnoreCase)
            .ThenBy(s => WeekdayOrder(s.DayOfWeek))
            .ThenBy(s => s.StartTime)
            .Select(s => $"{s.Activity?.Name} {WeekdayShort(s.DayOfWeek)} {FormatTime(s.StartTime)}–{FormatTime(s.EndTime)}"));

        return links;
    }

    /// <summary>Mensagem de recusa com no máximo <see cref="MaxLinksListed"/> vínculos e "e mais N" para o restante.</summary>
    public static string BuildLinksMessage(IReadOnlyList<string> links)
    {
        var listed = string.Join(", ", links.Take(MaxLinksListed));
        var remaining = links.Count - MaxLinksListed;
        if (remaining > 0)
            listed += $" e mais {remaining}";
        return LinksPrefix + listed + LinksSuffix;
    }

    public static string WeekdayShort(DayOfWeek day) => day switch
    {
        DayOfWeek.Monday => "seg",
        DayOfWeek.Tuesday => "ter",
        DayOfWeek.Wednesday => "qua",
        DayOfWeek.Thursday => "qui",
        DayOfWeek.Friday => "sex",
        DayOfWeek.Saturday => "sáb",
        _ => "dom"
    };

    // Semana de segunda a domingo
    private static int WeekdayOrder(DayOfWeek day) => ((int)day + 6) % 7;

    private static string FormatTime(TimeSpan time) => $"{(int)time.TotalHours:00}:{time.Minutes:00}";

    // ---------- Montagem ----------

    private async Task<ProfessionalDto> BuildDtoAsync(Professional professional)
    {
        var ids = new[] { professional.Id };
        var activities = await _repository.GetActiveActivitiesWithDefaultAsync(ids);
        var slots = await _repository.GetActiveSlotsWithOwnProfessionalAsync(ids);
        return ToDto(professional, activities, slots);
    }

    private static ProfessionalDto ToDto(
        Professional professional, IEnumerable<Activity> activities, IEnumerable<AvailableSlot> slots) => new()
    {
        Id = professional.Id,
        Name = professional.Name,
        Phone = professional.Phone,
        Email = professional.Email,
        IsActive = professional.IsActive,
        CreatedAt = professional.CreatedAt,
        UpdatedAt = professional.UpdatedAt,
        Activities = activities
            .Where(a => a.DefaultProfessionalId == professional.Id)
            .OrderBy(a => a.Name, StringComparer.InvariantCultureIgnoreCase)
            .Select(a => new ProfessionalActivityDto { Id = a.Id, Name = a.Name })
            .ToList(),
        SlotCount = slots.Count(s => s.ProfessionalId == professional.Id)
    };

    // ---------- Validação ----------

    private sealed record ProfessionalData(string Name, string? Phone, string? Email);

    private static ProfessionalData Validate(SaveProfessionalRequest request)
    {
        var name = Optional(request.Name);
        if (name is null || name.Length > Professional.NameMaxLength)
            throw new InvalidOperationException(NameMessage);

        var phone = Optional(request.Phone);
        if (phone is not null && phone.Length > Professional.PhoneMaxLength)
            throw new InvalidOperationException(PhoneLengthMessage);

        var email = Optional(request.Email);
        if (email is not null && (email.Length > Professional.EmailMaxLength || !EmailPattern.IsMatch(email)))
            throw new InvalidOperationException(EmailInvalidMessage);

        return new ProfessionalData(name, phone, email);
    }

    /// <summary>Forma normalizada do nome para a unicidade: espaços das pontas retirados e minúsculas.</summary>
    public static string NormalizeName(string name) => name.Trim().ToLowerInvariant();

    private async Task EnsureUniqueNameAsync(string name, Guid? ignoreId)
    {
        // A lista de Profissionais de um Cliente é pequena; a comparação fica no serviço
        // para valer igual em qualquer provedor (o índice do banco diferencia maiúsculas)
        var normalized = NormalizeName(name);
        var all = await _repository.GetAllAsync();
        if (all.Any(p => p.Id != ignoreId && NormalizeName(p.Name) == normalized))
            throw new InvalidOperationException(DuplicateNameMessage);
    }

    private static string? Optional(string? value)
    {
        var trimmed = value?.Trim();
        return string.IsNullOrEmpty(trimmed) ? null : trimmed;
    }

    // ---------- Auditoria ----------

    private static string Snapshot(Professional professional) =>
        JsonSerializer.Serialize(new
        {
            professional.Name,
            professional.Phone,
            professional.Email,
            professional.IsActive
        });

    private Task AuditAsync(string operation, Guid professionalId, string? previousValue, string? newValue) =>
        _auditLogRepository.CreateAsync(new AuditLog
        {
            UserId = _currentUserId,
            Username = _currentUsername,
            Operation = operation,
            EntityName = nameof(Professional),
            EntityId = professionalId,
            PreviousValue = previousValue,
            NewValue = newValue
        });
}
