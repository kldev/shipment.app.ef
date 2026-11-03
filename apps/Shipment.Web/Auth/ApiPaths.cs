namespace Shipment.Web.Auth;

/// <summary>Paths that answer with a status and a JSON body, never with a page.</summary>
public static class ApiPaths
{
    public static readonly string[] Prefixes = ["/api", "/openapi", "/auth"];

    public static bool IsApi(PathString path) => Prefixes.Any(p => path.StartsWithSegments(p));
}
