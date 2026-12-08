using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.IdentityModel.Tokens;
using MobiBoxLite.Application.Contracts;
using MobiBoxLite.Application.Interfaces;
using MobiBoxLite.Infrastructure.Identity;

namespace MobiBoxLite.API.Configuration;

internal static class StaffAuthorization
{
    private const string StaffScheme = "StaffBearer";
    public const string SelfServicePolicy = "StaffSelfService";
    public const string CanViewServices = nameof(CanViewServices);
    public const string CanEditServices = nameof(CanEditServices);
    public const string CanDeleteServices = nameof(CanDeleteServices);
    public const string CanManageUsers = nameof(CanManageUsers);
    public const string CanViewSubscribers = nameof(CanViewSubscribers);
    public const string CanUnsubscribeSubscribers = nameof(CanUnsubscribeSubscribers);

    public static IServiceCollection AddStaffAuthorization(this IServiceCollection services)
    {
        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentUserService, CurrentUserService>();
        services.AddAuthentication(StaffScheme).AddJwtBearer(StaffScheme, _ => { });
        services.AddOptions<JwtBearerOptions>(StaffScheme).Configure<StaffJwtSettings>((options, jwt) =>
        {
            options.MapInboundClaims = false;
            options.IncludeErrorDetails = false;
            options.SaveToken = false;
            options.TokenValidationParameters = new TokenValidationParameters
            {
                RequireSignedTokens = true, ValidateIssuerSigningKey = true, IssuerSigningKey = jwt.SigningKey,
                ValidAlgorithms = [SecurityAlgorithms.HmacSha256], ValidTypes = ["at+jwt"],
                ValidateIssuer = true, ValidIssuer = jwt.Issuer,
                ValidateAudience = true, ValidAudience = jwt.Audience, IgnoreTrailingSlashWhenValidatingAudience = false,
                ValidateLifetime = true, RequireExpirationTime = true, ClockSkew = TimeSpan.Zero,
                NameClaimType = "name", RoleClaimType = StaffJwtClaims.Role
            };
            options.Events.OnTokenValidated = context =>
            {
                var session = CurrentUserService.ReadSession(context.Principal!);
                if (session is null)
                    context.Fail("Invalid staff access token.");
                else
                    context.HttpContext.Features.Set(session);
                return Task.CompletedTask;
            };
            options.Events.OnChallenge = context =>
            {
                context.HandleResponse();
                context.Response.Headers.WWWAuthenticate = "Bearer";
                return Results.Problem(statusCode: 401, title: "Unauthorized").ExecuteAsync(context.HttpContext);
            };
            options.Events.OnForbidden = context =>
                Results.Problem(statusCode: 403, title: "Forbidden").ExecuteAsync(context.HttpContext);
        }).ValidateOnStart();

        var signedIn = new AuthorizationPolicyBuilder(StaffScheme).RequireAuthenticatedUser().Build();
        var staff = new AuthorizationPolicyBuilder(signedIn)
            .RequireRole(StaffRoles.Admin, StaffRoles.Editor, StaffRoles.Viewer)
            .RequireAssertion(context => string.Equals(context.User.FindFirst(StaffJwtClaims.MustChangePassword)?.Value,
                "false", StringComparison.OrdinalIgnoreCase)).Build();
        var edit = new AuthorizationPolicyBuilder(staff).RequireRole(StaffRoles.Admin, StaffRoles.Editor).Build();
        var admin = new AuthorizationPolicyBuilder(staff).RequireRole(StaffRoles.Admin).Build();
        services.AddAuthorizationBuilder()
            .SetFallbackPolicy(staff)
            .SetDefaultPolicy(staff)
            .AddPolicy(SelfServicePolicy, signedIn)
            .AddPolicy(CanViewServices, staff)
            .AddPolicy(CanEditServices, edit)
            .AddPolicy(CanDeleteServices, admin)
            .AddPolicy(CanManageUsers, admin)
            .AddPolicy(CanViewSubscribers, staff)
            .AddPolicy(CanUnsubscribeSubscribers, admin);

        return services;
    }
}
