using System.Text.Json;
using VittaNexo.Application.DTOs;
using VittaNexo.Application.Interfaces;
using VittaNexo.Domain.Entities;

namespace VittaNexo.Application.Services;

/// <summary>
/// Mensalidades da plataforma: geração idempotente do mês e registro manual de pagamentos pelo ADM.
/// </summary>
public interface IClientInvoiceService
{
    /// <summary>
    /// Cria a mensalidade do ano e mês para cada Cliente ativo que ainda não a tem, com o
    /// Valor_do_Plano e o Dia_de_Vencimento vigentes. Retorna quantas foram criadas.
    /// </summary>
    Task<int> EnsureMonthAsync(int year, int month);

    /// <summary>Mesmo que <see cref="EnsureMonthAsync"/> para o mês da Data_Atual.</summary>
    Task<EnsureInvoicesResultDto> EnsureCurrentMonthAsync();

    /// <summary>
    /// Cria a mensalidade do ano e mês para um Cliente (usado no cadastro do Cliente).
    /// Retorna false quando o Cliente está inativo ou a mensalidade já existe.
    /// </summary>
    Task<bool> EnsureMonthForClientAsync(Client client, int year, int month);

    /// <exception cref="KeyNotFoundException">Mensalidade inexistente.</exception>
    /// <exception cref="InvalidOperationException">Regra violada (mensagem para o usuário).</exception>
    Task<ClientInvoiceDto> RegisterPaymentAsync(Guid id, RegisterClientInvoicePaymentRequest request);

    /// <exception cref="KeyNotFoundException">Mensalidade inexistente.</exception>
    /// <exception cref="InvalidOperationException">Mensalidade sem pagamento.</exception>
    Task<ClientInvoiceDto> UndoPaymentAsync(Guid id);
}

public class ClientInvoiceService : IClientInvoiceService
{
    public const string NotFoundMessage = "Mensalidade não encontrada";
    public const string AlreadyPaidMessage = "Mensalidade já está paga";
    public const string NotPaidMessage = "Mensalidade não está paga";
    public const string PaidAtRequiredMessage = "Informe a data do pagamento";
    public const string PaidAtFutureMessage = "A data do pagamento não pode ser futura";
    public const string PaidAmountMessage = "O valor pago deve ser maior que zero";
    public const string PaymentMethodMessage = "Informe a forma de pagamento";
    public const string PaymentMethodLengthMessage = "A forma de pagamento deve ter no máximo 50 caracteres";
    public const string ObservationLengthMessage = "A observação deve ter no máximo 500 caracteres";

    private readonly IClientInvoiceRepository _invoiceRepository;
    private readonly IAuditLogRepository _auditLogRepository;
    private readonly TimeProvider _timeProvider;
    private readonly Guid _currentUserId;
    private readonly string _currentUsername;

    public ClientInvoiceService(
        IClientInvoiceRepository invoiceRepository,
        IAuditLogRepository auditLogRepository,
        TimeProvider timeProvider,
        Guid currentUserId,
        string currentUsername)
    {
        _invoiceRepository = invoiceRepository;
        _auditLogRepository = auditLogRepository;
        _timeProvider = timeProvider;
        _currentUserId = currentUserId;
        _currentUsername = currentUsername;
    }

    public async Task<int> EnsureMonthAsync(int year, int month)
    {
        ValidateMonth(month);

        var clients = await _invoiceRepository.GetActiveClientsWithoutInvoiceAsync(year, month);
        var created = 0;
        foreach (var client in clients)
        {
            // TryAdd devolve false se outra chamada simultânea gravou a mesma mensalidade
            if (await _invoiceRepository.TryAddAsync(NewInvoice(client, year, month)))
                created++;
        }

        return created;
    }

    public async Task<EnsureInvoicesResultDto> EnsureCurrentMonthAsync()
    {
        var today = BillingRules.Today(_timeProvider);
        var created = await EnsureMonthAsync(today.Year, today.Month);
        return new EnsureInvoicesResultDto { Year = today.Year, Month = today.Month, Created = created };
    }

    public async Task<bool> EnsureMonthForClientAsync(Client client, int year, int month)
    {
        ArgumentNullException.ThrowIfNull(client);
        ValidateMonth(month);

        if (!client.IsActive)
            return false;

        if (await _invoiceRepository.GetByClientYearMonthAsync(client.Id, year, month) is not null)
            return false;

        return await _invoiceRepository.TryAddAsync(NewInvoice(client, year, month));
    }

