using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Shipment.Domain.Platform;
using Shipment.Persistence;

namespace Shipment.Application.Platform;

public sealed record UserRow(
    Guid Id,
    string Username,
    string Email,
    string DisplayName,
    string Role,
    UserStatus Status,
    DateTimeOffset CreatedAt
);

internal static class UserRows
{
    public static readonly Expression<Func<User, UserRow>> Row = u => new UserRow(
        u.Id,
        u.Username,
        u.Email,
        u.DisplayName,
        u.Role,
        u.Status,
        u.CreatedAt
    );

    /// <summary>The account while it is active.</summary>
    public static Task<UserRow?> ActiveAsync(ShipmentDbContext db, Guid id, CancellationToken ct) =>
        db
            .Users.Where(u => u.Id == id && u.Status == UserStatus.Active)
            .Select(Row)
            .FirstOrDefaultAsync(ct);
}
