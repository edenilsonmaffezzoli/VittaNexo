using VittaNexo.Application.DTOs;
using VittaNexo.Application.Interfaces;
using VittaNexo.Domain.Entities;

namespace VittaNexo.Application.Services;

public interface IPaymentService
{
    Task<IEnumerable<MonthlyPaymentDto>> GetAllAsync(int? year = null, int? month = null, PaymentStatus? status = null);
    Task<MonthlyPaymentDto?> GetByIdAsync(Guid id);
    Task<IEnumerable<MonthlyPaymentDto>> GetByStudentAsync(Guid studentId);
    Task<MonthlyPaymentDto?> GetByStudentYearMonthAsync(Guid studentId, int year, int month);
    Task<MonthlyPaymentDto> RegisterPaymentAsync(RegisterPaymentRequest request);
    Task<FinancialSummaryDto> GetFinancialSummaryAsync();
    Task GenerateMonthlyPaymentsAsync(int year, int month);
}

public class PaymentService : IPaymentService
{
    private readonly IMonthlyPaymentRepository _paymentRepository;
    private readonly IStudentRepository _studentRepository;
    private readonly IAuditLogRepository _auditLogRepository;
    private readonly Guid _currentUserId;
    private readonly string _currentUsername;

    public PaymentService(
        IMonthlyPaymentRepository paymentRepository,
        IStudentRepository studentRepository,
        IAuditLogRepository auditLogRepository,
        Guid currentUserId,
        string currentUsername)
    {
        _paymentRepository = paymentRepository;
        _studentRepository = studentRepository;
        _auditLogRepository = auditLogRepository;
        _currentUserId = currentUserId;
        _currentUsername = currentUsername;
    }

    public async Task<IEnumerable<MonthlyPaymentDto>> GetAllAsync(int? year = null, int? month = null, PaymentStatus? status = null)
    {
        var payments = await _paymentRepository.GetAllAsync(year, month, status);
        return await MapToDtoList(payments);
    }

    public async Task<MonthlyPaymentDto?> GetByIdAsync(Guid id)
    {
        var payment = await _paymentRepository.GetByIdAsync(id);
        if (payment == null) return null;
        return await MapToDto(payment);
    }

    public async Task<IEnumerable<MonthlyPaymentDto>> GetByStudentAsync(Guid studentId)
    {
        var payments = await _paymentRepository.GetByStudentIdAsync(studentId);
        return await MapToDtoList(payments);
    }

    public async Task<MonthlyPaymentDto?> GetByStudentYearMonthAsync(Guid studentId, int year, int month)
    {
        var payment = await _paymentRepository.GetByStudentYearMonthAsync(studentId, year, month);
        if (payment == null) return null;
        return await MapToDto(payment);
    }

    public async Task<MonthlyPaymentDto> RegisterPaymentAsync(RegisterPaymentRequest request)
    {
        var payment = await _paymentRepository.GetByStudentYearMonthAsync(request.StudentId, request.Year, request.Month);
        if (payment == null)
            throw new InvalidOperationException("Mensalidade não encontrada");

        var previousValue = System.Text.Json.JsonSerializer.Serialize(new
        {
            payment.Status,
            payment.PaidAmount,
            payment.PaidAt
        });

        // Registrar pagamento
        payment.Status = PaymentStatus.Paid;
        payment.PaidAt = DateTime.UtcNow;
        payment.PaidAmount = request.Amount;
        payment.PaymentMethod = request.PaymentMethod;
        payment.Observation = request.Observation;
        payment.UpdatedAt = DateTime.UtcNow;

        payment = await _paymentRepository.UpdateAsync(payment);

        // Log de auditoria
        await _auditLogRepository.CreateAsync(new AuditLog
        {
            UserId = _currentUserId,
            Username = _currentUsername,
            Operation = AuditOperations.RegisterPayment,
            EntityName = nameof(MonthlyPayment),
            EntityId = payment.Id,
            PreviousValue = previousValue,
            NewValue = System.Text.Json.JsonSerializer.Serialize(new
            {
                payment.Status,
                payment.PaidAmount,
                payment.PaidAt,
                payment.PaymentMethod
            })
        });

        return await MapToDto(payment);
    }

