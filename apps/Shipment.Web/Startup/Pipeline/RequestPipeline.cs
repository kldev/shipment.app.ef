using Shipment.Observability.AspNetCore;
using Shipment.Web.Auth;

namespace Shipment.Web.Startup.Pipeline;

internal static class RequestPipeline
{
    extension(WebApplication app)
    {
        /// <summary>The middleware, in this order.</summary>
        public void UseRequestPipeline()
        {
            // First: the request logging, the session cookie and the rate limiter see the browser's scheme and address.
            app.UseForwardedHeaders();
            // Before the exception handler: an unhandled exception is logged with its request, not as a plain 500.
            app.UseShipmentRequestLogging();
            // A request that does not bind (a bad enum name, an unreadable body) keeps its 400 - in Development Minimal APIs
            // throw it instead of answering, and the handler would make it a 500.
            app.UseExceptionHandler(
                new ExceptionHandlerOptions
                {
                    StatusCodeSelector = exception =>
                        exception is BadHttpRequestException bad
                            ? bad.StatusCode
                            : StatusCodes.Status500InternalServerError,
                }
            );
            // Pages only: an API status keeps its JSON (or empty) body instead of the Blazor "not found" page.
            app.UseWhen(
                http => !ApiPaths.IsApi(http.Request.Path),
                pages =>
                    pages.UseStatusCodePagesWithReExecute(
                        "/not-found",
                        createScopeForStatusCodePages: true
                    )
            );
            // After the pages' 404: the second run with /not-found must be routed again. Without this line the framework
            // routes once, before everything, and an unknown address is an empty answer.
            app.UseRouting();
            app.UseCrossSiteWriteGuard();
            app.UseRateLimiter();
            app.UseAuthentication();
            app.UseAuthorization();
            app.UseAntiforgery();
        }
    }
}
