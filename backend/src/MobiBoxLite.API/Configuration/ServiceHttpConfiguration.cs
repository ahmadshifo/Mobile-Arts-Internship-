using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.DependencyInjection;

namespace MobiBoxLite.API.Configuration;

public static class ServiceHttpConfiguration
{
    public const string NextJsCorsPolicy = "NextJsLocal";
    public const string CheckoutCorsPolicy = "CheckoutLocal";

    public static IServiceCollection AddServiceHttp(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddProblemDetails();
        services.AddExceptionHandler<ServiceExceptionHandler>();
        services.AddControllers().AddJsonOptions(options =>
        {
            options.JsonSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
            options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false));
        });

        var origins = FrontendOrigins(configuration);
        services.AddCors(options =>
        {
            options.AddPolicy(NextJsCorsPolicy, policy => policy.WithOrigins(origins)
                .WithMethods("GET", "POST", "PUT", "PATCH", "DELETE")
                .AllowAnyHeader()
                .WithExposedHeaders("Location").AllowCredentials());
            options.AddPolicy(CheckoutCorsPolicy, policy => policy.WithOrigins(origins)
                .WithMethods("GET", "POST", "DELETE").WithHeaders("Content-Type", "Idempotency-Key")
                .WithExposedHeaders("Retry-After").AllowCredentials());
        });

        return services;
    }

    internal static string[] FrontendOrigins(IConfiguration configuration) =>
        configuration.GetSection("Cors:FrontendOrigins").Get<string[]>() ?? ["http://localhost:3000"];
}
