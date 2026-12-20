using Shipment.Application.Dispatch;
using Shipment.Domain.Common;
using Shipment.Domain.Dispatch;
using Shipment.Tests.Scenarios;
using Shipment.Tests.Support;

namespace Shipment.Tests.Dispatch;

/// <summary>The shipment the runner creates from a packed order, and the vehicle it needs (spec 004).</summary>
[Trait("verify", "dispatch")]
[Collection(ApiCollection.Name)]
public sealed class CreateShipmentTests(ApiFixture api)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_packed_order_becomes_a_shipment_that_waits_for_a_courier()
    {
        var shop = await TestShop.OpenAsync(api);
        var order = await shop.PackedAsync(
            (await shop.SellsAsync("BREAD", weightG: 600), 2),
            (await shop.SellsAsync("WINE", weightG: 1300, ageRestricted: true), 1)
        );

        var shipment = await order.ShipAsync();

        var row = await shipment.ReadAsync();
        Assert.StartsWith("SHP-", row.Code);
        Assert.Equal(ShipmentStatus.Available, row.Status);
        Assert.Equal(2 * 600 + 1300, row.WeightG);
        Assert.Equal(3, row.ItemCount);
        Assert.True(row.AgeCheckRequired);
        Assert.Equal("Kazimierz", row.PickupPointName);
        Assert.Equal("ul. Długa 15", row.DropoffAddressLine);
    }

    [Theory]
    [InlineData(1, "bike")] // up to 8 kg
    [InlineData(2, "car")] // up to 40 kg
    [InlineData(9, "van")]
    public async Task The_smallest_vehicle_that_carries_the_weight_is_required(
        int fiveKiloCrates,
        string vehicle
    )
    {
        var shop = await TestShop.OpenAsync(api);
        var crate = await shop.SellsAsync("CRATE", weightG: 5000, sizeClass: SizeClass.M);

        var shipment = await (await shop.PackedAsync((crate, fiveKiloCrates))).ShipAsync();

        Assert.Equal(vehicle, shipment.Created.RequiredVehicle);
    }

    [Fact]
    public async Task An_event_delivered_twice_makes_one_shipment()
    {
        var shop = await TestShop.OpenAsync(api);
        var order = await shop.PackedAsync((await shop.SellsAsync("BREAD"), 1));

        var first = await order.ShipAsync();
        var second = await order.ShipAsync();

        Assert.Equal(first.Id, second.Id);
    }

    [Fact]
    public async Task An_event_delivered_twice_at_once_makes_one_shipment()
    {
        var shop = await TestShop.OpenAsync(api);
        var order = await shop.PackedAsync((await shop.SellsAsync("BREAD"), 1));

        await api.ReactTwiceAtOnceAsync<CreateShipment.Handler>(h => h.Handle(order.Id, Ct));

        Assert.Single(await order.ShipmentsAsync());
    }

    [Fact]
    public async Task An_order_that_is_not_ready_gets_no_shipment()
    {
        var shop = await TestShop.OpenAsync(api);
        var order = await shop.PlaceAsync((await shop.SellsAsync("BREAD"), 1));
        await order.CancelAsync("Changed my mind");

        await api.ReactAsync<CreateShipment.Handler>(h => h.Handle(order.Id, Ct));

        Assert.Empty(await order.ShipmentsAsync());
    }
}
