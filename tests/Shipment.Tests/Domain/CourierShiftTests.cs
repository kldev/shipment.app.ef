using Shipment.Domain.Carriers;
using Shipment.Domain.Common;

namespace Shipment.Tests.Domain;

/// <summary>A courier's shift, and what a busy one may not change. Without a database, through the public API of the domain only.</summary>
[Trait("verify", "domain")]
public sealed class CourierShiftTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 1, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void A_busy_courier_cannot_end_the_shift_and_cannot_be_taken_twice()
    {
        var courier = new Courier(
            Guid.CreateVersion7(),
            new CourierData("Kuba Rider", "+48 700 100 200", "kuba@couriers.example", "bike", null)
        );
        Assert.Equal(ShiftStatus.Offline, courier.ShiftStatus);
        Assert.True(courier.StartShift(Now));
        Assert.False(courier.StartShift(Now));
        Assert.True(courier.TakeForShipment().IsSuccess);
        Assert.Equal(ShiftStatus.Busy, courier.ShiftStatus);
        Assert.Equal(ErrorKind.Conflict, courier.TakeForShipment().Error?.Kind);
        Assert.Equal(ErrorKind.Conflict, courier.EndShift().Error?.Kind);
        Assert.Equal(
            ErrorKind.Conflict,
            courier
                .Update(
                    new CourierData(
                        "Kuba Rider",
                        "+48 700 100 200",
                        "kuba@couriers.example",
                        "car",
                        "KR1234"
                    )
                )
                .Error?.Kind
        );
        courier.Release();
        Assert.Equal(ShiftStatus.Available, courier.ShiftStatus);
        var ended = courier.EndShift();
        Assert.True(ended.IsSuccess);
        Assert.True(ended.Value);
        Assert.Equal(ShiftStatus.Offline, courier.ShiftStatus);
        // Offline already: a no-op.
        var again = courier.EndShift();
        Assert.True(again.IsSuccess);
        Assert.False(again.Value);
    }

    [Fact]
    public void An_offline_courier_cannot_be_taken_for_a_shipment()
    {
        var courier = new Courier(
            Guid.CreateVersion7(),
            new CourierData("Kuba Rider", "+48 700 100 200", "kuba@couriers.example", "bike", null)
        );
        Assert.Equal(ErrorKind.Conflict, courier.TakeForShipment().Error?.Kind);
        Assert.Equal(ShiftStatus.Offline, courier.ShiftStatus);
    }

    [Fact]
    public void An_unchanged_courier_is_a_no_op()
    {
        var courier = new Courier(
            Guid.CreateVersion7(),
            new CourierData("Kuba Rider", "+48 700 100 200", "kuba@couriers.example", "bike", null)
        );
        // (A van without a plate is the service's validation - CarriersGapTests.)
        // The same values: no change.
        var same = courier.Update(
            new CourierData("Kuba Rider", "+48 700 100 200", "kuba@couriers.example", "bike", null)
        );
        Assert.True(same.IsSuccess);
        Assert.False(same.Value);
    }
}
