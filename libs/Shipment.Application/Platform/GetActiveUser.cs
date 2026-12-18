using Microsoft.EntityFrameworkCore;
using Shipment.Application.Common;
using Shipment.Persistence;

namespace Shipment.Application.Platform;

/// <summary>An account while it is active - an open session checks its own again and again (no endpoint).</summary>
public static class GetActiveUser
{
    public sealed class Handler(IDbContextFactory<ShipmentDbContext> factory) : IHandler
    {
        public async Task<UserRow?> Handle(Guid id, CancellationToken ct = default)
        {
            await using var db = await factory.CreateDbContextAsync(ct);
            return await db.Users.Active().Where(u => u.Id == id).ToRows().FirstOrDefaultAsync(ct);
        }
    }
}
