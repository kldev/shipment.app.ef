using Microsoft.EntityFrameworkCore;
using Shipment.Application.Common;
using Shipment.Domain.Common;
using Shipment.Domain.Tracking;
using Shipment.Persistence;

namespace Shipment.Application.Tracking;

/// <summary>
/// Stores the fetched route. The same courier again is a no-op (a repeated event); another courier (reassigned)
/// replaces it and starts the simulator over. Promised = assigned + both legs + 10 minutes.
/// </summary>
public static class SetRoute
{
    public sealed record Command(
        Guid ShipmentId,
        Guid CourierId,
        string Profile,
        bool Approximate,
        LegData ToPickup,
        LegData ToCustomer
    );

    public sealed class Handler(IDbContextFactory<ShipmentDbContext> factory, TimeProvider time)
        : IHandler
    {
        public async Task<Result> Handle(Command command, CancellationToken ct = default)
        {
            await using var db = await factory.CreateDbContextAsync(ct);
            var route = await db.Routes.FindAsync([command.ShipmentId], ct);
            if (route is not null && route.CourierId == command.CourierId)
                return Result.Success;
            var assignedAt = await db
                .Shipments.Where(s => s.Id == command.ShipmentId)
                .Select(s => new { s.AssignedAt })
                .FirstOrDefaultAsync(ct);
            if (assignedAt is null)
                return Error.NotFound("Shipment not found.");
            var now = time.GetUtcNow();
            if (route is null)
            {
                route = new Route(command.ShipmentId);
                db.Routes.Add(route);
            }
            route.Set(
                command.CourierId,
                command.Profile,
                command.Approximate,
                command.ToPickup,
                command.ToCustomer,
                assignedAt.AssignedAt ?? now,
                now
            );
            await db.SaveChangesAsync(ct);
            return Result.Success;
        }
    }
}
