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
    public const string EnrollmentFrequencyMessage = "A frequência semanal deve ficar entre 1 e 14 aulas";
    public const string DuplicateEnrollmentMessage = "A mesma atividade aparece mais de uma vez";
    public const string InactiveActivityMessage = "Escolha uma atividade ativa";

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

        // Matrículas: validadas antes de qualquer gravação
        var enrollmentPlan = await PlanEnrollmentsAsync(
            Array.Empty<StudentActivity>(),
            request.Enrollments ?? new List<EnrollmentRequest>());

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
            MonthlyAmount = request.MonthlyAmount,
            DueDay = request.DueDay,
            UserId = user.Id
        };
        // O Aluno e as Matrículas são gravados juntos; o ClientId vem do Cliente do token
        foreach (var enrollment in enrollmentPlan.Added)
        {
            enrollment.StudentId = student.Id;
            student.Enrollments.Add(enrollment);
        }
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

        if (student.Enrollments.Count > 0)
            await AuditEnrollmentsAsync(student.Id, new List<EnrollmentSnapshot>(), Snapshot(student.Enrollments));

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

        // Lista nula mantém as Matrículas; uma lista substitui as atuais (3.1). Tudo é validado
        // antes de alterar o Aluno.
        EnrollmentPlan? enrollmentPlan = request.Enrollments is null
            ? null
            : await PlanEnrollmentsAsync(student.Enrollments.ToList(), request.Enrollments);
        var previousEnrollments = Snapshot(student.Enrollments);

        var previousValue = System.Text.Json.JsonSerializer.Serialize(new
        {
            student.Name,
            student.Email,
            student.MonthlyAmount,
            student.DueDay,
            student.IsActive
        });

        student.Name = request.Name;
        student.Email = request.Email;
        student.Phone = request.Phone;
        student.MonthlyAmount = request.MonthlyAmount;
        student.DueDay = request.DueDay;
        student.IsActive = request.IsActive;
        student.UpdatedAt = DateTime.UtcNow;

        if (enrollmentPlan is null)
        {
            student = await _studentRepository.UpdateAsync(student);
        }
        else
        {
            // Matrícula removida não cancela as Aulas_Futuras do Aluno nessa Atividade (3.7)
            ApplyEnrollmentPlan(student, enrollmentPlan);
            await _studentRepository.UpdateWithEnrollmentsAsync(student, enrollmentPlan.Added, enrollmentPlan.Removed);
        }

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
                student.MonthlyAmount,
                student.DueDay,
                student.IsActive
            })
        });

        var newEnrollments = Snapshot(student.Enrollments);
        if (EnrollmentsChanged(previousEnrollments, newEnrollments))
            await AuditEnrollmentsAsync(student.Id, previousEnrollments, newEnrollments);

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

    /// <summary>Matrículas planejadas: incluídas, removidas e com nova Frequência_Semanal.</summary>
    private sealed record EnrollmentPlan(
        List<StudentActivity> Added,
        List<StudentActivity> Removed,
        List<(StudentActivity Enrollment, int WeeklyFrequency)> Updated);

    /// <summary>Matrícula registrada na auditoria.</summary>
    private sealed record EnrollmentSnapshot(Guid ActivityId, string ActivityName, int WeeklyFrequency);

    /// <summary>
    /// Valida a lista pedida contra as Matrículas atuais sem alterar nada (3.2 a 3.5). Matrícula nova
    /// exige Atividade ativa do Cliente; as já existentes continuam mesmo em Atividade inativa.
    /// </summary>
    private async Task<EnrollmentPlan> PlanEnrollmentsAsync(
        IReadOnlyCollection<StudentActivity> current,
        IReadOnlyList<EnrollmentRequest> requested)
    {
        if (requested.Any(r => r is null
                || r.WeeklyFrequency < StudentActivity.MinWeeklyFrequency
                || r.WeeklyFrequency > StudentActivity.MaxWeeklyFrequency))
            throw new InvalidOperationException(EnrollmentFrequencyMessage);

        if (requested.GroupBy(r => r.ActivityId).Any(g => g.Count() > 1))
            throw new InvalidOperationException(DuplicateEnrollmentMessage);

        var currentByActivity = current
            .GroupBy(e => e.ActivityId)
            .ToDictionary(g => g.Key, g => g.First());

        var newRequests = requested.Where(r => !currentByActivity.ContainsKey(r.ActivityId)).ToList();
        // Busca com o filtro por Cliente: Atividade de outro Cliente não é encontrada
        var activities = newRequests.Count == 0
            ? new Dictionary<Guid, Activity>()
            : (await _studentRepository.GetActivitiesByIdsAsync(newRequests.Select(r => r.ActivityId).ToList()))
                .ToDictionary(a => a.Id);

        var added = new List<StudentActivity>();
        foreach (var request in newRequests)
        {
            if (!activities.TryGetValue(request.ActivityId, out var activity) || !activity.IsActive)
                throw new InvalidOperationException(InactiveActivityMessage);

            added.Add(new StudentActivity
            {
                ActivityId = activity.Id,
                Activity = activity,
                WeeklyFrequency = request.WeeklyFrequency
            });
        }

        var updated = requested
            .Where(r => currentByActivity.TryGetValue(r.ActivityId, out var e) && e.WeeklyFrequency != r.WeeklyFrequency)
            .Select(r => (currentByActivity[r.ActivityId], r.WeeklyFrequency))
            .ToList();

        var requestedIds = requested.Select(r => r.ActivityId).ToHashSet();
        var removed = current.Where(e => !requestedIds.Contains(e.ActivityId)).ToList();

        return new EnrollmentPlan(added, removed, updated);
    }

    private static void ApplyEnrollmentPlan(Student student, EnrollmentPlan plan)
    {
        foreach (var (enrollment, weeklyFrequency) in plan.Updated)
            enrollment.WeeklyFrequency = weeklyFrequency;

        foreach (var enrollment in plan.Removed)
            student.Enrollments.Remove(enrollment);

        foreach (var enrollment in plan.Added)
        {
            enrollment.StudentId = student.Id;
            student.Enrollments.Add(enrollment);
        }
    }

    private static List<EnrollmentSnapshot> Snapshot(IEnumerable<StudentActivity> enrollments) =>
        enrollments
            .Select(e => new EnrollmentSnapshot(e.ActivityId, e.Activity?.Name ?? string.Empty, e.WeeklyFrequency))
            .OrderBy(e => e.ActivityName, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(e => e.ActivityId)
            .ToList();

    private static bool EnrollmentsChanged(List<EnrollmentSnapshot> previous, List<EnrollmentSnapshot> current) =>
        !previous.Select(e => (e.ActivityId, e.WeeklyFrequency)).ToHashSet()
            .SetEquals(current.Select(e => (e.ActivityId, e.WeeklyFrequency)));

    /// <summary>Registra as Matrículas anteriores e as novas do Aluno (13.2).</summary>
    private Task AuditEnrollmentsAsync(Guid studentId, List<EnrollmentSnapshot> previous, List<EnrollmentSnapshot> current) =>
        _auditLogRepository.CreateAsync(new AuditLog
        {
            UserId = _currentUserId,
            Username = _currentUsername,
            Operation = AuditOperations.UpdateEnrollments,
            EntityName = nameof(Student),
            EntityId = studentId,
            PreviousValue = System.Text.Json.JsonSerializer.Serialize(previous),
            NewValue = System.Text.Json.JsonSerializer.Serialize(current)
        });

    private async Task<StudentDto> MapToDto(Student student)
    {
        var weekStart = WeekCalendar.StartOfWeek(WeekCalendar.Today(DateTime.UtcNow));

        // Agendamentos do Aluno na Semana atual, para o uso por Matrícula
        var bookings = student.Enrollments.Count == 0
            ? new List<Scheduling>()
            : (await _schedulingRepository.GetByStudentIdAsync(student.Id, weekStart, weekStart.AddDays(7))
                ?? Enumerable.Empty<Scheduling>()).ToList();
        var hasOverdue = await _paymentRepository.HasOverduePaymentsAsync(student.Id);

        var enrollments = student.Enrollments
            .Select(e =>
            {
                var used = ActivityRules.WeeklyUsage(bookings, student.Id, e.ActivityId, weekStart);
                return new StudentEnrollmentDto
                {
                    ActivityId = e.ActivityId,
                    ActivityName = e.Activity?.Name ?? string.Empty,
                    // Matrícula lida sem a Atividade carregada conta como ativa
                    ActivityIsActive = e.Activity?.IsActive != false,
                    WeeklyFrequency = e.WeeklyFrequency,
                    UsedThisWeek = used,
                    RemainingThisWeek = Math.Max(0, e.WeeklyFrequency - used)
                };
            })
            .OrderBy(e => e.ActivityName, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(e => e.ActivityId)
            .ToList();

        // Totais antigos: soma das Matrículas em Atividades ativas
        var active = enrollments.Where(e => e.ActivityIsActive).ToList();

        return new StudentDto
        {
            Id = student.Id,
            Name = student.Name,
            Email = student.Email,
            Phone = student.Phone,
            WeeklyFrequency = active.Sum(e => e.WeeklyFrequency),
            MonthlyAmount = student.MonthlyAmount,
            DueDay = student.DueDay,
            IsActive = student.IsActive,
            PaymentStatus = hasOverdue ? "Acesso com pendência" : "Regular",
            UsedClassesThisWeek = active.Sum(e => e.UsedThisWeek),
            RemainingClassesThisWeek = active.Sum(e => e.RemainingThisWeek),
            CreatedAt = student.CreatedAt,
            Enrollments = enrollments
        };
    }
}