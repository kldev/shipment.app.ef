using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Shipment.Application.Http;

namespace Shipment.Application.Crm;

/// <summary>The crm context: partners and their pickup points, customers and their delivery addresses.</summary>
internal sealed class CrmEndpoints : IEndpointGroup
{
    public void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("").WithTags(ApiTags.Crm);

        ListPartners.Map(group);
        SearchPartners.Map(group);
        GetPartner.Map(group);
        CreatePartner.Map(group);
        UpdatePartner.Map(group);
        ListPickupPoints.Map(group);
        GetPickupPoint.Map(group);
        CreatePickupPoint.Map(group);
        UpdatePickupPoint.Map(group);
        ListCustomers.Map(group);
        SearchCustomers.Map(group);
        GetCustomer.Map(group);
        CreateCustomer.Map(group);
        UpdateCustomer.Map(group);
        ListCustomerAddresses.Map(group);
        CreateCustomerAddress.Map(group);
        UpdateCustomerAddress.Map(group);
    }
}