    public async Task<ClientInvoiceDto> RegisterPaymentAsync(Guid id, RegisterClientInvoicePaymentRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var invoice = await _invoiceRepository.GetByIdAsync(id)
            ?? throw new KeyNotFoundException(NotFoundMessage);

        var today = BillingRules.Today(_timeProvider);
        if (BillingRules.InvoiceStatus(invoice, today) == ClientInvoiceStatus.Paga)
            throw new InvalidOperationException(AlreadyPaidMessage);

        var paymentMethod = request.PaymentMethod?.Trim() ?? string.Empty;
        var observation = string.IsNullOrWhiteSpace(request.Observation) ? null : request.Observation.Trim();

        if (request.PaidAt is null)
            throw new InvalidOperationException(PaidAtRequiredMessage);
        if (request.PaidAt.Value > today)
            throw new InvalidOperationException(PaidAtFutureMessage);
        if (request.PaidAmount <= 0)
            throw new InvalidOperationException(PaidAmountMessage);
        if (paymentMethod.Length == 0)
            throw new InvalidOperationException(PaymentMethodMessage);
        if (paymentMethod.Length > ClientInvoice.PaymentMethodMaxLength)
            throw new InvalidOperationException(PaymentMethodLengthMessage);
        if (observation is not null && observation.Length > ClientInvoice.ObservationMaxLength)
            throw new InvalidOperationException(ObservationLengthMessage);

        var previousValue = SerializePayment(invoice, today);

        invoice.PaidAt = request.PaidAt.Value;
        invoice.PaidAmount = request.PaidAmount;
        invoice.PaymentMethod = paymentMethod;
        invoice.Observation = observation;
        invoice.UpdatedAt = _timeProvider.GetUtcNow().UtcDateTime;

        invoice = await _invoiceRepository.UpdateAsync(invoice);
        await AuditAsync(AuditOperations.RegisterPayment, invoice, previousValue, SerializePayment(invoice, today));

        return ClientInvoiceDto.From(invoice, today);
    }

    public async Task<ClientInvoiceDto> UndoPaymentAsync(Guid id)
    {
        var invoice = await _invoiceRepository.GetByIdAsync(id)
            ?? throw new KeyNotFoundException(NotFoundMessage);

        var today = BillingRules.Today(_timeProvider);
        if (BillingRules.InvoiceStatus(invoice, today) != ClientInvoiceStatus.Paga)
            throw new InvalidOperationException(NotPaidMessage);

        var previousValue = SerializePayment(invoice, today);

        // A observação faz parte do pagamento registrado e sai junto com ele
        invoice.PaidAt = null;
        invoice.PaidAmount = null;
        invoice.PaymentMethod = null;
        invoice.Observation = null;
        invoice.UpdatedAt = _timeProvider.GetUtcNow().UtcDateTime;

        invoice = await _invoiceRepository.UpdateAsync(invoice);
        await AuditAsync(AuditOperations.UndoPayment, invoice, previousValue, SerializePayment(invoice, today));

        return ClientInvoiceDto.From(invoice, today);
    }

    private ClientInvoice NewInvoice(Client client, int year, int month) => new()
    {
        ClientId = client.Id,
        Year = year,
        Month = month,
        Amount = client.PlanAmount,
        DueDate = BillingRules.DueDate(year, month, client.DueDay),
        CreatedAt = _timeProvider.GetUtcNow().UtcDateTime
    };

    private static void ValidateMonth(int month)
    {
        if (month is < 1 or > 12)
            throw new ArgumentOutOfRangeException(nameof(month), month, "O mês deve estar entre 1 e 12");
    }

    private static string SerializePayment(ClientInvoice invoice, DateOnly today) =>
        JsonSerializer.Serialize(new
        {
            invoice.ClientId,
            invoice.Year,
            invoice.Month,
            invoice.Amount,
            Status = BillingRules.InvoiceStatus(invoice, today).ToString(),
            invoice.PaidAt,
            invoice.PaidAmount,
            invoice.PaymentMethod,
            invoice.Observation
        });

    private Task AuditAsync(string operation, ClientInvoice invoice, string previousValue, string newValue) =>
        _auditLogRepository.CreateAsync(new AuditLog
        {
            UserId = _currentUserId,
            Username = _currentUsername,
            Operation = operation,
            EntityName = nameof(ClientInvoice),
            EntityId = invoice.Id,
            PreviousValue = previousValue,
            NewValue = newValue
        });
}
