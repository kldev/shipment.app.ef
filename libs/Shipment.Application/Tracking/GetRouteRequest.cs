using Microsoft.EntityFrameworkCore;
using Shipment.Application.Common;
using Shipment.Domain.Carriers;
using Shipment.Persistence;

namespace Shipment.Application.Tracking;

/// <summary>What the runner asks the router for: from the courier (the pickup point when unknown) to the pickup point, then on.</summary>
public sealed record RouteRequest(
    Guid CourierId,
    string Profile,
    int AvgSpeedKmh,
    decimal CourierLatitude,
    decimal CourierLongitude,
    decimal PickupLatitude,
    decimal PickupLongitude,
    decimal DropoffLatitude,
    decimal DropoffLongitude
);

/// <summary>The route to ask for on courier-assigned; null while the shipment has no courier.</summary>
public static class GetRouteRequest
{
    public sealed class Handler(IDbContextFactory<ShipmentDbContext> factory) : IHandler
    {
        public async Task<RouteRequest?> Handle(Guid shipmentId, CancellationToken ct = default)
        {
            await using var db = await factory.CreateDbContextAsync(ct);
            return await db
                .Shipments.Where(s => s.Id == shipmentId && s.CourierId != null)
                .Join(db.Couriers, s => s.CourierId, c => c.Id, (s, c) => new { s, c })
                .Join(
                    db.VehicleTypes,
                    x => x.c.VehicleType,
                    v => v.Code,
                    (x, v) =>
                        new
                        {
                            x.s,
                            x.c,
                            v,
                        }
                )
                .Select(x => new RouteRequest(
                    x.c.Id,
                    x.c.VehicleType == VehicleType.Bike ? "bike" : "car",
                    x.v.AvgSpeedKmh,
                    x.c.LastLatitude ?? x.s.PickupLatitude,
                    x.c.LastLongitude ?? x.s.PickupLongitude,
                    x.s.PickupLatitude,
                    x.s.PickupLongitude,
                    x.s.DropoffLatitude,
                    x.s.DropoffLongitude
                ))
                .FirstOrDefaultAsync(ct);
        }
    }
}
