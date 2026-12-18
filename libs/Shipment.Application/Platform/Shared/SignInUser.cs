using Microsoft.EntityFrameworkCore;
using Shipment.Domain.Platform;
using Shipment.Persistence;

namespace Shipment.Application.Platform;

/// <summary>Who signs in, as the session needs them.</summary>
public sealed record SignInUser(
    Guid Id,
    string Username,
    string Email,
    string DisplayName,
    string Role
);

internal static class SignInUsers
{
    public static Task<User?> FindAsync(ShipmentDbContext db, string username, CancellationToken ct)
    {
        var name = username.Trim().ToLowerInvariant();
        return db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Username == name, ct);
    }

    public static SignInUser Of(User user) =>
        new(user.Id, user.Username, user.Email, user.DisplayName, user.Role);
}
