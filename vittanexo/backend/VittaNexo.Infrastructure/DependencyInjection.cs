using Microsoft.Extensions.DependencyInjection;
using VittaNexo.Application.Interfaces;
using VittaNexo.Infrastructure.Repositories;

namespace VittaNexo.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services)
    {
        // Repositories
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IStudentRepository, StudentRepository>();
        services.AddScoped<ISchedulingRepository, SchedulingRepository>();
        services.AddScoped<ITimeBlockRepository, TimeBlockRepository>();
        services.AddScoped<ISchedulingSeriesRepository, SchedulingSeriesRepository>();
        services.AddScoped<IMonthlyPaymentRepository, MonthlyPaymentRepository>();
        services.AddScoped<IAuditLogRepository, AuditLogRepository>();
        services.AddScoped<IAvailableSlotRepository, AvailableSlotRepository>();
        services.AddScoped<ISettingRepository, SettingRepository>();
        services.AddScoped<IClientRepository, ClientRepository>();
        services.AddScoped<IClientInvoiceRepository, ClientInvoiceRepository>();
        services.AddScoped<IAdminDashboardReadRepository, AdminDashboardReadRepository>();
        services.AddScoped<IProfessionalRepository, ProfessionalRepository>();
        services.AddScoped<IActivityRepository, ActivityRepository>();

        return services;
    }
}