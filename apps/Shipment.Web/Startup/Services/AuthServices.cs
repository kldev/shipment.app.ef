using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components.Server.Circuits;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Shipment.Domain.Common;
using Shipment.Web.Auth;
using SessionOptions = Shipment.Web.Auth.SessionOptions;

namespace Shipment.Web.Startup.Services;

/// <summary>
/// One host, one way in (ADR 0002): the session cookie (shipment.auth). The pages call the slices' handlers in the same
/// process; the REST API under /api answers with 401/403 instead of redirecting to the sign-in page.
/// </summary>
internal static class AuthServices
{
    private const string CookieName = "shipment.auth";

    extension(WebApplicationBuilder builder)
    {
        public void AddAuth()
        {
            builder
                .Services.AddOptions<SessionOptions>()
                .BindConfiguration(SessionOptions.SectionName)
                .ValidateDataAnnotations()
                .ValidateOnStart();
            builder
                .Services.AddOptions<DemoSignInOptions>()
                .BindConfiguration(DemoSignInOptions.SectionName)
                .ValidateDataAnnotations()
                .ValidateOnStart();

            builder
                .Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
                .AddCookie();
            builder
                .Services.AddOptions<CookieAuthenticationOptions>(
                    CookieAuthenticationDefaults.AuthenticationScheme
                )
                .Configure<IOptions<SessionOptions>>(
                    (cookie, session) =>
                    {
                        cookie.Cookie.Name = CookieName;
                        cookie.Cookie.HttpOnly = true;
                        cookie.Cookie.SameSite = SameSiteMode.Lax;
                        cookie.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
                        cookie.ExpireTimeSpan = session.Value.Lifetime;
                        cookie.SlidingExpiration = false;
                        cookie.LoginPath = "/sign-in";
                        cookie.AccessDeniedPath = "/access-denied";
                        cookie.Events.OnValidatePrincipal = AccountCheck.ValidateAsync;
                        // The API answers with a status; pages and Scalar redirect to the sign-in page.
                        cookie.Events.OnRedirectToLogin = ctx => StatusOrRedirect(ctx, 401);
                        cookie.Events.OnRedirectToAccessDenied = ctx => StatusOrRedirect(ctx, 403);
                    }
                );

            builder
                .Services.AddAuthorizationBuilder()
                // Everything needs a signed-in user unless it says otherwise (sign-in page, assets, /health).
                .SetFallbackPolicy(
                    new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build()
                );

            // Password guessing: a few attempts per minute per client address; the form comes back with a message.
            var attempts = builder
                .Configuration.GetSection(SessionOptions.SectionName)
                .Get<SessionOptions>()
                ?.SignInAttemptsPerMinute
                ?? 10;
            builder.Services.AddRateLimiter(o =>
            {
                o.OnRejected = (ctx, _) =>
                {
                    ctx.HttpContext.Response.Redirect("/sign-in?error=throttled");
                    return ValueTask.CompletedTask;
                };
                o.AddPolicy(AuthEndpoints.SignInRateLimit, http =>
                    RateLimitPartition.GetFixedWindowLimiter(
                        http.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                        _ => new FixedWindowRateLimiterOptions
                        {
                            PermitLimit = attempts,
                            Window = TimeSpan.FromMinutes(1),
                        }
                    )
                );
            });

            builder.Services.AddHttpContextAccessor();
            builder.Services.AddScoped<CurrentActor>();
            builder.Services.AddScoped<ICurrentActor>(sp => sp.GetRequiredService<CurrentActor>());
            builder.Services.TryAddEnumerable(
                ServiceDescriptor.Scoped<CircuitHandler, ActorCircuitHandler>()
            );
        }
    }

    private static Task StatusOrRedirect(
        RedirectContext<CookieAuthenticationOptions> ctx,
        int status
    )
    {
        if (ApiPaths.IsApi(ctx.Request.Path))
            ctx.Response.StatusCode = status;
        else
            ctx.Response.Redirect(ctx.RedirectUri);
        return Task.CompletedTask;
    }
}
