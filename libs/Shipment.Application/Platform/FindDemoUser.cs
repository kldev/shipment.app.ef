using Microsoft.EntityFrameworkCore;
using Shipment.Application.Common;
using Shipment.Domain.Platform;
using Shipment.Persistence;

namespace Shipment.Application.Platform;

/// <summary>The active account with this username, no password - the local demo's sign-in only.</summary>
public static class FindDemoUser
{
    public sealed class Handler(IDbContextFactory<ShipmentDbContext> factory) : IHandler
    {
        public async Task<SignInUser?> Handle(string username, CancellationToken ct = default)
        {
            await using var db = await factory.CreateDbContextAsync(ct);
            return
                await SignInUsers.FindAsync(db, username, ct) is { Status: UserStatus.Active } user
                ? SignInUsers.Of(user)
                : null;
        }
    }
}
