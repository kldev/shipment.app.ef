using JetBrains.Annotations;
using Shipment.Api.Auth;
using Shipment.Api.Startup.Commands;
using Shipment.Api.Startup.Pipeline;
using Shipment.Api.Startup.Services;
using Shipment.Observability.AspNetCore;

// The aspnet image has no curl: the Docker HEALTHCHECK runs `dotnet Shipment.Api.dll healthcheck`.
if (args is ["healthcheck"])
    return await HealthCheckCommand.RunAsync();

var builder = WebApplication.CreateBuilder(args);
{
    builder.AddShipmentWebObservability("shipment-api");
    builder.AddReverseProxy();
    builder.AddDatabaseAndHandlers();
    builder.AddAuth();
    builder.AddSessionKeys();
    builder.AddJson();
    builder.AddApiDocs();
    builder.AddHealth();
    builder.AddFront();
}

var app = builder.Build();
{
    app.UseRequestPipeline();
    app.MapApi();
    app.MapAuth();
    app.MapHealth();
    app.MapFront();
}

await app.RunAsync();
return 0;

// The entry point class, public for WebApplicationFactory<Program> in the tests.
[UsedImplicitly]
public partial class Program;
