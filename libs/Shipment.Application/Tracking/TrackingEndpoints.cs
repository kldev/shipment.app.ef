using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Shipment.Application.Http;

namespace Shipment.Application.Tracking;

/// <summary>The tracking context: routes in two legs, the positions along them and the demo's simulator.</summary>
internal sealed class TrackingEndpoints : IEndpointGroup
{
    public void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("").WithTags(ApiTags.Tracking);

        ListTracking.Map(group);
        GetShipmentTracking.Map(group);
        ListPings.Map(group);
        SetSimulation.Map(group);
    }
}
