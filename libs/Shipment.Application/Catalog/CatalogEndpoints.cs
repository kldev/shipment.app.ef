using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Shipment.Application.Http;

namespace Shipment.Application.Catalog;

/// <summary>The catalog context: what partners sell, its price, size and whether customers see it.</summary>
internal sealed class CatalogEndpoints : IEndpointGroup
{
    public void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("").WithTags(ApiTags.Catalog);

        ListProducts.Map(group);
        ListCategories.Map(group);
        CreateProduct.Map(group);
        UpdateProduct.Map(group);
        SetProductListed.Map(group);
    }
}
