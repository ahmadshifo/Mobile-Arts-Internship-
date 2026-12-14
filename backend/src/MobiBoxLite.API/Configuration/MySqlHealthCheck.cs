using Microsoft.Extensions.Diagnostics.HealthChecks;
using MobiBoxLite.Infrastructure.Persistence;

namespace MobiBoxLite.API.Configuration;

internal sealed class MySqlHealthCheck(MobiBoxDbContext db) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken)
    {
        return await db.Database.CanConnectAsync(cancellationToken)
            ? HealthCheckResult.Healthy()
            : HealthCheckResult.Unhealthy("The application database is unavailable.");
    }
}
