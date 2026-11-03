using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Shipment.Application.Common;
using Shipment.Application.Http;
using Shipment.Persistence;

namespace Shipment.Application.Tracking;

public static class GetShipmentTracking
{
    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapGet(ApiRoutes.ShipmentTracking, Endpoint)
            .WithName("Get shipment tracking")
            .WithSummary("A shipment's route, position, next stop and ETA");

    private static async Task<Results<Ok<TrackingRow>, NotFound>> Endpoint(
        Guid shipmentId,
        Handler handler,
        CancellationToken ct
    ) => ApiResults.Found(await handler.Handle(shipmentId, ct));

    public sealed class Handler(IDbContextFactory<ShipmentDbContext> factory, TimeProvider time)
        : IHandler
    {
        public async Task<TrackingRow?> Handle(Guid shipmentId, CancellationToken ct = default)
        {
            await using var db = await factory.CreateDbContextAsync(ct);
            var rows = await db
                .Shipments.Where(s => s.Id == shipmentId)
                .ToTrackingAsync(db, time.GetUtcNow(), ct);
            return rows.FirstOrDefault();
        }
    }
}
