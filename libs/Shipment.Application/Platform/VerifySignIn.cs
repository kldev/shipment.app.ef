using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Shipment.Application.Common;
using Shipment.Domain.Platform;
using Shipment.Persistence;

namespace Shipment.Application.Platform;

public enum SignInFailure
{
    None,
    WrongCredentials,
    Inactive,
}

/// <summary>
/// The sign-in (ADR 0006): a username and the shared password (ADR 0011). An inactive account is told apart only after
/// the password matched. Called by the host's /auth/login, which starts the session.
/// </summary>
public static class VerifySignIn
{
    public sealed class Handler(IDbContextFactory<ShipmentDbContext> factory) : IHandler
    {
        // Verified when the username is unknown, so both answers take the same time (no account enumeration).
        private const string DummyHash =
            "AQAAAAEAAYagAAAAEHMfTasCGfhuoqd0wBdrkW+GGIa4qMIY79qMRZPWVUy9zUeLcF7H2N9EvUQ0Zi/y5A==";

        private static readonly PasswordHasher<User> Hasher = new();

        public async Task<(SignInUser? User, SignInFailure Failure)> Handle(
            string? username,
            string? password,
            CancellationToken ct = default
        )
        {
            if (string.IsNullOrWhiteSpace(username) || string.IsNullOrEmpty(password))
                return (null, SignInFailure.WrongCredentials);
            await using var db = await factory.CreateDbContextAsync(ct);
            var user = await db.Users.AsNoTracking().WithUsername(username).FirstOrDefaultAsync(ct);
            if (user is null)
            {
                Hasher.VerifyHashedPassword(null!, DummyHash, password);
                return (null, SignInFailure.WrongCredentials);
            }
            if (
                Hasher.VerifyHashedPassword(user, user.PasswordHash ?? DummyHash, password)
                    == PasswordVerificationResult.Failed
                || user.PasswordHash is null
            )
                return (null, SignInFailure.WrongCredentials);
            return user.Status == UserStatus.Active
                ? (user.ToSignInUser(), SignInFailure.None)
                : (null, SignInFailure.Inactive);
        }
    }
}
