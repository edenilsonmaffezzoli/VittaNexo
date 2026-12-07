using VittaNexo.Application.DTOs;
using VittaNexo.Application.Interfaces;
using VittaNexo.Domain.Entities;

namespace VittaNexo.Application.Services;

public interface IStudentService
{
    Task<IEnumerable<StudentDto>> GetAllAsync(bool? isActive = null);
    Task<StudentDto?> GetByIdAsync(Guid id);
    Task<StudentDto> CreateAsync(CreateStudentRequest request);
    Task<StudentDto> UpdateAsync(Guid id, UpdateStudentRequest request);
    Task<bool> DeactivateAsync(Guid id);
    Task<bool> ActivateAsync(Guid id);
    Task<IEnumerable<StudentDto>> GetWithPendingPaymentsAsync();
    Task<bool> HasPaymentPendingAsync(Guid studentId);

    /// <summary>
    /// Redefine a senha do Usuário do Aluno com uma senha provisória: liga a troca obrigatória e
    /// invalida os tokens anteriores. Retorna false quando o Aluno não existe (ou é de outro Cliente).
    /// </summary>
    Task<bool> ResetPasswordAsync(Guid studentId, string? temporaryPassword);
}

public class StudentService : IStudentService
{
    public const string StudentLimitReachedMessage = "Limite de alunos do plano atingido";
    public const string ClientNotIdentifiedMessage = "Cliente não identificado";

    private readonly IStudentRepository _studentRepository;
    private readonly IUserRepository _userRepository;
    private readonly IMonthlyPaymentRepository _paymentRepository;
    private readonly ISchedulingRepository _schedulingRepository;
    private readonly IAuditLogRepository _auditLogRepository;
    private readonly IClientRepository _clientRepository;
    private readonly ITenantContext _tenant;
    private readonly Guid _currentUserId;
    private readonly string _currentUsername;

    public StudentService(
        IStudentRepository studentRepository,
        IUserRepository userRepository,
        IMonthlyPaymentRepository paymentRepository,
        ISchedulingRepository schedulingRepository,
        IAuditLogRepository auditLogRepository,
        IClientRepository clientRepository,
        ITenantContext tenant,
        Guid currentUserId,
        string currentUsername)
    {
        _studentRepository = studentRepository;
        _userRepository = userRepository;
        _paymentRepository = paymentRepository;
        _schedulingRepository = schedulingRepository;
        _auditLogRepository = auditLogRepository;
        _clientRepository = clientRepository;
        _tenant = tenant;
        _currentUserId = currentUserId;
        _currentUsername = currentUsername;
    }

    public async Task<IEnumerable<StudentDto>> GetAllAsync(bool? isActive = null)
    {
        var students = await _studentRepository.GetAllAsync(isActive);
        var result = new List<StudentDto>();

        foreach (var student in students)
        {
            var dto = await MapToDto(student);
            result.Add(dto);
        }

        return result;
    }

    public async Task<StudentDto?> GetByIdAsync(Guid id)
    {
        var student = await _studentRepository.GetByIdAsync(id);
        if (student == null) return null;
        return await MapToDto(student);
    }

    public async Task<StudentDto> CreateAsync(CreateStudentRequest request)
    {
        var clientId = RequireClientId();

        // Senha provisória: validada antes de qualquer gravação
        PasswordService.ValidateTemporary(request.Password);

        // Verificar se o usuário já existe
        if (await _userRepository.ExistsAsync(request.Username))
            throw new InvalidOperationException("Nome de usuário já existe");

        // Limite de alunos ativos do plano do Cliente
        await EnsureBelowStudentLimitAsync(clientId);

        // Criar usuário com a senha provisória e troca obrigatória no primeiro acesso.
        // O User não tem filtro por Cliente, então o vínculo é gravado explicitamente.
        var user = new User
        {
            Username = request.Username,
            Role = UserRole.Student,
            ClientId = clientId
        };
        PasswordService.SetTemporary(user, request.Password);
        await _userRepository.CreateAsync(user);

        // Criar student
        var student = new Student
        {
            Name = request.Name,
            Email = request.Email,
            Phone = request.Phone,
            WeeklyFrequency = request.WeeklyFrequency,
            MonthlyAmount = request.MonthlyAmount,
            DueDay = request.DueDay,
            UserId = user.Id
        };
        student = await _studentRepository.CreateAsync(student);

        // Atualizar usuário com studentId
        user.StudentId = student.Id;
        await _userRepository.UpdateAsync(user);

        // Gerar mensalidade do mês atual
        var now = DateTime.UtcNow;
        await _paymentRepository.GenerateMonthlyPaymentsAsync(student.Id, now.Year, now.Month);

        // Log de auditoria
        await _auditLogRepository.CreateAsync(new AuditLog
        {
            UserId = _currentUserId,
            Username = _currentUsername,
            Operation = AuditOperations.Create,
            EntityName = nameof(Student),
            EntityId = student.Id,
            NewValue = System.Text.Json.JsonSerializer.Serialize(new { student.Name, student.Email })
        });

        return await MapToDto(student);
    }

