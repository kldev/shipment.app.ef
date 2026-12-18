using Shipment.Api.Health;

namespace Shipment.Api.Startup.Services;

internal static class HealthServices
{
    extension(WebApplicationBuilder builder)
    {
        public void AddHealth()
        {
            builder
                .Services.AddHealthChecks()
                .AddCheck<PostgresHealthCheck>("postgres", tags: [HealthTags.Ready]);
        }
    }
}
