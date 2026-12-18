using Microsoft.EntityFrameworkCore;
using Shipment.Application.Common;
using Shipment.Domain.Carriers;
using Shipment.Domain.Common;
using Shipment.Persistence;

namespace Shipment.Application.Carriers;

/// <summary>
/// The simulator's position of a courier (the runner, no actor) - only while on shift; the shift may have ended while
/// it was moving. Not an edit of the courier: no audit columns change.
/// </summary>
public static class ReportPosition
{
    public sealed class Handler(IDbContextFactory<ShipmentDbContext> factory, TimeProvider time)
        : IHandler
    {
        public async Task Handle(
            Guid courierId,
            decimal latitude,
            decimal longitude,
            CancellationToken ct = default
        )
        {
            var (lat, lon, now) = (
                Text.Coordinate(latitude),
                Text.Coordinate(longitude),
                time.GetUtcNow()
            );
            await using var db = await factory.CreateDbContextAsync(ct);
            await db
                .Couriers.Where(c => c.Id == courierId && c.ShiftStatus != ShiftStatus.Offline)
                .ExecuteUpdateAsync(
                    set =>
                        set.SetProperty(c => c.LastLatitude, lat)
                            .SetProperty(c => c.LastLongitude, lon)
                            .SetProperty(c => c.LastPositionAt, now),
                    ct
                );
        }
    }
}
