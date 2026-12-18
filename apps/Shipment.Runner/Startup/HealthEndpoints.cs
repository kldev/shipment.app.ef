using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Shipment.Runner.Messaging;

namespace Shipment.Runner.Startup;

internal static class HealthEndpoints
{
    extension(WebApplication app)
    {
        /// <summary>Liveness: the process answers. Readiness: PostgreSQL is reachable.</summary>
        public void MapHealth()
        {
            app.MapHealthChecks("/health", new HealthCheckOptions { Predicate = _ => false });
            app.MapHealthChecks(
                "/health/ready",
                new HealthCheckOptions
                {
                    Predicate = check => check.Tags.Contains(RunnerHealth.Ready),
                }
            );
        }
    }
}
