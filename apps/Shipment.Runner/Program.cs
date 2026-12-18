using JasperFx;
using JetBrains.Annotations;
using Shipment.Observability;
using Shipment.Runner.Messaging;
using Shipment.Runner.Outbox;
using Shipment.Runner.Startup;
using Shipment.Runner.Tracking;

var builder = WebApplication.CreateBuilder(args);
{
    builder.AddShipmentObservability("shipment-runner");
    builder.AddDatabaseAndHandlers();
    builder.Services.AddOutboxRelay();
    builder.Services.AddTracking(builder.Configuration);
    builder.AddRunnerMessaging(builder.RunnerConnectionString);
    builder.Services.AddHealthChecks().AddRunnerChecks();
}

var app = builder.Build();
{
    app.MapHealth();
}

// Runs the host, or a Wolverine command instead: `describe` lists the handlers.
return await app.RunJasperFxCommands(args);

// The entry point class, public for WebApplicationFactory<Program> in the tests.
[UsedImplicitly]
public partial class Program;
