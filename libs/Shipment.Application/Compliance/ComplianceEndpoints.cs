using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Shipment.Application.Http;

namespace Shipment.Application.Compliance;

/// <summary>The compliance context: the couriers' documents and whether a courier may take orders.</summary>
internal sealed class ComplianceEndpoints : IEndpointGroup
{
    public void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("").WithTags(ApiTags.Compliance);

        ListDocuments.Map(group);
        SetDocument.Map(group);
        VerifyDocument.Map(group);
        ListClearance.Map(group);
        CheckAge.Map(group);
    }
}
