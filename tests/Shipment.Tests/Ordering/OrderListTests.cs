using Shipment.Application.Http;
using Shipment.Application.Ordering;
using Shipment.Tests.Scenarios;
using Shipment.Tests.Support;
using static System.Net.HttpStatusCode;

namespace Shipment.Tests.Ordering;

/// <summary>The list of orders and its filters (spec 003).</summary>
[Trait("verify", "ordering")]
[Collection(ApiCollection.Name)]
public sealed class OrderListTests(ApiFixture api)
{
    [Fact]
    public async Task Orders_are_filtered_by_their_status_and_customer()
    {
        var shop = await TestShop.OpenAsync(api);
        var order = await shop.PlaceAsync((await shop.SellsAsync("BREAD"), 1));
        Assert.Equal([order.Id], await WithStatusAsync("placed"));

        await order.StartPickingAsync();

        Assert.Equal([order.Id], await WithStatusAsync("picking"));
        Assert.Empty(await WithStatusAsync("placed"));

        async Task<IEnumerable<Guid>> WithStatusAsync(string status) =>
            (
                await shop.Admin.ListAsync<OrderRow>(
                    $"{ApiRoutes.Orders}?status={status}&customerId={shop.Customer.Id}"
                )
            ).Select(o => o.Id);
    }

    [Theory]
    [InlineData("nope")]
    [InlineData("1")]
    public async Task An_unknown_status_is_a_bad_request(string status)
    {
        var admin = await api.AsAsync(ApiFixture.Admin);

        Assert.Equal(BadRequest, await admin.StatusAsync($"{ApiRoutes.Orders}?status={status}"));
    }
}
