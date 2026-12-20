using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Shipment.Application.Platform;

namespace Shipment.Web.Auth;

/// <summary>
/// The cookie lives for hours, the account may not: every request that needs a session checks that its account is still
/// active, and ends the session when it is not. An open circuit has its own check (<see cref="SessionRevalidation"/>).
/// </summary>
internal static class AccountCheck
{
    public static async Task ValidateAsync(CookieValidatePrincipalContext context)
    {
        var http = context.HttpContext;
        // Assets, health and the sign-in page are for everyone: no query for them.
        if (http.GetEndpoint()?.Metadata.GetMetadata<IAllowAnonymous>() is not null)
            return;
        var accounts = http.RequestServices.GetRequiredService<GetActiveUser.Handler>();
        if (
            SessionClaims.UserIdOf(context.Principal) is { } id
            && await accounts.Handle(id, http.RequestAborted) is not null
        )
            return;
        context.RejectPrincipal();
        await http.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
    }
}
