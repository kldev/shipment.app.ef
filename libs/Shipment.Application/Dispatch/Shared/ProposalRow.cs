using Microsoft.EntityFrameworkCore;
using Shipment.Application.Common;
using Shipment.Application.Compliance;
using Shipment.Domain.Carriers;
using Shipment.Domain.Common;
using Shipment.Domain.Dispatch;
using Shipment.Persistence;

namespace Shipment.Application.Dispatch;

/// <summary>A courier who can take a shipment now, with the straight-line distance to its pickup point.</summary>
public sealed record ProposalRow(
    Guid CourierId,
    string DisplayName,
    string Phone,
    string VehicleType,
    string VehicleName,
    string? VehiclePlate,
    decimal? LastLatitude,
    decimal? LastLongitude,
    int? PositionAgeMinutes,
    int? DistanceM
);

/// <summary>Who can take a shipment - read for the page and checked again when a courier is assigned.</summary>
internal static class Proposals
{
    public static async Task<List<ProposalRow>> ReadAsync(
        ShipmentDbContext db,
        Guid shipmentId,
        DateTimeOffset now,
        CancellationToken ct
    )
    {
        var shipment = await db
            .Shipments.AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == shipmentId, ct);
        if (shipment is not { Status: ShipmentStatus.Available })
            return [];
        var required = await db
            .VehicleTypes.AsNoTracking()
            .FirstAsync(v => v.Code == shipment.RequiredVehicle, ct);
        var candidates = await db
            .Couriers.AsNoTracking()
            .Where(c => c.ShiftStatus == ShiftStatus.Available)
            .Join(db.VehicleTypes, c => c.VehicleType, v => v.Code, (c, v) => new { c, v })
            .Where(x => x.v.SortOrder >= required.SortOrder)
            .ToListAsync(ct);
        if (candidates.Count == 0)
            return [];

        var ids = candidates.Select(x => x.c.Id).ToList();
        var cleared = (
            await db
                .Couriers.Where(c => ids.Contains(c.Id))
                .ToClearancesAsync(db, OperatorTime.Today(now), ct)
        )
            .Where(c => c.Cleared)
            .Select(c => c.CourierId)
            .ToHashSet();
        return candidates
            .Where(x => cleared.Contains(x.c.Id))
            .Select(x => new ProposalRow(
                x.c.Id,
                x.c.DisplayName,
                x.c.Phone,
                x.c.VehicleType,
                x.v.Name,
                x.c.VehiclePlate,
                x.c.LastLatitude,
                x.c.LastLongitude,
                Ages.Minutes(now, x.c.LastPositionAt),
                x.c is { LastLatitude: { } lat, LastLongitude: { } lon }
                    ? Distance.Metres(lat, lon, shipment.PickupLatitude, shipment.PickupLongitude)
                    : null
            ))
            .OrderBy(p => p.DistanceM ?? int.MaxValue)
            .ThenBy(p => p.DisplayName, StringComparer.Ordinal)
            .ToList();
    }
}
