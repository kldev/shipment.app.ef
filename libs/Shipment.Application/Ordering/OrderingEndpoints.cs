using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Shipment.Application.Http;

namespace Shipment.Application.Ordering;

/// <summary>The ordering context: a customer's order from one partner's open pickup point, and the store packing it.</summary>
internal sealed class OrderingEndpoints : IEndpointGroup
{
    public void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("").WithTags(ApiTags.Ordering);

        ListOrders.Map(group);
        SearchOrders.Map(group);
        GetOrder.Map(group);
        ListOrderLines.Map(group);
        GetQuote.Map(group);
        ListDeliveryFeeBands.Map(group);
        PlaceOrder.Map(group);
        CancelOrder.Map(group);
        ListPickingQueue.Map(group);
        ListPickingHistory.Map(group);
        StartPicking.Map(group);
        FinishPicking.Map(group);
    }
}
