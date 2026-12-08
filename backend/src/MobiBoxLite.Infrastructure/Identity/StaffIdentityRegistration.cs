using Microsoft.AspNetCore.Identity;
using FluentValidation;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using MobiBoxLite.Application.Contracts;
using MobiBoxLite.Application.Interfaces;
using MobiBoxLite.Application.Validation;
using MobiBoxLite.Infrastructure.Persistence;

namespace MobiBoxLite.Infrastructure.Identity;

internal static class StaffIdentityRegistration
{
    internal static void AddStaffIdentity(this IServiceCollection services)
    {
        services.AddIdentityCore<ApplicationUser>(options =>
            {
                options.User.RequireUniqueEmail = true;
                options.Password.RequiredLength = 8;
                options.Password.RequiredUniqueChars = 1;
                options.Password.RequireUppercase = true;
                options.Password.RequireLowercase = true;
                options.Password.RequireDigit = true;
                options.Password.RequireNonAlphanumeric = false;
                options.Lockout.AllowedForNewUsers = true;
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
                options.Stores.MaxLengthForKeys = 128;
            })
            .AddRoles<IdentityRole<Guid>>()
            .AddUserStore<StaffUserStore>()
            .AddEntityFrameworkStores<MobiBoxDbContext>();

        services.AddScoped<StaffIdentityBootstrap>();
        services.AddSingleton(sp => StaffJwtSettings.Load(sp.GetRequiredService<IConfiguration>()));
        services.AddKeyedSingleton<TimeProvider>(AuthService.ClockKey, TimeProvider.System);
        services.AddSingleton<ITokenService, StaffTokenService>();
        services.AddScoped<IValidator<LoginRequest>, LoginRequestValidator>();
        services.AddScoped<IValidator<ChangePasswordRequest>, ChangePasswordRequestValidator>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IValidator<CreateUserRequest>, CreateUserRequestValidator>();
        services.AddScoped<IValidator<UpdateUserRoleRequest>, UpdateUserRoleRequestValidator>();
        services.AddScoped<IValidator<UpdateUserStatusRequest>, UpdateUserStatusRequestValidator>();
        services.AddScoped<IStaffUserService, StaffUserService>();
    }
}
