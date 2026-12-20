using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Shipment.Application.Http;

namespace Shipment.Application.Carriers;

/// <summary>The carriers context: couriers, their vehicle, shift and last known position.</summary>
internal sealed class CarriersEndpoints : IEndpointGroup
{
    public void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("").WithTags(ApiTags.Carriers);

        ListVehicleTypes.Map(group);
        ListCouriers.Map(group);
        SearchCouriers.Map(group);
        GetCourier.Map(group);
        CreateCourier.Map(group);
        UpdateCourier.Map(group);
        StartShift.Map(group);
        EndShift.Map(group);
        SetCourierPosition.Map(group);
    }
}
