using Shipment.Web.Health;

namespace Shipment.Web.Startup.Services;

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
