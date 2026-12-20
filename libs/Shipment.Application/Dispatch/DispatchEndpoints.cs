using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Shipment.Application.Http;

namespace Shipment.Application.Dispatch;

/// <summary>The dispatch context: the shipment of a packed order and the courier who takes it (ADR 0006).</summary>
internal sealed class DispatchEndpoints : IEndpointGroup
{
    public void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("").WithTags(ApiTags.Dispatch);

        ListShipments.Map(group);
        SearchShipments.Map(group);
        GetShipment.Map(group);
        ListProposals.Map(group);
        AssignCourier.Map(group);
        AdvanceShipment.Map(group);
        FailShipment.Map(group);
        UnassignCourier.Map(group);
    }
}
