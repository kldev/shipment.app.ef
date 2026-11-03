using Shipment.Application;
using Shipment.Domain.Common;
using Shipment.Persistence;
using Shipment.Runner.Messaging;

namespace Shipment.Runner.Startup;

internal static class DatabaseServices
{
    extension(WebApplicationBuilder builder)
    {
        /// <summary>The runner's login (shipment_runner), shared with Wolverine's message storage.</summary>
        public string RunnerConnectionString =>
            RunnerDatabase.Normalize(
                builder.Configuration.GetConnectionString(RunnerDatabase.ConnectionStringName)
                    ?? throw new InvalidOperationException(
                        $"ConnectionStrings:{RunnerDatabase.ConnectionStringName} is not set (shipment_runner; appsettings.Development.json or docker-compose.yml)."
                    )
            );

        /// <summary>The database, the handler of every slice, and the system as the one who acts (ADR 0007).</summary>
        public void AddDatabaseAndHandlers()
        {
            builder.Services.AddShipmentDatabase(builder.RunnerConnectionString, "shipment-runner");
            builder.Services.AddShipmentApplication();
            builder.Services.AddSingleton<ICurrentActor, SystemActor>();
        }
    }
}
