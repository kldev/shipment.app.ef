using Microsoft.AspNetCore.Components.Authorization;
using Shipment.Web.Auth;
using Shipment.Web.Presentation;

namespace Shipment.Web.Startup.Services;

internal static class FrontServices
{
    extension(WebApplicationBuilder builder)
    {
        /// <summary>The front: Blazor, interactive server, in this same host (ADR 0002).</summary>
        public void AddFront()
        {
            builder.Services.AddRazorComponents().AddInteractiveServerComponents();
            builder.Services.AddCascadingAuthenticationState();
            // After the defaults: the circuit re-checks the session every minute.
            builder.Services.AddScoped<AuthenticationStateProvider, SessionRevalidation>();
            builder.Services.AddScoped<CurrentUser>();
            builder.Services.AddSingleton<Attempt>();
        }
    }
}
