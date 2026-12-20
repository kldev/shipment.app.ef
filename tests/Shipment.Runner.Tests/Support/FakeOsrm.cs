using System.Net;
using System.Text;

namespace Shipment.Runner.Tests.Support;

/// <summary>OSRM's answers without the internet: 1500 m and 300 s for every leg, or out of order.</summary>
public sealed class FakeOsrm : HttpMessageHandler
{
    public const int LegM = 1500;

    private const string Route = """
        {"code":"Ok","routes":[{"distance":1500.2,"duration":300.1,
          "geometry":{"type":"LineString","coordinates":[[19.9446,50.0513],[19.9377,50.0706]]}}]}
        """;

    public bool Down { get; set; }

    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken
    ) =>
        Task.FromResult(
            Down
                ? new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)
                : new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(Route, Encoding.UTF8, "application/json"),
                }
        );
}
