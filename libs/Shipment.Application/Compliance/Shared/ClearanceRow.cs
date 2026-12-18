using Microsoft.EntityFrameworkCore;
using Shipment.Domain.Carriers;
using Shipment.Domain.Compliance;
using Shipment.Persistence;

namespace Shipment.Application.Compliance;

public sealed record ClearanceRow(
    Guid CourierId,
    string DisplayName,
    string VehicleType,
    ShiftStatus ShiftStatus,
    bool Cleared,
    IReadOnlyList<string> Reasons,
    DateOnly? NextExpiry,
    bool ExpiringSoon
);

internal static class Clearances
{
    /// <summary>
    /// The clearance of the couriers (all of them, or the given ones) - also dispatch's proposals and assignment read it.
    /// </summary>
    public static async Task<List<ClearanceRow>> ReadAsync(
        ShipmentDbContext db,
        List<Guid>? courierIds,
        DateOnly today,
        CancellationToken ct
    )
    {
        var couriers = db.Couriers.AsQueryable();
        if (courierIds is not null)
            couriers = couriers.Where(c => courierIds.Contains(c.Id));
        var rows = await couriers
            .Join(
                db.VehicleTypes,
                c => c.VehicleType,
                v => v.Code,
                (c, v) => new { c, v.NeedsLicence }
            )
            .OrderBy(x => x.c.DisplayName)
            .Select(x => new
            {
                x.c.Id,
                x.c.DisplayName,
                x.c.VehicleType,
                x.c.ShiftStatus,
                x.NeedsLicence,
                Documents = db
                    .CourierDocuments.Where(d => d.CourierId == x.c.Id)
                    .Select(d => new DocumentFacts(d.Kind, d.ValidUntil, d.VerifiedAt != null))
                    .ToList(),
            })
            .ToListAsync(ct);
        return rows.Select(r =>
            {
                var clearance = Clearance.Of(r.NeedsLicence, r.Documents, today);
                return new ClearanceRow(
                    r.Id,
                    r.DisplayName,
                    r.VehicleType,
                    r.ShiftStatus,
                    clearance.Cleared,
                    clearance.Reasons,
                    clearance.NextExpiry,
                    clearance.ExpiringSoon
                );
            })
            .ToList();
    }
}
