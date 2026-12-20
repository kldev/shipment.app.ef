using Shipment.Domain.Carriers;
using Shipment.Domain.Common;
using Shipment.Domain.Dispatch;
using Shipment.Domain.Tracking;

namespace Shipment.Tests.Domain;

/// <summary>What is left of a route and the ETA. Without a database, through the public API of the domain only.</summary>
[Trait("verify", "domain")]
public sealed class RemainingRouteTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 1, 10, 0, 0, TimeSpan.Zero);

    // 1000 m in 200 s to the pickup point, 3000 m in 900 s to the customer.
    private readonly Route _route = new(Guid.CreateVersion7());
    private readonly Delivery _delivery = new(
        Guid.CreateVersion7(),
        "SHP-1",
        new DeliveryTrip(
            Guid.CreateVersion7(),
            "ORD-1",
            Guid.CreateVersion7(),
            "Ola",
            "Grocer",
            Guid.CreateVersion7(),
            "Kazimierz",
            "ul. Miodowa 22",
            50.0513m,
            19.9446m,
            "Home",
            "ul. Długa 15",
            "Kraków",
            null,
            50.0706m,
            19.9377m,
            2300,
            2,
            1200,
            SizeClass.S,
            false
        ),
        VehicleType.Bike
    );

    public RemainingRouteTests()
    {
        var courier = Guid.CreateVersion7();
        _route.Set(
            courier,
            "bike",
            false,
            new LegData("{}", 1000, 200),
            new LegData("{}", 3000, 900),
            Now,
            Now
        );
        _delivery.Assign(courier, Now);
    }

    [Fact]
    public void Both_legs_are_ahead_until_the_courier_moves()
    {
        Assert.Equal(new RemainingRoute(4000, 1100), _route.Remaining(_delivery));

        _route.Progress(RouteLeg.ToPickup, 500, Now);
        Assert.Equal(new RemainingRoute(3500, 1000), _route.Remaining(_delivery));
        Assert.Equal(Now.AddSeconds(1000), _route.EtaAt(_delivery, Now));
    }

    [Fact]
    public void At_the_pickup_point_the_whole_second_leg_is_ahead()
    {
        _route.Progress(RouteLeg.ToPickup, 500, Now);
        Advance(ShipmentStatus.ArrivedAtPickup);

        Assert.Equal(new RemainingRoute(3000, 900), _route.Remaining(_delivery));
    }

    [Fact]
    public void With_the_goods_only_the_rest_of_the_second_leg_is_ahead()
    {
        Advance(ShipmentStatus.ArrivedAtPickup, ShipmentStatus.PickedUp);
        // Still the progress of the first leg: it says nothing about the second.
        _route.Progress(RouteLeg.ToPickup, 1000, Now);
        Assert.Equal(new RemainingRoute(3000, 900), _route.Remaining(_delivery));

        _route.Progress(RouteLeg.ToCustomer, 1000, Now);
        Assert.Equal(new RemainingRoute(2000, 600), _route.Remaining(_delivery));

        _route.Progress(RouteLeg.ToCustomer, 5000, Now);
        Assert.Equal(new RemainingRoute(0, 0), _route.Remaining(_delivery));
    }

    [Fact]
    public void A_failed_shipment_never_arrives()
    {
        Advance(ShipmentStatus.ArrivedAtPickup, ShipmentStatus.PickedUp);
        _delivery.Fail("Nobody at home", Now);
        Assert.Null(_route.EtaAt(_delivery, Now));
        Assert.Equal(new RemainingRoute(0, 0), _route.Remaining(_delivery));
    }

    [Fact]
    public void A_delivered_shipment_keeps_the_time_it_arrived()
    {
        Advance(
            ShipmentStatus.ArrivedAtPickup,
            ShipmentStatus.PickedUp,
            ShipmentStatus.ArrivedAtCustomer,
            ShipmentStatus.Delivered
        );

        Assert.Equal(Now, _route.EtaAt(_delivery, Now.AddHours(1)));
    }

    private void Advance(params ShipmentStatus[] steps)
    {
        foreach (var step in steps)
            Assert.True(_delivery.Advance(step, false, Now).IsSuccess);
    }
}
