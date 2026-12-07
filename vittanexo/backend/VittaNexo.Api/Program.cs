using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using System.Text;
using VittaNexo.Application.DTOs;
using VittaNexo.Application.Interfaces;
using VittaNexo.Application.Services;
using VittaNexo.Domain.Entities;
using VittaNexo.Infrastructure;
using VittaNexo.Infrastructure.Data;

var builder = WebApplication.CreateBuilder(args);

// Render (e outros hosts de contêiner) informam a porta pela variável PORT.
var renderPort = Environment.GetEnvironmentVariable("PORT");
if (!string.IsNullOrWhiteSpace(renderPort))
{
    builder.WebHost.UseUrls($"http://0.0.0.0:{renderPort}");
}

// Atrás do proxy do Render o HTTPS termina no proxy; estes cabeçalhos informam o esquema e o IP originais.
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});

// CORS: só as origens listadas em Cors:AllowedOrigins (separadas por vírgula). Sem lista, nenhuma origem externa.
var allowedOrigins = (builder.Configuration["Cors:AllowedOrigins"] ?? string.Empty)
    .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
    {
        if (allowedOrigins.Length > 0)
        {
            policy.WithOrigins(allowedOrigins).AllowAnyHeader().AllowAnyMethod();
        }
    });
});

builder.Services.AddHealthChecks();

// Adicionar serviços ao container
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo { Title = "VittaNexo API", Version = "v1" });
    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Description = "JWT Authorization header using the Bearer scheme",
        Name = "Authorization",
        In = ParameterLocation.Header,
        Type = SecuritySchemeType.ApiKey,
        Scheme = "Bearer"
    });
    c.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference
                {
                    Type = ReferenceType.SecurityScheme,
                    Id = "Bearer"
                }
            },
            Array.Empty<string>()
        }
    });
});

// Database
builder.Services.AddDbContext<VittaNexoDbContext>(options =>
    options.UseNpgsql(
        builder.Configuration.GetConnectionString("DefaultConnection"),
        npgsql => npgsql.MigrationsHistoryTable("__EFMigrationsHistory", VittaNexoDbContext.Schema)));

// JWT Authentication
// A chave vem do user-secrets (desenvolvimento) ou de variável de ambiente Jwt__Secret.
// Sem chave forte, a API não sobe: não existe valor padrão no código.
var jwtSecret = builder.Configuration["Jwt:Secret"];
if (string.IsNullOrWhiteSpace(jwtSecret) || jwtSecret.Length < 32)
{
    throw new InvalidOperationException(
        "Jwt:Secret não configurado ou com menos de 32 caracteres. " +
        "Em desenvolvimento: dotnet user-secrets set \"Jwt:Secret\" \"<valor aleatório>\" no projeto VittaNexo.Api.");
}
builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
})
.AddJwtBearer(options =>
{
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true,
        ValidateAudience = true,
        ValidateLifetime = true,
        ValidateIssuerSigningKey = true,
        ValidIssuer = builder.Configuration["Jwt:Issuer"] ?? "VittaNexo",
        ValidAudience = builder.Configuration["Jwt:Audience"] ?? "VittaNexo",
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSecret))
    };
});

builder.Services.AddAuthorization();

// Infrastructure
builder.Services.AddInfrastructure();

// Services
// Registros manuais dos serviços para ter acesso ao HttpContext
builder.Services.AddScoped<IStudentService>(sp =>
{
    var httpContext = sp.GetRequiredService<IHttpContextAccessor>().HttpContext;
    var userId = Guid.Parse(httpContext?.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? Guid.Empty.ToString());
    var username = httpContext?.User.FindFirst(System.Security.Claims.ClaimTypes.Name)?.Value ?? "";
    
    var studentRepo = sp.GetRequiredService<IStudentRepository>();
    var userRepo = sp.GetRequiredService<IUserRepository>();
    var paymentRepo = sp.GetRequiredService<IMonthlyPaymentRepository>();
    var schedulingRepo = sp.GetRequiredService<ISchedulingRepository>();
    var auditRepo = sp.GetRequiredService<IAuditLogRepository>();
    
    return new StudentService(studentRepo, userRepo, paymentRepo, schedulingRepo, auditRepo, userId, username);
});

