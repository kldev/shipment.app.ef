using Shipment.Application.Http;
using Shipment.Application.Ordering;
using Shipment.Domain.Ordering;
using Shipment.Tests.Scenarios;
using Shipment.Tests.Support;
using static System.Net.HttpStatusCode;

namespace Shipment.Tests.Ordering;

/// <summary>Cancelling an order: with a reason, and only before its packing starts (spec 003).</summary>
[Trait("verify", "ordering")]
[Collection(ApiCollection.Name)]
public sealed class CancelOrderTests(ApiFixture api)
{
    private const string TooLate = "has not started packing can be cancelled";

    [Fact]
    public async Task A_placed_order_is_cancelled_with_the_reason()
    {
        var (shop, order) = await OrderAsync();

        await order.CancelAsync("Customer changed their mind");

        var read = await order.ReadAsync();
        Assert.Equal(OrderStatus.Cancelled, read.Status);
        Assert.Equal("Customer changed their mind", read.CancelReason);
        Assert.Equal(1, await order.EventsAsync("order-cancelled"));
        await shop.Admin.PostRefusedAsync(
            ApiRoutes.OrderPickingStart.With(order.Id),
            new VersionOf(order.RowVersion),
            Conflict,
            "not waiting to be packed"
        );
    }

    [Fact]
    public async Task Cancelling_needs_a_reason_and_the_current_version()
    {
        var (shop, order) = await OrderAsync();
        var route = ApiRoutes.OrderCancel.With(order.Id);

        await shop.Admin.PostRefusedAsync(
            route,
            new CancelOrder.Request(" ", order.RowVersion),
            BadRequest,
            "Say why the order is cancelled"
        );
        await shop.Admin.PostRefusedAsync(
            route,
            new CancelOrder.Request("Customer changed their mind", order.RowVersion + 1),
            Conflict,
            "was changed by someone else"
        );
    }

    [Fact]
    public async Task An_order_being_packed_cannot_be_cancelled()
    {
        var (shop, order) = await OrderAsync();
        await order.StartPickingAsync();

        await shop.Admin.PostRefusedAsync(
            ApiRoutes.OrderCancel.With(order.Id),
            new CancelOrder.Request("Too late", order.RowVersion),
            Conflict,
            TooLate
        );
    }

    [Fact]
    public async Task A_ready_order_cannot_be_cancelled_or_picked_again()
    {
        var (shop, order) = await OrderAsync();
        await order.PackAsync(1);

        await shop.Admin.PostRefusedAsync(
            ApiRoutes.OrderCancel.With(order.Id),
            new CancelOrder.Request("Too late", order.RowVersion),
            Conflict,
            TooLate
        );
        await shop.Admin.PostRefusedAsync(
            ApiRoutes.OrderPickingStart.With(order.Id),
            new VersionOf(order.RowVersion),
            Conflict,
            "not waiting to be packed"
        );
    }

    [Fact]
    public async Task An_unknown_order_is_not_found()
    {
        var admin = await api.AsAsync(ApiFixture.Admin);

        await admin.PostRefusedAsync(
            ApiRoutes.OrderCancel.With(Guid.CreateVersion7()),
            new CancelOrder.Request("x", RowVersion: 1),
            NotFound,
            "Order not found"
        );
    }

    private async Task<(TestShop Shop, TestOrder Order)> OrderAsync()
    {
        var shop = await TestShop.OpenAsync(api);
        return (shop, await shop.PlaceAsync((await shop.SellsAsync("MILK"), 1)));
    }
}
