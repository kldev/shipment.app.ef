using Shipment.Application.Dispatch;
using Shipment.Application.Http;
using Shipment.Domain.Carriers;
using Shipment.Domain.Common;
using Shipment.Domain.Dispatch;
using Shipment.Domain.Ordering;
using Shipment.Tests.Scenarios;
using Shipment.Tests.Support;
using static System.Net.HttpStatusCode;

namespace Shipment.Tests.Dispatch;

/// <summary>The courier's steps to the door, the ID check, a failed delivery, and the order that follows (spec 004).</summary>
[Trait("verify", "dispatch")]
[Collection(ApiCollection.Name)]
public sealed class DeliveryTests(ApiFixture api)
{
    [Fact]
    public async Task A_delivered_shipment_frees_the_courier_and_completes_the_order()
    {
        var shop = await TestShop.OpenAsync(api);
        var order = await shop.PackedAsync((await shop.SellsAsync("WINE", ageRestricted: true), 1));
        var shipment = await order.ShipAsync();
        var courier = await TestCourier.ReadyAsync(shop.Admin);
        await shipment.AssignAsync(courier);

        await shipment.DeliverAsync();

        var delivered = await shipment.ReadAsync();
        Assert.Equal(ShipmentStatus.Delivered, delivered.Status);
        Assert.True(delivered.AgeChecked);
        Assert.NotNull(delivered.PickedUpAt);
        Assert.Equal(ShiftStatus.Available, await courier.ShiftAsync());
        Assert.Equal(1, await shipment.EventsAsync("shipment-delivered"));
        Assert.Equal(5, await shipment.EventsAsync("shipment-status-changed"));
        await StepRefusedAsync(
            shop,
            shipment,
            ShipmentStatus.Delivered,
            Conflict,
            "The shipment has ended"
        );

        // The order follows when the runner reacts; the same event again changes nothing.
        Assert.Equal(OrderStatus.Ready, (await order.ReadAsync()).Status);
        Assert.True((await order.CompleteAsync(delivered: true)).IsSuccess);
        Assert.True((await order.CompleteAsync(delivered: true)).IsSuccess);
        var completed = await order.ReadAsync();
        Assert.Equal(OrderStatus.Delivered, completed.Status);
        Assert.NotNull(completed.DeliveredAt);
        // A delivered order cannot fail any more: a refusal the runner retries, then dead-letters.
        var late = await order.CompleteAsync(delivered: false, "Customer absent");
        Assert.Equal(ErrorKind.Conflict, late.Error?.Kind);
    }

    [Fact]
    public async Task The_steps_are_taken_one_at_a_time_in_order()
    {
        var shop = await TestShop.OpenAsync(api);
        var shipment = await shop.ShipmentAsync();
        await StepRefusedAsync(
            shop,
            shipment,
            ShipmentStatus.ArrivedAtPickup,
            Conflict,
            "Assign a courier first"
        );

        await shipment.AssignAsync(await TestCourier.ReadyAsync(shop.Admin));

        await StepRefusedAsync(
            shop,
            shipment,
            ShipmentStatus.PickedUp,
            Conflict,
            "The next step is arrived at pickup"
        );
        await StepRefusedAsync(
            shop,
            shipment,
            ShipmentStatus.Failed,
            BadRequest,
            "The next step is one of"
        );
        var unknown = await shop.Admin.PostRawAsync(
            ApiRoutes.ShipmentAdvance.With(shipment.Id),
            ApiCalls.JsonWith(
                new AdvanceShipment.Request(ShipmentStatus.PickedUp, shipment.RowVersion),
                "status",
                "teleported"
            )
        );
        Assert.Equal(BadRequest, unknown.StatusCode);
    }

    [Fact]
    public async Task A_step_with_a_stale_version_is_a_conflict()
    {
        var shop = await TestShop.OpenAsync(api);
        var shipment = await shop.ShipmentAsync();
        await shipment.AssignAsync(await TestCourier.ReadyAsync(shop.Admin));
        var stale = shipment.RowVersion;
        await shipment.AdvanceAsync(ShipmentStatus.ArrivedAtPickup);

        await shop.Admin.PostRefusedAsync(
            ApiRoutes.ShipmentAdvance.With(shipment.Id),
            new AdvanceShipment.Request(ShipmentStatus.PickedUp, stale),
            Conflict,
            "was changed by someone else"
        );
    }

