using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using VittaNexo.Application.DTOs;
using VittaNexo.Application.Interfaces;
using VittaNexo.Application.Services;
using VittaNexo.Domain.Entities;

namespace VittaNexo.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class StudentsController : ControllerBase
{
    private readonly IStudentService _studentService;
    private readonly Guid _currentUserId;
    private readonly string _currentUsername;
    private readonly string _currentUserRole;

    public StudentsController(IStudentService studentService, IHttpContextAccessor httpContextAccessor)
    {
        _studentService = studentService;
        _currentUserId = Guid.Parse(httpContextAccessor.HttpContext?.User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? Guid.Empty.ToString());
        _currentUsername = httpContextAccessor.HttpContext?.User.FindFirst(ClaimTypes.Name)?.Value ?? "";
        _currentUserRole = httpContextAccessor.HttpContext?.User.FindFirst(ClaimTypes.Role)?.Value ?? "";
    }

    /// <summary>
    /// Lista todos os alunos (apenas ADMIN).
    /// </summary>
    [HttpGet]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<IEnumerable<StudentDto>>> GetAll([FromQuery] bool? isActive = null)
    {
        var students = await _studentService.GetAllAsync(isActive);
        return Ok(students);
    }

    /// <summary>
    /// Obtém um aluno pelo ID.
    /// </summary>
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<StudentDto>> GetById(Guid id)
    {
        // Alunos só podem ver a si mesmos
        if (_currentUserRole == "Student")
        {
            var studentIdClaim = User.FindFirst("studentId")?.Value;
            if (string.IsNullOrEmpty(studentIdClaim) || Guid.Parse(studentIdClaim) != id)
                return Forbid();
        }

        var student = await _studentService.GetByIdAsync(id);
        if (student == null)
            return NotFound(new { message = "Aluno não encontrado" });

        return Ok(student);
    }

    /// <summary>
    /// Obtém os dados do aluno logado.
    /// </summary>
    [HttpGet("me")]
    public async Task<ActionResult<StudentDto>> GetMe()
    {
        var studentIdClaim = User.FindFirst("studentId")?.Value;
        if (string.IsNullOrEmpty(studentIdClaim))
            return NotFound(new { message = "Aluno não encontrado para este usuário" });

        var studentId = Guid.Parse(studentIdClaim);
        var student = await _studentService.GetByIdAsync(studentId);
        if (student == null)
            return NotFound(new { message = "Aluno não encontrado" });

        return Ok(student);
    }

    /// <summary>
    /// Cria um novo aluno (apenas ADMIN).
    /// </summary>
    [HttpPost]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<StudentDto>> Create([FromBody] CreateStudentRequest request)
    {
        try
        {
            var student = await _studentService.CreateAsync(request);
            return CreatedAtAction(nameof(GetById), new { id = student.Id }, student);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    /// <summary>
    /// Atualiza um aluno (apenas ADMIN).
    /// </summary>
    [HttpPut("{id:guid}")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<StudentDto>> Update(Guid id, [FromBody] UpdateStudentRequest request)
    {
        try
        {
            var student = await _studentService.UpdateAsync(id, request);
            return Ok(student);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    /// <summary>
    /// Desativa um aluno (apenas ADMIN).
    /// </summary>
    [HttpDelete("{id:guid}")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult> Deactivate(Guid id)
    {
        var result = await _studentService.DeactivateAsync(id);
        if (!result)
            return NotFound(new { message = "Aluno não encontrado" });

        return NoContent();
    }

    /// <summary>
    /// Ativa um aluno (apenas ADMIN).
    /// </summary>
    [HttpPost("{id:guid}/activate")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult> Activate(Guid id)
    {
        var result = await _studentService.ActivateAsync(id);
        if (!result)
            return NotFound(new { message = "Aluno não encontrado" });

        return NoContent();
    }

    /// <summary>
    /// Lista alunos com pagamentos pendentes (apenas ADMIN).
    /// </summary>
    [HttpGet("pending")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<IEnumerable<StudentDto>>> GetWithPendingPayments()
    {
        var students = await _studentService.GetWithPendingPaymentsAsync();
        return Ok(students);
    }
}