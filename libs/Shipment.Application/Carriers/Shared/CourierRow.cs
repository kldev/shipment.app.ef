using Microsoft.EntityFrameworkCore;
using Shipment.Application.Common;
using Shipment.Domain.Carriers;
using Shipment.Persistence;

namespace Shipment.Application.Carriers;

public sealed record CourierRow(
    Guid Id,
    string DisplayName,
    string Phone,
    string Email,
    string VehicleType,
    string VehicleName,
    string? VehiclePlate,
    ShiftStatus ShiftStatus,
    DateTimeOffset? ShiftStartedAt,
    decimal? LastLatitude,
    decimal? LastLongitude,
    DateTimeOffset? LastPositionAt,
    int? PositionAgeMinutes,
    DateTimeOffset CreatedAt,
    uint RowVersion
);

internal static class CourierRows
{
    extension(IQueryable<Courier> couriers)
    {
        public async Task<List<CourierRow>> ToRowsAsync(
            ShipmentDbContext db,
            DateTimeOffset now,
            CancellationToken ct
        )
        {
            var rows = await couriers
                // A scalar subquery, not a join: the couriers keep the order the caller gave them.
                .Select(c => new
                {
                    c,
                    VehicleName = db
                        .VehicleTypes.Where(v => v.Code == c.VehicleType)
                        .Select(v => v.Name)
                        .First(),
                })
                .Select(x => new CourierRow(
                    x.c.Id,
                    x.c.DisplayName,
                    x.c.Phone,
                    x.c.Email,
                    x.c.VehicleType,
                    x.VehicleName,
                    x.c.VehiclePlate,
                    x.c.ShiftStatus,
                    x.c.ShiftStartedAt,
                    x.c.LastLatitude,
                    x.c.LastLongitude,
                    x.c.LastPositionAt,
                    null,
                    x.c.CreatedAt,
                    x.c.Version
                ))
                .ToListAsync(ct);
            return rows.Select(r =>
                    r with
                    {
                        PositionAgeMinutes = Ages.Minutes(now, r.LastPositionAt),
                    }
                )
                .ToList();
        }
    }
}
