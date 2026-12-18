using Microsoft.EntityFrameworkCore;
using Shipment.Application.Common;
using Shipment.Domain.Common;
using Shipment.Domain.Tracking;
using Shipment.Persistence;

namespace Shipment.Application.Tracking;

/// <summary>A position on a leg and the simulator's progress; the courier's last position is carriers' own write.</summary>
public static class RecordPing
{
    public sealed class Handler(IDbContextFactory<ShipmentDbContext> factory, TimeProvider time)
        : IHandler
    {
        public async Task<Result> Handle(
            Guid shipmentId,
            RouteLeg leg,
            int travelledM,
            decimal latitude,
            decimal longitude,
            CancellationToken ct = default
        )
        {
            await using var db = await factory.CreateDbContextAsync(ct);
            var route = await db.Routes.FindAsync([shipmentId], ct);
            if (route is null)
                return Error.NotFound("Route not found.");
            var now = time.GetUtcNow();
            route.Progress(leg, travelledM, now);
            db.Pings.Add(
                new Ping(
                    shipmentId,
                    route.CourierId,
                    leg,
                    Text.Coordinate(latitude),
                    Text.Coordinate(longitude),
                    now
                )
            );
            await db.SaveChangesAsync(ct);
            return Result.Success;
        }
    }
}