    public async Task<FinancialSummaryDto> GetFinancialSummaryAsync()
    {
        var allStudents = await _studentRepository.GetAllAsync(true);
        var studentsList = allStudents.ToList();

        var pendingPayments = (await _paymentRepository.GetPendingAsync()).ToList();
        var overduePayments = (await _paymentRepository.GetOverdueAsync()).ToList();

        var totalExpected = studentsList.Sum(s => s.MonthlyAmount);
        var totalReceived = pendingPayments.Where(p => p.Status == PaymentStatus.Paid).Sum(p => p.PaidAmount ?? 0);
        var totalOverdue = overduePayments.Sum(p => p.Amount);

        // Alunos com pendências
        var studentsWithPending = new List<StudentPaymentSummaryDto>();
        foreach (var student in studentsList)
        {
            var overdue = await _paymentRepository.GetOverdueAsync();
            var studentOverdue = overdue.Where(p => p.StudentId == student.Id).ToList();
            if (studentOverdue.Any())
            {
                studentsWithPending.Add(new StudentPaymentSummaryDto
                {
                    StudentId = student.Id,
                    StudentName = student.Name,
                    AmountDue = studentOverdue.Sum(p => p.Amount),
                    OverdueMonths = studentOverdue.Count,
                    Status = "Acesso com pendência"
                });
            }
        }

        return new FinancialSummaryDto
        {
            TotalStudents = studentsList.Count,
            ActiveStudents = studentsList.Count(s => s.IsActive),
            PendingPayments = pendingPayments.Count,
            OverduePayments = overduePayments.Count,
            TotalExpected = totalExpected,
            TotalReceived = totalReceived,
            TotalOverdue = totalOverdue,
            RecentPayments = pendingPayments.OrderByDescending(p => p.PaidAt).Take(10).Select(MapToDtoSimple),
            StudentsWithPendingPayments = studentsWithPending
        };
    }

    public async Task GenerateMonthlyPaymentsAsync(int year, int month)
    {
        var students = await _studentRepository.GetAllAsync(true);
        foreach (var student in students)
        {
            await _paymentRepository.GenerateMonthlyPaymentsAsync(student.Id, year, month);
        }
    }

    private async Task<List<MonthlyPaymentDto>> MapToDtoList(IEnumerable<MonthlyPayment> payments)
    {
        var result = new List<MonthlyPaymentDto>();
        foreach (var p in payments)
        {
            result.Add(await MapToDto(p));
        }
        return result;
    }

    private async Task<MonthlyPaymentDto> MapToDto(MonthlyPayment payment)
    {
        var student = await _studentRepository.GetByIdAsync(payment.StudentId);
        return new MonthlyPaymentDto
        {
            Id = payment.Id,
            StudentId = payment.StudentId,
            StudentName = student?.Name ?? "Unknown",
            Year = payment.Year,
            Month = payment.Month,
            Amount = payment.Amount,
            DueDay = payment.DueDay,
            DueDate = payment.DueDate,
            Status = payment.Status.ToString(),
            PaidAt = payment.PaidAt,
            PaidAmount = payment.PaidAmount,
            PaymentMethod = payment.PaymentMethod,
            Observation = payment.Observation,
            CreatedAt = payment.CreatedAt
        };
    }

    private MonthlyPaymentDto MapToDtoSimple(MonthlyPayment payment)
    {
        return new MonthlyPaymentDto
        {
            Id = payment.Id,
            StudentId = payment.StudentId,
            Year = payment.Year,
            Month = payment.Month,
            Amount = payment.Amount,
            DueDay = payment.DueDay,
            DueDate = payment.DueDate,
            Status = payment.Status.ToString(),
            PaidAt = payment.PaidAt,
            PaidAmount = payment.PaidAmount,
            CreatedAt = payment.CreatedAt
        };
    }
}