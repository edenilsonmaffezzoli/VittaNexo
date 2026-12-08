using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using VittaNexo.Application.DTOs;
using VittaNexo.Application.Services;

namespace VittaNexo.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = "Client,Student")]
public class SchedulingsController : ControllerBase
{
    private readonly ISchedulingService _schedulingService;
    private readonly Guid _currentUserId;
    private readonly string _currentUsername;
    private readonly string _currentUserRole;

    public SchedulingsController(ISchedulingService schedulingService, IHttpContextAccessor httpContextAccessor)
    {
        _schedulingService = schedulingService;
        _currentUserId = Guid.Parse(httpContextAccessor.HttpContext?.User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? Guid.Empty.ToString());
        _currentUsername = httpContextAccessor.HttpContext?.User.FindFirst(ClaimTypes.Name)?.Value ?? "";
        _currentUserRole = httpContextAccessor.HttpContext?.User.FindFirst(ClaimTypes.Role)?.Value ?? "";
    }

    /// <summary>
    /// Lista todos os agendamentos (apenas Cliente), com filtros opcionais de Atividade e de
    /// Profissional Responsável (9.4).
    /// </summary>
    [HttpGet]
    [Authorize(Roles = "Client")]
    public async Task<ActionResult<IEnumerable<SchedulingDto>>> GetAll(
        [FromQuery] DateTime? startDate = null,
        [FromQuery] DateTime? endDate = null,
        [FromQuery] Guid? studentId = null,
        [FromQuery] Guid? activityId = null,
        [FromQuery] Guid? professionalId = null)
    {
        var schedulings = await _schedulingService.GetAllAsync(startDate, endDate, studentId, activityId, professionalId);
        return Ok(schedulings);
    }

    /// <summary>
    /// Lista os agendamentos do aluno logado.
    /// </summary>
    [HttpGet("my")]
    [Authorize(Roles = "Student")]
    public async Task<ActionResult<IEnumerable<SchedulingDto>>> GetMySchedulings(
        [FromQuery] DateTime? startDate = null,
        [FromQuery] DateTime? endDate = null)
    {
        var studentIdClaim = User.FindFirst("studentId")?.Value;
        if (string.IsNullOrEmpty(studentIdClaim))
            return BadRequest(new { message = "Aluno não encontrado para este usuário" });

        var studentId = Guid.Parse(studentIdClaim);
        var schedulings = await _schedulingService.GetByStudentAsync(studentId, startDate, endDate);
        return Ok(schedulings);
    }

    /// <summary>
    /// Lista os agendamentos de um aluno específico (apenas Cliente).
    /// </summary>
    [HttpGet("student/{studentId:guid}")]
    [Authorize(Roles = "Client")]
    public async Task<ActionResult<IEnumerable<SchedulingDto>>> GetByStudent(
        Guid studentId,
        [FromQuery] DateTime? startDate = null,
        [FromQuery] DateTime? endDate = null)
    {
        var schedulings = await _schedulingService.GetByStudentAsync(studentId, startDate, endDate);
        return Ok(schedulings);
    }

    /// <summary>
    /// Obtém um agendamento pelo ID.
    /// </summary>
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<SchedulingDto>> GetById(Guid id)
    {
        var scheduling = await _schedulingService.GetByIdAsync(id);
        if (scheduling == null)
            return NotFound(new { message = "Agendamento não encontrado" });

        // Alunos só podem ver seus próprios agendamentos
        if (_currentUserRole == "Student")
        {
            var studentIdClaim = User.FindFirst("studentId")?.Value;
            if (string.IsNullOrEmpty(studentIdClaim) || Guid.Parse(studentIdClaim) != scheduling.StudentId)
                return Forbid();
        }

        return Ok(scheduling);
    }

    /// <summary>
    /// Cria um novo agendamento.
    /// </summary>
    [HttpPost]
    public async Task<ActionResult<SchedulingDto>> Create([FromBody] CreateSchedulingRequest request)
    {
        try
        {
            // Alunos só podem agendar para si mesmos
            if (_currentUserRole == "Student")
            {
                var studentIdClaim = User.FindFirst("studentId")?.Value;
                if (string.IsNullOrEmpty(studentIdClaim) || Guid.Parse(studentIdClaim) != request.StudentId)
                    return Forbid();
            }

            var scheduling = await _schedulingService.CreateAsync(request);
            return CreatedAtAction(nameof(GetById), new { id = scheduling.Id }, scheduling);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    /// <summary>
    /// Cria agendamentos recorrentes.
    /// </summary>
    [HttpPost("recurring")]
    public async Task<ActionResult<RecurringSchedulingResult>> CreateRecurring([FromBody] RecurringSchedulingRequest request)
    {
        try
        {
            // Alunos só podem criar recorrência para si mesmos
            if (_currentUserRole == "Student")
            {
                var studentIdClaim = User.FindFirst("studentId")?.Value;
                if (string.IsNullOrEmpty(studentIdClaim) || Guid.Parse(studentIdClaim) != request.StudentId)
                    return Forbid();
            }

            var result = await _schedulingService.CreateRecurringAsync(request);
            return Ok(result);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    /// <summary>
    /// Transfere um agendamento para outro horário.
    /// </summary>
    [HttpPost("transfer")]
    public async Task<ActionResult<SchedulingDto>> Transfer([FromBody] TransferSchedulingRequest request)
    {
        try
        {
            var existingScheduling = await _schedulingService.GetByIdAsync(request.SchedulingId);
            if (existingScheduling == null)
                return NotFound(new { message = "Agendamento não encontrado" });

            // Alunos só podem transferir seus próprios agendamentos
            if (_currentUserRole == "Student")
            {
                var studentIdClaim = User.FindFirst("studentId")?.Value;
                if (string.IsNullOrEmpty(studentIdClaim) || Guid.Parse(studentIdClaim) != existingScheduling.StudentId)
                    return Forbid();
            }

            var scheduling = await _schedulingService.TransferAsync(request);
            return Ok(scheduling);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    /// <summary>
    /// Cancela um agendamento.
    /// </summary>
    [HttpPost("cancel")]
    public async Task<ActionResult> Cancel([FromBody] CancelSchedulingRequest request)
    {
        try
        {
            var existingScheduling = await _schedulingService.GetByIdAsync(request.SchedulingId);
            if (existingScheduling == null)
                return NotFound(new { message = "Agendamento não encontrado" });

            // Alunos só podem cancelar seus próprios agendamentos
            if (_currentUserRole == "Student")
            {
                var studentIdClaim = User.FindFirst("studentId")?.Value;
                if (string.IsNullOrEmpty(studentIdClaim) || Guid.Parse(studentIdClaim) != existingScheduling.StudentId)
                    return Forbid();
            }

            var result = await _schedulingService.CancelAsync(request.SchedulingId, request.Reason);
            if (!result)
                return NotFound(new { message = "Agendamento não encontrado" });

            return NoContent();
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    /// <summary>
    /// Verifica se o aluno pode agendar (não está com pendência).
    /// </summary>
    [HttpGet("can-schedule/{studentId:guid}")]
    [Authorize(Roles = "Client")]
    public async Task<ActionResult<bool>> CanStudentSchedule(Guid studentId)
    {
        var canSchedule = await _schedulingService.CanStudentScheduleAsync(studentId);
        return Ok(canSchedule);
    }
}