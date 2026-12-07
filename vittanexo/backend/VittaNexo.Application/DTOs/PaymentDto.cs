namespace VittaNexo.Application.DTOs;

public class MonthlyPaymentDto
{
    public Guid Id { get; set; }
    public Guid StudentId { get; set; }
    public string StudentName { get; set; } = string.Empty;
    public int Year { get; set; }
    public int Month { get; set; }
    public decimal Amount { get; set; }
    public int DueDay { get; set; }
    public DateTime DueDate { get; set; }
    public string Status { get; set; } = string.Empty;
    public DateTime? PaidAt { get; set; }
    public decimal? PaidAmount { get; set; }
    public string? PaymentMethod { get; set; }
    public string? Observation { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class RegisterPaymentRequest
{
    public Guid StudentId { get; set; }
    public int Year { get; set; }
    public int Month { get; set; }
    public decimal Amount { get; set; }
    public string? PaymentMethod { get; set; }
    public string? Observation { get; set; }
}

public class FinancialSummaryDto
{
    public int TotalStudents { get; set; }
    public int ActiveStudents { get; set; }
    public int PendingPayments { get; set; }
    public int OverduePayments { get; set; }
    public decimal TotalExpected { get; set; }
    public decimal TotalReceived { get; set; }
    public decimal TotalOverdue { get; set; }
    public IEnumerable<MonthlyPaymentDto> RecentPayments { get; set; } = new List<MonthlyPaymentDto>();
    public IEnumerable<StudentPaymentSummaryDto> StudentsWithPendingPayments { get; set; } = new List<StudentPaymentSummaryDto>();
}

public class StudentPaymentSummaryDto
{
    public Guid StudentId { get; set; }
    public string StudentName { get; set; } = string.Empty;
    public decimal AmountDue { get; set; }
    public int OverdueMonths { get; set; }
    public string Status { get; set; } = string.Empty;
}