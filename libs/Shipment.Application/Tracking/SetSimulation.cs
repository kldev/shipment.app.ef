using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Shipment.Application.Common;
using Shipment.Application.Http;
using Shipment.Domain.Common;
using Shipment.Persistence;

namespace Shipment.Application.Tracking;

/// <summary>The demo's simulator for one shipment, on or off; the same state again is a no-op. Answers the state.</summary>
public static class SetSimulation
{
    public sealed record Command(Guid ShipmentId, bool Simulated);

    public sealed record Request(bool Simulated);

    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapPut(ApiRoutes.ShipmentSimulation, Endpoint)
            .WithName("Change shipment simulation")
            .WithSummary("Let the demo's simulator move the courier along the route, or stop it")
            .ProducesRefusals();

    private static async Task<Results<Ok<bool>, ProblemHttpResult>> Endpoint(
        Guid shipmentId,
        Request request,
        Handler handler,
        CancellationToken ct
    ) => ApiResults.Ok(await handler.Handle(new Command(shipmentId, request.Simulated), ct));

    public sealed class Handler(IDbContextFactory<ShipmentDbContext> factory, TimeProvider time)
        : IHandler
    {
        public async Task<Result<bool>> Handle(Command command, CancellationToken ct = default)
        {
            await using var db = await factory.CreateDbContextAsync(ct);
            var route = await db.Routes.FindAsync([command.ShipmentId], ct);
            if (route is null)
                return Error.NotFound(
                    "No route yet - the runner fetches it right after the courier is assigned."
                );
            if (route.SetSimulated(command.Simulated, time.GetUtcNow()))
                await db.SaveChangesAsync(ct);
            return route.Simulated;
        }
    }
}
