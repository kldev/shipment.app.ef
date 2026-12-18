using Shipment.Application;
using Shipment.Persistence;

namespace Shipment.Web.Startup.Services;

internal static class DatabaseServices
{
    extension(WebApplicationBuilder builder)
    {
        /// <summary>One data source and a DbContext factory for the whole host (shipment_api), and the handler of every slice.</summary>
        public void AddDatabaseAndHandlers()
        {
            var connectionString = builder.Configuration.GetConnectionString("shipment")
                ?? throw new InvalidOperationException(
                    "ConnectionStrings:shipment is not set (user-secrets for dotnet run - deploy/deploy.sh writes them; environment in the container)."
                );
            builder.Services.AddShipmentDatabase(connectionString, "shipment");
            builder.Services.AddShipmentApplication();
        }
    }
}
