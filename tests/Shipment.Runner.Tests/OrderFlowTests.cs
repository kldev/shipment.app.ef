using Shipment.Domain.Ordering;
using Shipment.Runner.Tests.Support;

namespace Shipment.Runner.Tests;

/// <summary>
/// An order through the real runner: every reaction comes from the outbox through RabbitMQ (ADR 0007), no test calls one.
/// </summary>
[Trait("verify", "runner")]
[Collection(RunnerCollection.Name)]
public sealed class OrderFlowTests(RunnerFixture runner)
{
    [Fact]
    public async Task An_order_is_shipped_delivered_and_settled_by_its_events()
    {
        var trip = await Trip.PlaceAsync(runner);
        // 20.00 of goods, 8.99 for the delivery, 2.00 of tip.
        Assert.Equal(["Authorization 3099"], await trip.LedgerOfAsync(1));

        await trip.PackAsync(1);
        Assert.Equal(
            [
                "Authorization 3099",
                "CaptureFee 899",
                "CaptureGoods 1000",
                "CaptureTip 200",
                "Refund 1000",
            ],
            await trip.LedgerOfAsync(5)
        );

        await trip.AssignCourierAsync();
        var route = await trip.RouteAsync();
        Assert.False(route.Approximate);
        Assert.Equal(FakeOsrm.LegM, route.ToPickupDistanceM);
        Assert.Equal(FakeOsrm.LegM, route.ToCustomerDistanceM);

        await trip.DeliverAsync();
        await trip.OrderWhenAsync(OrderStatus.Delivered);
        var ledger = await trip.LedgerOfAsync(8);
        Assert.Contains("Commission 150", ledger);
        Assert.Contains("Tip 200", ledger);
        Assert.Single(ledger, e => e.StartsWith("Payout ", StringComparison.Ordinal));
    }

    [Fact]
    public async Task An_order_with_nothing_on_the_shelf_is_refunded_and_never_shipped()
    {
        var trip = await Trip.PlaceAsync(runner);
        await trip.LedgerOfAsync(1);

        await trip.PackAsync(0);

        Assert.Equal(["Authorization 3099", "Refund 3099"], await trip.LedgerOfAsync(2));
        Assert.Equal(OrderStatus.Cancelled, (await trip.OrderAsync()).Status);
        Assert.Empty(await trip.ShipmentsAsync());
    }

    [Fact]
    public async Task Without_osrm_the_route_is_a_straight_line_marked_approximate()
    {
        var trip = await Trip.PlaceAsync(runner);
        await trip.PackAsync(2);
        runner.Osrm.Down = true;
        try
        {
            await trip.AssignCourierAsync();

            var route = await trip.RouteAsync();

            Assert.True(route.Approximate);
            // About 2.2 km in a straight line from Kazimierz to ul. Długa.
            Assert.InRange(route.ToCustomerDistanceM, 2000, 2500);
        }
        finally
        {
            runner.Osrm.Down = false;
        }
    }
}
