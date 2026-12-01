using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.DependencyInjection;

namespace MobiBoxLite.API.Configuration;

public static class ServiceHttpConfiguration
{
    public const string NextJsCorsPolicy = "NextJsLocal";

    public static IServiceCollection AddServiceHttp(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddProblemDetails();
        services.AddExceptionHandler<ServiceExceptionHandler>();
        services.AddControllers().AddJsonOptions(options =>
        {
            options.JsonSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
            options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false));
        });

        services.AddCors(options => options.AddPolicy(NextJsCorsPolicy, policy =>
            policy.WithOrigins(configuration.GetSection("Cors:FrontendOrigins").Get<string[]>() ?? ["http://localhost:3000"])
                .WithMethods("GET", "POST", "PUT", "PATCH", "DELETE")
                .AllowAnyHeader()
                .WithExposedHeaders("Location")));

        return services;
    }
}
