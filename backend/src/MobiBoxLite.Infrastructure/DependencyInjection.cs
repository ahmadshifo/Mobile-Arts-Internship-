using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MobiBoxLite.Application.Interfaces;
using MobiBoxLite.Infrastructure.Identity;
using MobiBoxLite.Infrastructure.Persistence;
using MobiBoxLite.Infrastructure.Repositories;

namespace MobiBoxLite.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, string connectionString)
    {
        services.AddDbContext<MobiBoxDbContext>(options => options.UseMobiBoxMySql(connectionString));
        services.AddStaffIdentity();
        services.AddScoped<IServiceRepository, ServiceRepository>();
        services.AddScoped<ISubscriptionRepository, SubscriptionRepository>();
        services.AddScoped<ICheckoutRepository, CheckoutRepository>();
        services.AddScoped<IBillingRepository, BillingRepository>();
        services.AddScoped<IOperatorRepository, OperatorRepository>();
        services.AddScoped<IUnitOfWork, UnitOfWork>();
        return services;
    }

    public static DbContextOptionsBuilder UseMobiBoxMySql(this DbContextOptionsBuilder options, string? connectionString) =>
        options.UseMySql(connectionString, new MySqlServerVersion(new Version(8, 4, 13)));
}
