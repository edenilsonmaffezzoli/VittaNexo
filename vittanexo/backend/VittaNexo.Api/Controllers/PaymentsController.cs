using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using VittaNexo.Application.DTOs;
using VittaNexo.Application.Services;
using VittaNexo.Domain.Entities;

namespace VittaNexo.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = "Client,Student")]
public class PaymentsController : ControllerBase
{
    private readonly IPaymentService _paymentService;
    private readonly string _currentUserRole;

    public PaymentsController(IPaymentService paymentService, IHttpContextAccessor httpContextAccessor)
    {
        _paymentService = paymentService;
        _currentUserRole = httpContextAccessor.HttpContext?.User.FindFirst(ClaimTypes.Role)?.Value ?? "";
    }

    /// <summary>
    /// Lista todos os pagamentos (apenas Cliente).
    /// </summary>
    [HttpGet]
    [Authorize(Roles = "Client")]
    public async Task<ActionResult<IEnumerable<MonthlyPaymentDto>>> GetAll(
        [FromQuery] int? year = null,
        [FromQuery] int? month = null,
        [FromQuery] PaymentStatus? status = null)
    {
        var payments = await _paymentService.GetAllAsync(year, month, status);
        return Ok(payments);
    }

    /// <summary>
    /// Obtém um pagamento pelo ID (apenas Cliente).
    /// </summary>
    [HttpGet("{id:guid}")]
    [Authorize(Roles = "Client")]
    public async Task<ActionResult<MonthlyPaymentDto>> GetById(Guid id)
    {
        var payment = await _paymentService.GetByIdAsync(id);
        if (payment == null)
            return NotFound(new { message = "Pagamento não encontrado" });

        return Ok(payment);
    }

    /// <summary>
    /// Lista os pagamentos do aluno logado.
    /// </summary>
    [HttpGet("my")]
    [Authorize(Roles = "Student")]
    public async Task<ActionResult<IEnumerable<MonthlyPaymentDto>>> GetMyPayments()
    {
        var studentIdClaim = User.FindFirst("studentId")?.Value;
        if (string.IsNullOrEmpty(studentIdClaim))
            return BadRequest(new { message = "Aluno não encontrado para este usuário" });

        var studentId = Guid.Parse(studentIdClaim);
        var payments = await _paymentService.GetByStudentAsync(studentId);
        return Ok(payments);
    }

    /// <summary>
    /// Lista os pagamentos de um aluno específico (apenas Cliente).
    /// </summary>
    [HttpGet("student/{studentId:guid}")]
    [Authorize(Roles = "Client")]
    public async Task<ActionResult<IEnumerable<MonthlyPaymentDto>>> GetByStudent(Guid studentId)
    {
        var payments = await _paymentService.GetByStudentAsync(studentId);
        return Ok(payments);
    }

    /// <summary>
    /// Obtém um pagamento específico do aluno (apenas Cliente).
    /// </summary>
    [HttpGet("student/{studentId:guid}/{year:int}/{month:int}")]
    [Authorize(Roles = "Client")]
    public async Task<ActionResult<MonthlyPaymentDto>> GetByStudentYearMonth(
        Guid studentId, int year, int month)
    {
        var payment = await _paymentService.GetByStudentYearMonthAsync(studentId, year, month);
        if (payment == null)
            return NotFound(new { message = "Pagamento não encontrado" });

        return Ok(payment);
    }

    /// <summary>
    /// Registra um pagamento (apenas Cliente).
    /// </summary>
    [HttpPost("register")]
    [Authorize(Roles = "Client")]
    public async Task<ActionResult<MonthlyPaymentDto>> RegisterPayment([FromBody] RegisterPaymentRequest request)
    {
        try
        {
            var payment = await _paymentService.RegisterPaymentAsync(request);
            return Ok(payment);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    /// <summary>
    /// Obtém o resumo financeiro (apenas Cliente).
    /// </summary>
    [HttpGet("summary")]
    [Authorize(Roles = "Client")]
    public async Task<ActionResult<FinancialSummaryDto>> GetSummary()
    {
        var summary = await _paymentService.GetFinancialSummaryAsync();
        return Ok(summary);
    }

    /// <summary>
    /// Gera mensalidades para o mês (apenas Cliente).
    /// </summary>
    [HttpPost("generate/{year:int}/{month:int}")]
    [Authorize(Roles = "Client")]
    public async Task<ActionResult> GenerateMonthlyPayments(int year, int month)
    {
        await _paymentService.GenerateMonthlyPaymentsAsync(year, month);
        return NoContent();
    }
}