    public async Task<StudentDto> UpdateAsync(Guid id, UpdateStudentRequest request)
    {
        var student = await _studentRepository.GetByIdAsync(id);
        if (student == null)
            throw new InvalidOperationException("Aluno não encontrado");

        // Reativar pela edição também respeita o limite de alunos do plano
        if (!student.IsActive && request.IsActive)
            await EnsureBelowStudentLimitAsync(RequireClientId());

        var previousValue = System.Text.Json.JsonSerializer.Serialize(new
        {
            student.Name,
            student.Email,
            student.WeeklyFrequency,
            student.MonthlyAmount,
            student.DueDay,
            student.IsActive
        });

        student.Name = request.Name;
        student.Email = request.Email;
        student.Phone = request.Phone;
        student.WeeklyFrequency = request.WeeklyFrequency;
        student.MonthlyAmount = request.MonthlyAmount;
        student.DueDay = request.DueDay;
        student.IsActive = request.IsActive;
        student.UpdatedAt = DateTime.UtcNow;

        student = await _studentRepository.UpdateAsync(student);

        // Log de auditoria
        await _auditLogRepository.CreateAsync(new AuditLog
        {
            UserId = _currentUserId,
            Username = _currentUsername,
            Operation = AuditOperations.Update,
            EntityName = nameof(Student),
            EntityId = student.Id,
            PreviousValue = previousValue,
            NewValue = System.Text.Json.JsonSerializer.Serialize(new
            {
                student.Name,
                student.Email,
                student.WeeklyFrequency,
                student.MonthlyAmount,
                student.DueDay,
                student.IsActive
            })
        });

        return await MapToDto(student);
    }

    public async Task<bool> DeactivateAsync(Guid id)
    {
        var student = await _studentRepository.GetByIdAsync(id);
        if (student == null) return false;

        student.IsActive = false;
        student.UpdatedAt = DateTime.UtcNow;
        await _studentRepository.UpdateAsync(student);

        await _auditLogRepository.CreateAsync(new AuditLog
        {
            UserId = _currentUserId,
            Username = _currentUsername,
            Operation = AuditOperations.Update,
            EntityName = nameof(Student),
            EntityId = student.Id,
            NewValue = "{\"IsActive\":false}"
        });

        return true;
    }

    public async Task<bool> ActivateAsync(Guid id)
    {
        var student = await _studentRepository.GetByIdAsync(id);
        if (student == null) return false;

        // Já ativo: nada muda e o limite não se aplica
        if (student.IsActive) return true;

        await EnsureBelowStudentLimitAsync(RequireClientId());

        student.IsActive = true;
        student.UpdatedAt = DateTime.UtcNow;
        await _studentRepository.UpdateAsync(student);

        await _auditLogRepository.CreateAsync(new AuditLog
        {
            UserId = _currentUserId,
            Username = _currentUsername,
            Operation = AuditOperations.Update,
            EntityName = nameof(Student),
            EntityId = student.Id,
            NewValue = "{\"IsActive\":true}"
        });

        return true;
    }

    public async Task<IEnumerable<StudentDto>> GetWithPendingPaymentsAsync()
    {
        var students = await _studentRepository.GetWithPendingPaymentsAsync();
        var result = new List<StudentDto>();

        foreach (var student in students)
        {
            var dto = await MapToDto(student);
            result.Add(dto);
        }

        return result;
    }

    public async Task<bool> HasPaymentPendingAsync(Guid studentId)
    {
        return await _paymentRepository.HasOverduePaymentsAsync(studentId);
    }

    public async Task<bool> ResetPasswordAsync(Guid studentId, string? temporaryPassword)
    {
        // O filtro global por Cliente faz o Aluno de outro Cliente aparecer como inexistente (404)
        var student = await _studentRepository.GetByIdAsync(studentId);
        if (student == null) return false;

        var user = await _userRepository.GetByIdAsync(student.UserId)
            ?? throw new InvalidOperationException("Usuário do aluno não encontrado");

        // Grava o hash, liga a troca obrigatória e incrementa o TokenVersion (tokens antigos deixam de valer)
        PasswordService.SetTemporary(user, temporaryPassword);
        await _userRepository.UpdateAsync(user);

        // Auditoria sem a senha e sem o hash
        await _auditLogRepository.CreateAsync(new AuditLog
        {
            UserId = _currentUserId,
            Username = _currentUsername,
            Operation = AuditOperations.ResetPassword,
            EntityName = nameof(User),
            EntityId = user.Id,
            NewValue = System.Text.Json.JsonSerializer.Serialize(new
            {
                StudentId = student.Id,
                user.Username,
                user.MustChangePassword
            })
        });

        return true;
    }

    private Guid RequireClientId() =>
        _tenant.ClientId ?? throw new InvalidOperationException(ClientNotIdentifiedMessage);

    /// <summary>Recusa a operação quando Alunos_Ativos já alcançou o Limite_de_Alunos do Cliente.</summary>
    private async Task EnsureBelowStudentLimitAsync(Guid clientId)
    {
        var client = await _clientRepository.GetByIdAsync(clientId)
            ?? throw new InvalidOperationException(ClientNotIdentifiedMessage);

        var activeStudents = await _studentRepository.CountActiveForClientAsync(clientId);
        if (activeStudents >= client.MaxStudents)
            throw new InvalidOperationException(StudentLimitReachedMessage);
    }

    private async Task<StudentDto> MapToDto(Student student)
    {
        var now = DateTime.UtcNow;
        var weekStart = WeekCalendar.StartOfWeek(WeekCalendar.Today(now));
        var weekEnd = weekStart.AddDays(7);

        var scheduledCount = await _schedulingRepository.GetWeeklyScheduledCountAsync(student.Id, weekStart);
        var hasOverdue = await _paymentRepository.HasOverduePaymentsAsync(student.Id);

        return new StudentDto
        {
            Id = student.Id,
            Name = student.Name,
            Email = student.Email,
            Phone = student.Phone,
            WeeklyFrequency = student.WeeklyFrequency,
            MonthlyAmount = student.MonthlyAmount,
            DueDay = student.DueDay,
            IsActive = student.IsActive,
            PaymentStatus = hasOverdue ? "Acesso com pendência" : "Regular",
            UsedClassesThisWeek = scheduledCount,
            RemainingClassesThisWeek = Math.Max(0, student.WeeklyFrequency - scheduledCount),
            CreatedAt = student.CreatedAt
        };
    }
}