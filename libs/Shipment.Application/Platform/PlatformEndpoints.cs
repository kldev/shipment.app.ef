using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Shipment.Application.Http;

namespace Shipment.Application.Platform;

/// <summary>The platform context: the operator's people and the sign-in (ADR 0006).</summary>
internal sealed class PlatformEndpoints : IEndpointGroup
{
    public void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("").WithTags(ApiTags.Platform);

        GetMe.Map(group);
        ListUsers.Map(group);
    }
}
