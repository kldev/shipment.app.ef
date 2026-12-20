using System.Text.Json.Nodes;
using Shipment.Application.Http;
using Shipment.Application.Tracking;
using Shipment.Tests.Scenarios;
using Shipment.Tests.Support;
using static System.Net.HttpStatusCode;

namespace Shipment.Tests.Web;

/// <summary>What every endpoint has in common: enums by name, and a 404 for an unknown id.</summary>
[Trait("verify", "web")]
[Collection(ApiCollection.Name)]
public sealed class WireFormatTests(ApiFixture api)
{
    [Fact]
    public async Task A_size_is_written_as_people_write_it_and_a_number_does_not_bind()
    {
        var shop = await TestShop.OpenAsync(api);
        var sofa = ApiCalls.JsonWith(Valid.Product(shop.PartnerId), "sizeClass", "XL");

        await shop.Admin.PostAsync(ApiRoutes.Products, sofa);

        // Read as plain JSON: the name on the wire, not what the records make of it.
        var listed = Assert.Single(
            await shop.Admin.ListAsync<JsonObject>(
                $"{ApiRoutes.Products}?partnerId={shop.PartnerId}"
            )
        );
        Assert.Equal("XL", listed["sizeClass"]!.GetValue<string>());
        Assert.Equal(
            "XL",
            await api.ScalarAsync<string>(
                $"SELECT size_class::text FROM catalog.products WHERE partner_id = '{shop.PartnerId}'"
            )
        );
        var number = await shop.Admin.PostRawAsync(
            ApiRoutes.Products,
            ApiCalls.JsonWith(Valid.Product(shop.PartnerId), "sizeClass", 4)
        );
        Assert.Equal(BadRequest, number.StatusCode);
    }

    [Theory]
    [InlineData(ApiRoutes.Orders, "status", "cancelled")]
    [InlineData(ApiRoutes.Shipments, "status", "arrived_at_customer")]
    [InlineData(ApiRoutes.PickupPoints, "status", "active")]
    [InlineData(ApiRoutes.CourierDocuments, "state", "expiring")]
    [InlineData(ApiRoutes.BillingEntries, "kind", "capture_goods")]
    public async Task A_filter_takes_the_wire_names_of_its_enum(
        string route,
        string filter,
        string value
    )
    {
        var admin = await api.AsAsync(ApiFixture.Admin);

        Assert.Equal(OK, await admin.StatusAsync($"{route}?{filter}={value}"));
        Assert.Equal(BadRequest, await admin.StatusAsync($"{route}?{filter}=nope"));
    }

    [Theory]
    [InlineData(ApiRoutes.Order)]
    [InlineData(ApiRoutes.Shipment)]
    [InlineData(ApiRoutes.ShipmentTracking)]
    [InlineData(ApiRoutes.OrderBilling)]
    [InlineData(ApiRoutes.Customer)]
    [InlineData(ApiRoutes.PickupPoint)]
    public async Task An_unknown_id_is_not_found(string route)
    {
        var admin = await api.AsAsync(ApiFixture.Admin);

        Assert.Equal(NotFound, await admin.StatusAsync(route.With(Guid.CreateVersion7())));
    }

    [Fact]
    public async Task Simulating_an_unknown_shipment_is_not_found()
    {
        var admin = await api.AsAsync(ApiFixture.Admin);

        var response = await admin.PutRawAsync(
            ApiRoutes.ShipmentSimulation.With(Guid.CreateVersion7()),
            new SetSimulation.Request(Simulated: true)
        );

        Assert.Equal(NotFound, response.StatusCode);
    }
}
