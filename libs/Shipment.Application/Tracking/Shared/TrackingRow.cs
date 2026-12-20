using Microsoft.EntityFrameworkCore;
using Shipment.Domain.Dispatch;
using Shipment.Domain.Tracking;
using Shipment.Persistence;

namespace Shipment.Application.Tracking;

public enum NextStop
{
    Pickup,
    Customer,
}

/// <summary>
/// Where a shipment is and when it arrives: the route, the courier's position (the last ping, else carriers' last
/// position), the next stop, what is left and the ETA - the router's time of each leg for the part still ahead.
/// </summary>
public sealed record TrackingRow(
    Guid ShipmentId,
    string Code,
    ShipmentStatus Status,
    string OrderCode,
    string CustomerName,
    string PartnerName,
    string PickupPointName,
    string DropoffAddressLine,
    Guid CourierId,
    string? CourierName,
    string? VehicleType,
    string Profile,
    bool Approximate,
    string ToPickup,
    int ToPickupDistanceM,
    int ToPickupDurationS,
    string ToCustomer,
    int ToCustomerDistanceM,
    int ToCustomerDurationS,
    bool Simulated,
    decimal PickupLatitude,
    decimal PickupLongitude,
    decimal DropoffLatitude,
    decimal DropoffLongitude,
    decimal? Latitude,
    decimal? Longitude,
    DateTimeOffset? PositionAt,
    NextStop? NextStop,
    int RemainingM,
    int RemainingS,
    DateTimeOffset? EtaAt,
    DateTimeOffset PromisedAt,
    DateTimeOffset ComputedAt,
    DateTimeOffset? AssignedAt,
    DateTimeOffset? PickedUpAt,
    DateTimeOffset? DeliveredAt,
    bool Late
);

internal static class TrackingRows
{
    extension(IQueryable<Delivery> shipments)
    {
        /// <summary>With a courier, not ended: one taken back from a courier keeps its route but waits again.</summary>
        public IQueryable<Delivery> OnTheWay() =>
            shipments.Where(s =>
                s.Status == ShipmentStatus.CourierAssigned
                || s.Status == ShipmentStatus.ArrivedAtPickup
                || s.Status == ShipmentStatus.PickedUp
                || s.Status == ShipmentStatus.ArrivedAtCustomer
            );

        public async Task<IReadOnlyList<TrackingRow>> ToTrackingAsync(
            ShipmentDbContext db,
            DateTimeOffset now,
            CancellationToken ct
        )
        {
            var rows = await shipments
                .AsNoTracking()
                .Join(db.Routes, s => s.Id, r => r.ShipmentId, (s, r) => new { r, s })
                .OrderBy(x => x.s.CreatedAt)
                .Take(200)
                .Select(x => new
                {
                    x.r,
                    x.s,
                    // ReSharper disable once AccessToDisposedClosure - an expression tree, translated to SQL before the context is disposed
                    Courier = db
                        .Couriers.Where(c => c.Id == x.r.CourierId)
                        .Select(c => new
                        {
                            c.DisplayName,
                            c.VehicleType,
                            c.LastLatitude,
                            c.LastLongitude,
                            c.LastPositionAt,
                        })
                        .FirstOrDefault(),
                    // ReSharper disable once AccessToDisposedClosure - an expression tree, translated to SQL before the context is disposed
                    Ping = db
                        .Pings.Where(p => p.ShipmentId == x.r.ShipmentId)
                        .OrderByDescending(p => p.Id)
                        .Select(p => new
                        {
                            p.Latitude,
                            p.Longitude,
                            p.RecordedAt,
                        })
                        .FirstOrDefault(),
                })
                .ToListAsync(ct);
            return rows.Select(x =>
                {
                    var (r, s) = (x.r, x.s);
                    var leftToPickup =
                        s.Status == ShipmentStatus.CourierAssigned
                            ? Math.Max(
                                r.ToPickupDistanceM
                                    - (r.SimLeg == RouteLeg.ToPickup ? r.SimTravelledM : 0),
                                0
                            )
                            : 0;
                    var leftToCustomer = s.Status switch
                    {
                        ShipmentStatus.CourierAssigned or ShipmentStatus.ArrivedAtPickup =>
                            r.ToCustomerDistanceM,
                        ShipmentStatus.PickedUp => Math.Max(
                            r.ToCustomerDistanceM
                                - (r.SimLeg == RouteLeg.ToCustomer ? r.SimTravelledM : 0),
                            0
                        ),
                        _ => 0,
                    };
                    var remainingS = s.IsActive
                        ? Seconds(leftToPickup, r.ToPickupDistanceM, r.ToPickupDurationS)
                            + Seconds(leftToCustomer, r.ToCustomerDistanceM, r.ToCustomerDurationS)
                        : 0;
                    DateTimeOffset? eta = s.Status switch
                    {
                        ShipmentStatus.Delivered => s.DeliveredAt,
                        ShipmentStatus.Failed => null,
                        _ => now.AddSeconds(remainingS),
                    };
                    return new TrackingRow(
                        r.ShipmentId,
                        s.Code,
                        s.Status,
                        s.OrderCode,
                        s.CustomerName,
                        s.PartnerName,
                        s.PickupPointName,
                        s.DropoffAddressLine,
                        r.CourierId,
                        x.Courier?.DisplayName,
                        x.Courier?.VehicleType,
                        r.Profile,
                        r.Approximate,
                        r.ToPickup,
                        r.ToPickupDistanceM,
                        r.ToPickupDurationS,
                        r.ToCustomer,
                        r.ToCustomerDistanceM,
                        r.ToCustomerDurationS,
                        r.Simulated,
                        s.PickupLatitude,
                        s.PickupLongitude,
                        s.DropoffLatitude,
                        s.DropoffLongitude,
                        x.Ping?.Latitude ?? x.Courier?.LastLatitude,
                        x.Ping?.Longitude ?? x.Courier?.LastLongitude,
                        x.Ping?.RecordedAt ?? x.Courier?.LastPositionAt,
                        s.Status switch
                        {
                            ShipmentStatus.CourierAssigned or ShipmentStatus.ArrivedAtPickup =>
                                NextStop.Pickup,
                            ShipmentStatus.PickedUp or ShipmentStatus.ArrivedAtCustomer =>
                                NextStop.Customer,
                            _ => null,
                        },
                        leftToPickup + leftToCustomer,
                        remainingS,
                        eta,
                        r.PromisedAt,
                        r.ComputedAt,
                        s.AssignedAt,
                        s.PickedUpAt,
                        s.DeliveredAt,
                        eta > r.PromisedAt
                    );
                })
                .ToList();
        }
    }

    /// <summary>The router's time for the part of a leg still ahead (left / leg length).</summary>
    private static int Seconds(int leftM, int legM, int legS) =>
        legM == 0 ? 0 : (int)Math.Round((decimal)leftM / legM * legS);
}
