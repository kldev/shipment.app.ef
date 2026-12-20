using Shipment.Domain.Carriers;
using Shipment.Domain.Common;
using Shipment.Domain.Dispatch;

namespace Shipment.Tests.Domain;

/// <summary>The courier's steps, the ID check and the ends of a delivery. Without a database, through the public API of the domain only.</summary>
[Trait("verify", "domain")]
public sealed class DeliveryStepTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 1, 10, 0, 0, TimeSpan.Zero);

    private static Delivery DeliveryOf(bool ageCheckRequired) =>
        new(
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
                ageCheckRequired
            ),
            VehicleType.Bike
        );

    [Fact]
    public void A_delivery_takes_its_steps_one_at_a_time_in_order()
    {
        var delivery = DeliveryOf(ageCheckRequired: false);
        Assert.Equal(ShipmentStatus.Available, delivery.Status);
        Assert.Equal(
            ErrorKind.Conflict,
            delivery.Advance(ShipmentStatus.ArrivedAtPickup, false, Now).Error?.Kind
        );
        Assert.Equal(ErrorKind.Conflict, delivery.Unassign().Error?.Kind);

        var courier = Guid.CreateVersion7();
        Assert.True(delivery.Assign(courier, Now).IsSuccess);
        Assert.Equal(ShipmentStatus.CourierAssigned, delivery.Status);
        Assert.Equal(courier, delivery.CourierId);
        Assert.Equal(ErrorKind.Conflict, delivery.Assign(Guid.CreateVersion7(), Now).Error?.Kind);

        // No skipping, no going back, no repeating.
        Assert.Equal(
            ErrorKind.Conflict,
            delivery.Advance(ShipmentStatus.PickedUp, false, Now).Error?.Kind
        );
        Assert.Equal(
            ErrorKind.Conflict,
            delivery.Advance(ShipmentStatus.Delivered, true, Now).Error?.Kind
        );
        Assert.True(delivery.Advance(ShipmentStatus.ArrivedAtPickup, false, Now).IsSuccess);
        Assert.NotNull(delivery.ArrivedAtPickupAt);
        Assert.Equal(
            ErrorKind.Conflict,
            delivery.Advance(ShipmentStatus.ArrivedAtPickup, false, Now).Error?.Kind
        );
        // Back to an earlier state is refused (assigned is not a step of Advance at all).
        Assert.False(delivery.Advance(ShipmentStatus.CourierAssigned, false, Now).IsSuccess);
        Assert.Equal(ShipmentStatus.ArrivedAtPickup, delivery.Status);
        // Failed is not a step.
        Assert.Equal(
            ErrorKind.Validation,
            delivery.Advance(ShipmentStatus.Failed, false, Now).Error?.Kind
        );
        Assert.Equal(
            ErrorKind.Validation,
            delivery.Advance(ShipmentStatus.Available, false, Now).Error?.Kind
        );
        // Before pickup: unassign yes, fail no.
        Assert.Equal(ErrorKind.Conflict, delivery.Fail("Customer absent", Now).Error?.Kind);

        Assert.True(delivery.Advance(ShipmentStatus.PickedUp, false, Now).IsSuccess);
        Assert.NotNull(delivery.PickedUpAt);
        Assert.Equal(ErrorKind.Conflict, delivery.Unassign().Error?.Kind);
        Assert.True(delivery.Advance(ShipmentStatus.ArrivedAtCustomer, false, Now).IsSuccess);
        // No 18+ in the bag: no ID check needed.
        Assert.True(delivery.Advance(ShipmentStatus.Delivered, false, Now).IsSuccess);
        Assert.Equal(ShipmentStatus.Delivered, delivery.Status);
        Assert.NotNull(delivery.DeliveredAt);
        Assert.False(delivery.IsActive);

        Assert.Equal(
            ErrorKind.Conflict,
            delivery.Advance(ShipmentStatus.Delivered, false, Now).Error?.Kind
        );
        Assert.Equal(ErrorKind.Conflict, delivery.Fail("late", Now).Error?.Kind);
        Assert.Equal(ErrorKind.Conflict, delivery.Unassign().Error?.Kind);
    }

    [Fact]
    public void An_18_plus_delivery_needs_the_id_check_and_may_fail_at_the_door()
    {
        var delivery = DeliveryOf(ageCheckRequired: true);
        delivery.Assign(Guid.CreateVersion7(), Now);
        foreach (
            var step in new[]
            {
                ShipmentStatus.ArrivedAtPickup,
                ShipmentStatus.PickedUp,
                ShipmentStatus.ArrivedAtCustomer,
            }
        )
            Assert.True(delivery.Advance(step, false, Now).IsSuccess);
        Assert.Equal(
            ErrorKind.Validation,
            delivery.Advance(ShipmentStatus.Delivered, false, Now).Error?.Kind
        );
        Assert.Equal(ShipmentStatus.ArrivedAtCustomer, delivery.Status);
        Assert.True(delivery.Fail("ID check refused", Now).IsSuccess);
        Assert.Equal(ShipmentStatus.Failed, delivery.Status);
        Assert.Equal("ID check refused", delivery.FailureReason);
        Assert.False(delivery.IsActive);
    }

    [Fact]
    public void Unassign_before_pickup_makes_the_delivery_available_again()
    {
        var delivery = DeliveryOf(ageCheckRequired: false);
        delivery.Assign(Guid.CreateVersion7(), Now);
        delivery.Advance(ShipmentStatus.ArrivedAtPickup, false, Now);
        Assert.True(delivery.Unassign().IsSuccess);
        Assert.Equal(ShipmentStatus.Available, delivery.Status);
        Assert.Null(delivery.CourierId);
        // A new courier starts from the beginning.
        Assert.True(delivery.Assign(Guid.CreateVersion7(), Now).IsSuccess);
        Assert.Equal(
            ErrorKind.Conflict,
            delivery.Advance(ShipmentStatus.PickedUp, false, Now).Error?.Kind
        );
    }
}
