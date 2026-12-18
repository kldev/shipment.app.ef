namespace Shipment.Api.Startup.Pipeline;

internal static class CrossSiteWriteGuard
{
    extension(IApplicationBuilder app)
    {
        /// <summary>
        /// Writes from another site are refused (Tech Lead Wiki's filter): the session cookie would ride along with a form
        /// or a fetch from another origin. Browsers send Sec-Fetch-Site and Origin; curl and tests send neither and pass.
        /// </summary>
        public void UseCrossSiteWriteGuard() =>
            app.Use(
                async (context, next) =>
                {
                    var request = context.Request;
                    if (!HttpMethods.IsGet(request.Method) && !HttpMethods.IsHead(request.Method))
                    {
                        var site = request.Headers["Sec-Fetch-Site"].ToString();
                        var origin = request.Headers.Origin.ToString();
                        var foreignOrigin =
                            origin.Length > 0
                            && (
                                !Uri.TryCreate(origin, UriKind.Absolute, out var url)
                                || !string.Equals(
                                    url.Host,
                                    request.Host.Host,
                                    StringComparison.OrdinalIgnoreCase
                                )
                            );
                        if (site is "cross-site" or "same-site" || foreignOrigin)
                        {
                            context.Response.StatusCode = StatusCodes.Status403Forbidden;
                            return;
                        }
                    }
                    await next(context);
                }
            );
    }
}
