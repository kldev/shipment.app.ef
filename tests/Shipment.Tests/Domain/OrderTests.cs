using Shipment.Domain.Common;
using Shipment.Domain.Ordering;

namespace Shipment.Tests.Domain;

/// <summary>An order: its tip and its picking. Without a database, through the public API of the domain only.</summary>
[Trait("verify", "domain")]
public sealed class OrderTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 1, 10, 0, 0, TimeSpan.Zero);

    private static Order OrderOf(long unitPriceMinor, int quantity, int tipPercent) =>
        new(
            Guid.CreateVersion7(),
            "ORD-1",
            new OrderDropoff(
                Guid.CreateVersion7(),
                "Ola",
                Guid.CreateVersion7(),
                "Home",
                "ul. Długa 15",
                "Kraków",
                "31-147",
                null,
                50.0706m,
                19.9377m
            ),
            new OrderPickup(
                Guid.CreateVersion7(),
                "Grocer",
                Guid.CreateVersion7(),
                "Kazimierz",
                "ul. Miodowa 22",
                50.0513m,
                19.9446m
            ),
            [
                (
                    new OrderProduct(
                        Guid.CreateVersion7(),
                        "SKU",
                        "Thing",
                        unitPriceMinor,
                        100,
                        SizeClass.S,
                        false
                    ),
                    quantity
                ),
            ],
            2300,
            899,
            tipPercent,
            Now
        );

    [Theory]
    [InlineData(899L, 1, 0, 0L)]
    [InlineData(400L, 5, 10, 200L)]
    [InlineData(899L, 1, 5, 45L)] // 44.95
    [InlineData(905L, 1, 10, 91L)] // 90.5 -> 91, half away from zero
    [InlineData(50L, 1, 5, 3L)] // 2.5 -> 3, half away from zero
    [InlineData(10L, 1, 5, 1L)] // 0.5 -> 1
    [InlineData(9L, 1, 5, 0L)] // 0.45 -> 0
    public void The_tip_is_a_rounded_percent_of_the_goods_as_ordered(
        long unitPriceMinor,
        int quantity,
        int tipPercent,
        long tipMinor
    )
    {
        var order = OrderOf(unitPriceMinor, quantity, tipPercent);
        Assert.Equal(tipMinor, order.TipMinor);
        Assert.Equal(unitPriceMinor * quantity, order.GoodsOrderedMinor);
        Assert.Equal(OrderStatus.Placed, order.Status);
    }

    [Fact]
    public void Picking_decides_every_line_once_and_nothing_packed_cancels()
    {
        var order = OrderOf(500, 3, 10);
        Assert.Equal(
            ErrorKind.Conflict,
            order.FinishPicking([new LinePick(1, 3, false)], Now).Error?.Kind
        );
        Assert.True(order.StartPicking(null, Now).IsSuccess);
        Assert.Equal(ErrorKind.Validation, order.FinishPicking([], Now).Error?.Kind);
        Assert.Equal(
            ErrorKind.Validation,
            order.FinishPicking([new LinePick(1, 4, false)], Now).Error?.Kind
        );
        Assert.Equal(
            ErrorKind.Validation,
            order.FinishPicking([new LinePick(1, -1, false)], Now).Error?.Kind
        );
        Assert.Equal(
            ErrorKind.Validation,
            order
                .FinishPicking([new LinePick(1, 1, false), new LinePick(1, 1, false)], Now)
                .Error?.Kind
        );
        Assert.Equal(
            ErrorKind.Validation,
            order.FinishPicking([new LinePick(2, 1, false)], Now).Error?.Kind
        );
        var finished = order.FinishPicking([new LinePick(1, 0, false)], Now);
        Assert.True(finished.IsSuccess);
        Assert.Equal(OrderStatus.Cancelled, finished.Value);
        Assert.Equal(Order.NothingAvailable, order.CancelReason);
    }

    [Fact]
    public void A_partial_pick_keeps_the_tip_as_chosen()
    {
        var order = OrderOf(500, 4, 10);
        order.StartPicking(null, Now);
        var finished = order.FinishPicking([new LinePick(1, 1, false)], Now);
        Assert.Equal(OrderStatus.Ready, finished.Value);
        Assert.Equal(500, order.GoodsPickedMinor);
        Assert.Equal(200, order.TipMinor);
    }
}
