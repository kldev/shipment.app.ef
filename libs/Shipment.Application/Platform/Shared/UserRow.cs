using Shipment.Domain.Platform;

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
    extension(IQueryable<User> users)
    {
        public IQueryable<User> Active() => users.Where(u => u.Status == UserStatus.Active);

        public IQueryable<User> WithUsername(string username)
        {
            var name = username.Trim().ToLowerInvariant();
            return users.Where(u => u.Username == name);
        }

        public IQueryable<UserRow> ToRows() =>
            users.Select(u => new UserRow(
                u.Id,
                u.Username,
                u.Email,
                u.DisplayName,
                u.Role,
                u.Status,
                u.CreatedAt
            ));
    }
}
