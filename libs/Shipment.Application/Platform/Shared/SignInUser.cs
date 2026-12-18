using Shipment.Domain.Platform;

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
    extension(User user)
    {
        public SignInUser ToSignInUser() =>
            new(user.Id, user.Username, user.Email, user.DisplayName, user.Role);
    }
}