builder.Services.AddScoped<ISchedulingService>(sp =>
{
    var httpContext = sp.GetRequiredService<IHttpContextAccessor>().HttpContext;
    var userId = Guid.Parse(httpContext?.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? Guid.Empty.ToString());
    var username = httpContext?.User.FindFirst(System.Security.Claims.ClaimTypes.Name)?.Value ?? "";
    var role = httpContext?.User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value ?? "";
    
    var schedulingRepo = sp.GetRequiredService<ISchedulingRepository>();
    var seriesRepo = sp.GetRequiredService<ISchedulingSeriesRepository>();
    var studentRepo = sp.GetRequiredService<IStudentRepository>();
    var timeBlockRepo = sp.GetRequiredService<ITimeBlockRepository>();
    var paymentRepo = sp.GetRequiredService<IMonthlyPaymentRepository>();
    var auditRepo = sp.GetRequiredService<IAuditLogRepository>();
    
    return new SchedulingService(schedulingRepo, seriesRepo, studentRepo, timeBlockRepo, paymentRepo, auditRepo, userId, username, role);
});

builder.Services.AddScoped<IPaymentService>(sp =>
{
    var httpContext = sp.GetRequiredService<IHttpContextAccessor>().HttpContext;
    var userId = Guid.Parse(httpContext?.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? Guid.Empty.ToString());
    var username = httpContext?.User.FindFirst(System.Security.Claims.ClaimTypes.Name)?.Value ?? "";
    
    var paymentRepo = sp.GetRequiredService<IMonthlyPaymentRepository>();
    var studentRepo = sp.GetRequiredService<IStudentRepository>();
    var auditRepo = sp.GetRequiredService<IAuditLogRepository>();
    
    return new PaymentService(paymentRepo, studentRepo, auditRepo, userId, username);
});

builder.Services.AddHttpContextAccessor();

// Registros manuais dos serviços para ter acesso ao HttpContext
builder.Services.AddScoped<IStudentService>(sp =>
{
    var httpContext = sp.GetRequiredService<IHttpContextAccessor>().HttpContext;
    var userId = Guid.Parse(httpContext?.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? Guid.Empty.ToString());
    var username = httpContext?.User.FindFirst(System.Security.Claims.ClaimTypes.Name)?.Value ?? "";
    
    var studentRepo = sp.GetRequiredService<IStudentRepository>();
    var userRepo = sp.GetRequiredService<IUserRepository>();
    var paymentRepo = sp.GetRequiredService<IMonthlyPaymentRepository>();
    var schedulingRepo = sp.GetRequiredService<ISchedulingRepository>();
    var auditRepo = sp.GetRequiredService<IAuditLogRepository>();
    
    return new StudentService(studentRepo, userRepo, paymentRepo, schedulingRepo, auditRepo, userId, username);
});

builder.Services.AddScoped<ISchedulingService>(sp =>
{
    var httpContext = sp.GetRequiredService<IHttpContextAccessor>().HttpContext;
    var userId = Guid.Parse(httpContext?.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? Guid.Empty.ToString());
    var username = httpContext?.User.FindFirst(System.Security.Claims.ClaimTypes.Name)?.Value ?? "";
    var role = httpContext?.User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value ?? "";
    
    var schedulingRepo = sp.GetRequiredService<ISchedulingRepository>();
    var seriesRepo = sp.GetRequiredService<ISchedulingSeriesRepository>();
    var studentRepo = sp.GetRequiredService<IStudentRepository>();
    var timeBlockRepo = sp.GetRequiredService<ITimeBlockRepository>();
    var paymentRepo = sp.GetRequiredService<IMonthlyPaymentRepository>();
    var auditRepo = sp.GetRequiredService<IAuditLogRepository>();
    
    return new SchedulingService(schedulingRepo, seriesRepo, studentRepo, timeBlockRepo, paymentRepo, auditRepo, userId, username, role);
});