    [Fact]
    public async Task The_same_step_twice_at_once_is_taken_once()
    {
        var shop = await TestShop.OpenAsync(api);
        var shipment = await shop.ShipmentAsync();
        await shipment.AssignAsync(await TestCourier.ReadyAsync(shop.Admin));

        var statuses = await ApiCalls.RaceAsync(StepAsync, StepAsync);

        Assert.Equal([OK, Conflict], statuses);
        // The assignment and the one step.
        Assert.Equal(2, await shipment.EventsAsync("shipment-status-changed"));

        Task<HttpResponseMessage> StepAsync() =>
            shop.Admin.PostRawAsync(
                ApiRoutes.ShipmentAdvance.With(shipment.Id),
                new AdvanceShipment.Request(ShipmentStatus.ArrivedAtPickup, shipment.RowVersion)
            );
    }

    [Fact]
    public async Task An_18_plus_shipment_is_not_delivered_without_the_id_check()
    {
        var shop = await TestShop.OpenAsync(api);
        var order = await shop.PackedAsync((await shop.SellsAsync("WINE", ageRestricted: true), 1));
        var shipment = await order.ShipAsync();
        await shipment.AssignAsync(await TestCourier.ReadyAsync(shop.Admin));
        await shipment.AdvanceAsync(
            ShipmentStatus.ArrivedAtPickup,
            ShipmentStatus.PickedUp,
            ShipmentStatus.ArrivedAtCustomer
        );

        await StepRefusedAsync(
            shop,
            shipment,
            ShipmentStatus.Delivered,
            BadRequest,
            "confirm that you checked the customer's ID"
        );
    }

    [Theory]
    [InlineData(ShipmentStatus.PickedUp)]
    [InlineData(ShipmentStatus.ArrivedAtCustomer)]
    public async Task A_delivery_fails_after_the_pickup_and_the_order_with_it(ShipmentStatus last)
    {
        var shop = await TestShop.OpenAsync(api);
        var order = await shop.PackedAsync((await shop.SellsAsync("BREAD"), 2));
        var shipment = await order.ShipAsync();
        var courier = await TestCourier.ReadyAsync(shop.Admin);
        await shipment.AssignAsync(courier);
        await shipment.AdvanceAsync(ShipmentStatus.ArrivedAtPickup, ShipmentStatus.PickedUp);
        if (last == ShipmentStatus.ArrivedAtCustomer)
            await shipment.AdvanceAsync(last);

        await shipment.FailAsync("Customer absent");

        var failed = await shipment.ReadAsync();
        Assert.Equal(ShipmentStatus.Failed, failed.Status);
        Assert.Equal("Customer absent", failed.FailureReason);
        Assert.Equal(ShiftStatus.Available, await courier.ShiftAsync());
        Assert.True((await order.CompleteAsync(delivered: false, "Customer absent")).IsSuccess);
        var read = await order.ReadAsync();
        Assert.Equal(OrderStatus.Failed, read.Status);
        Assert.Equal("Customer absent", read.FailureReason);
    }

    [Fact]
    public async Task Failing_needs_the_goods_picked_up_and_a_reason()
    {
        var shop = await TestShop.OpenAsync(api);
        var shipment = await shop.ShipmentAsync();
        var route = ApiRoutes.ShipmentFail.With(shipment.Id);
        await shipment.AssignAsync(await TestCourier.ReadyAsync(shop.Admin));
        await shop.Admin.PostRefusedAsync(
            route,
            new FailShipment.Request("Customer absent", shipment.RowVersion),
            Conflict,
            "Only a shipment the courier has picked up can fail"
        );

        await shipment.AdvanceAsync(ShipmentStatus.ArrivedAtPickup, ShipmentStatus.PickedUp);

        await shop.Admin.PostRefusedAsync(
            route,
            new FailShipment.Request(" ", shipment.RowVersion),
            BadRequest,
            "Say why the delivery failed"
        );
    }

    [Fact]
    public async Task A_freed_courier_takes_the_next_shipment()
    {
        var shop = await TestShop.OpenAsync(api);
        var courier = await TestCourier.ReadyAsync(shop.Admin);
        var first = await shop.ShipmentAsync();
        await first.AssignAsync(courier);
        await first.DeliverAsync();

        var second = await shop.ShipmentAsync();
        await second.AssignAsync(courier);
        await second.DeliverAsync();

        Assert.Equal(ShiftStatus.Available, await courier.ShiftAsync());
    }

    private static Task StepRefusedAsync(
        TestShop shop,
        TestShipment shipment,
        ShipmentStatus step,
        System.Net.HttpStatusCode status,
        string message
    ) =>
        shop.Admin.PostRefusedAsync(
            ApiRoutes.ShipmentAdvance.With(shipment.Id),
            new AdvanceShipment.Request(step, shipment.RowVersion),
            status,
            message
        );
}
