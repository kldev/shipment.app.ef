using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Scalar.AspNetCore;
using Shipment.Api.Auth;
using Shipment.Api.Components;
using Shipment.Api.Health;
using Shipment.Application.Http;

namespace Shipment.Api.Startup.Pipeline;

internal static class EndpointMapping
{
    extension(WebApplication app)
    {
        /// <summary>The REST API (the endpoint of every slice) and its OpenAPI document.</summary>
        public void MapApi()
        {
            app.MapOpenApi().AllowAnonymous();
            app.MapEndpoints();
        }

        public void MapHealth()
        {
            app.MapHealthChecks("/health", new HealthCheckOptions { Predicate = _ => false })
                .AllowAnonymous();
            app.MapHealthChecks(
                    "/health/ready",
                    new HealthCheckOptions
                    {
                        Predicate = check => check.Tags.Contains(HealthTags.Ready),
                        ResponseWriter = HealthResponse.WriteAsync,
                    }
                )
                .AllowAnonymous();
        }

        /// <summary>
        /// The API reference, the pages and the API's 404s. The reference sits behind the sign-in (as in Tech Lead Wiki);
        /// nothing leaves the machine: no fonts from Scalar's CDN, no telemetry, no AI agent.
        /// In Shipment's palette.
        /// </summary>
        public void MapFront()
        {
            app.MapScalarApiReference(o =>
                o.WithTitle("Shipment API")
                    .AddDocument(
                        ApiRoutes.Document,
                        "Shipment API",
                        $"/openapi/{ApiRoutes.Document}.json"
                    )
                    .DisableDefaultFonts()
                    .DisableTelemetry()
                    .DisableAgent()
                    .DisableMcp()
                    .ForceDarkMode()
                    .HideDarkModeToggle()
                    .WithCustomCss(ScalarPalette.Css)
            );
            // Assets carry no data and the sign-in page needs them.
            app.MapStaticAssets().AllowAnonymous();
            app.MapRazorComponents<App>().AddInteractiveServerRenderMode();
            // An unknown /api/x must stay a 404, not become the Blazor "not found" page with 200.
            foreach (var prefix in ApiPaths.Prefixes)
                app.MapFallback($"{prefix}/{{**path}}", () => Results.NotFound()).AllowAnonymous();
        }
    }
}
