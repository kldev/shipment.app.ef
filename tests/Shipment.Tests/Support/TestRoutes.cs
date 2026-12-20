namespace Shipment.Tests.Support;

/// <summary>Routes with their ids filled in - the host's constants with the parameter replaced.</summary>
public static class TestRoutes
{
    extension(string route)
    {
        public string With(Guid id) =>
            System.Text.RegularExpressions.Regex.Replace(
                route,
                @"\{[a-zA-Z]+:guid\}",
                id.ToString(),
                default,
                TimeSpan.FromSeconds(1)
            );
    }
}
