using Microsoft.EntityFrameworkCore;
using Shipment.Application.Common;
using Shipment.Domain.Dispatch;
using Shipment.Domain.Tracking;
using Shipment.Persistence;

namespace Shipment.Application.Tracking;

/// <summary>A simulated shipment on the way: its current leg's line and how far along it the courier is.</summary>
public sealed record SimulationStep(
    Guid ShipmentId,
    Guid CourierId,
    RouteLeg Leg,
    int TravelledM,
    string Line,
    int LegDistanceM
);

/// <summary>
/// The simulator's pass: simulated shipments on the way - to the pickup point while courier assigned, to the customer
/// while picked up. At the end of a leg it waits for the status button, so a leg already driven is not listed.
/// </summary>
public static class ListSimulationSteps
{
    public sealed class Handler(IDbContextFactory<ShipmentDbContext> factory) : IHandler
    {
        public async Task<IReadOnlyList<SimulationStep>> Handle(CancellationToken ct = default)
        {
            await using var db = await factory.CreateDbContextAsync(ct);
            var rows = await db
                .Routes.AsNoTracking()
                .Where(r => r.Simulated)
                .Join(
                    db.Shipments,
                    r => new { Id = r.ShipmentId, Courier = (Guid?)r.CourierId },
                    s => new { s.Id, Courier = s.CourierId },
                    (r, s) => new { r, s.Status }
                )
                .Where(x =>
                    x.Status == ShipmentStatus.CourierAssigned
                    || x.Status == ShipmentStatus.PickedUp
                )
                .ToListAsync(ct);
            return rows.Select(x =>
                {
                    var leg =
                        x.Status == ShipmentStatus.CourierAssigned
                            ? RouteLeg.ToPickup
                            : RouteLeg.ToCustomer;
                    var (line, distance) =
                        leg == RouteLeg.ToPickup
                            ? (x.r.ToPickup, x.r.ToPickupDistanceM)
                            : (x.r.ToCustomer, x.r.ToCustomerDistanceM);
                    var onThisLeg = x.r.SimLeg == leg;
                    return (
                        Driven: onThisLeg && x.r.SimTravelledM >= distance,
                        Step: new SimulationStep(
                            x.r.ShipmentId,
                            x.r.CourierId,
                            leg,
                            onThisLeg ? x.r.SimTravelledM : 0,
                            line,
                            distance
                        )
                    );
                })
                .Where(x => !x.Driven)
                .Select(x => x.Step)
                .ToList();
        }
    }
}