builder.Services.AddScoped<IPaymentService>(sp =>
{
    var httpContext = sp.GetRequiredService<IHttpContextAccessor>().HttpContext;
    var userId = Guid.Parse(httpContext?.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? Guid.Empty.ToString());
    var username = httpContext?.User.FindFirst(System.Security.Claims.ClaimTypes.Name)?.Value ?? "";
    
    var paymentRepo = sp.GetRequiredService<IMonthlyPaymentRepository>();
    var studentRepo = sp.GetRequiredService<IStudentRepository>();
    var auditRepo = sp.GetRequiredService<IAuditLogRepository>();
    
    return new PaymentService(paymentRepo, studentRepo, auditRepo, userId, username);
});

builder.Services.AddScoped<IAuthService, AuthService>();

var app = builder.Build();

// Configurar o pipeline de HTTP
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseForwardedHeaders();

// Em produção o Render força HTTPS na borda; o HSTS orienta o navegador a nunca usar HTTP.
// Não há redirecionamento HTTP->HTTPS aqui: o tráfego interno do Render (inclusive o health check) chega em HTTP.
if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
}

app.UseCors();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapHealthChecks("/health");

// Seed de dados iniciais (usuários de demonstração)
using (var scope = app.Services.CreateScope())
{
    var context = scope.ServiceProvider.GetRequiredService<VittaNexoDbContext>();
    var configuration = scope.ServiceProvider.GetRequiredService<IConfiguration>();
    
    // Aplica as migrations pendentes (cria o schema "vittanexo" e as tabelas na primeira execução).
    await context.Database.MigrateAsync();

    // Dados de demonstração: sempre em desenvolvimento; fora dele só com Seed:DemoData=true
    // (ex.: ambiente de testes no Render). Em produção real, deixar desligado.
    var seedDemoData = app.Environment.IsDevelopment() || configuration.GetValue<bool>("Seed:DemoData");

    // Criar usuários de demonstração se não existirem
    if (seedDemoData && !await context.Users.AnyAsync(u => u.Username == "usuarioteste"))
    {
        var testUser = new User
        {
            Username = "usuarioteste",
            PasswordHash = AuthService.HashPassword("senhateste"),
            Role = UserRole.Student
        };
        context.Users.Add(testUser);
    }
    
    if (seedDemoData && !await context.Users.AnyAsync(u => u.Username == "usuarioadm"))
    {
        var adminUser = new User
        {
            Username = "usuarioadm",
            PasswordHash = AuthService.HashPassword("senhaadm"),
            Role = UserRole.Admin
        };
        context.Users.Add(adminUser);
    }
    
    await context.SaveChangesAsync();

    // Vincula o usuário de demonstração a um aluno e cria a mensalidade do mês atual.
    if (seedDemoData)
    {
        var demoUser = await context.Users.FirstAsync(u => u.Username == "usuarioteste");
        if (demoUser.StudentId == null)
        {
            var demoStudent = new Student
            {
                Name = "Aluno de Demonstração",
                Email = "aluno.demo@vittanexo.local",
                WeeklyFrequency = 2,
                MonthlyAmount = 300m,
                DueDay = 10,
                UserId = demoUser.Id
            };
            context.Students.Add(demoStudent);
            demoUser.StudentId = demoStudent.Id;

            var today = DateTime.UtcNow;
            context.MonthlyPayments.Add(new MonthlyPayment
            {
                StudentId = demoStudent.Id,
                Year = today.Year,
                Month = today.Month,
                Amount = demoStudent.MonthlyAmount,
                DueDay = demoStudent.DueDay,
                DueDate = new DateTime(today.Year, today.Month, demoStudent.DueDay, 0, 0, 0, DateTimeKind.Utc),
                Status = new DateTime(today.Year, today.Month, demoStudent.DueDay, 0, 0, 0, DateTimeKind.Utc) < today.Date
                    ? PaymentStatus.Overdue
                    : PaymentStatus.Pending
            });
            await context.SaveChangesAsync();
        }
    }
}

app.Run();