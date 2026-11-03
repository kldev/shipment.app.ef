using System.Security.Claims;

namespace Shipment.Web.Auth;

/// <summary>Claims of the session cookie.</summary>
public static class SessionClaims
{
    public const string UserId = "sub";
    public const string Name = "name";
    public const string Username = "preferred_username";
    public const string Email = "email";
    public const string Role = "role";

    /// <summary>When the session ends (unix seconds) - the circuit checks it (SessionRevalidation).</summary>
    public const string Expires = "exp";

    public static Guid? UserIdOf(ClaimsPrincipal? user) =>
        Guid.TryParse(user?.FindFirstValue(UserId), out var id) ? id : null;

    public static DateTimeOffset? ExpiresOf(ClaimsPrincipal user) =>
        long.TryParse(user.FindFirstValue(Expires), out var seconds)
            ? DateTimeOffset.FromUnixTimeSeconds(seconds)
            : null;
}
