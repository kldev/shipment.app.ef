using Shipment.Application.Billing;
using Shipment.Application.Http;
using Shipment.Domain.Billing;
using Shipment.Tests.Scenarios;
using Shipment.Tests.Support;
using static System.Net.HttpStatusCode;

namespace Shipment.Tests.Billing;

/// <summary>
/// What the customer pays: the authorization, the capture of what was packed and the refund of the rest (spec 006).
/// </summary>
[Trait("verify", "billing")]
[Collection(ApiCollection.Name)]
public sealed class OrderPaymentTests(ApiFixture api)
{
    private const long Fee = TestShop.Fee;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Packed_goods_are_captured_and_exactly_the_missing_quantities_refunded()
    {
        var shop = await TestShop.OpenAsync(api);
        var bread = await shop.SellsAsync("BREAD", priceMinor: 500);
        var milk = await shop.SellsAsync("MILK", priceMinor: 300);
        var wine = await shop.SellsAsync("WINE", priceMinor: 4000);
        var order = await shop.PlaceAsync((bread, 3), (milk, 2), (wine, 1));
        await order.PackAsync(1, 2, 0);

        await order.Ledger.AuthorizeAsync();
        await order.Ledger.SettleAsync();

        var entries = await order.Ledger.EntriesAsync();
        Assert.Equal(3 * 500 + 2 * 300 + 4000 + Fee, entries.Amount(EntryKind.Authorization));
        Assert.Equal(500 + 2 * 300, entries.Amount(EntryKind.CaptureGoods));
        Assert.Equal(Fee, entries.Amount(EntryKind.CaptureFee));
        Assert.Equal(
            [(1, bread, 2, 2 * 500L), (3, wine, 1, 4000L)],
            entries
                .Where(e => e.Kind == EntryKind.Refund)
                .Select(e =>
                    (e.LineNo!.Value, e.ProductId!.Value, e.Quantity!.Value, e.AmountMinor)
                )
        );
        var refunds = await shop.Admin.ListAsync<EntryRow>(
            $"{ApiRoutes.BillingEntries}?orderId={order.Id}&kind=refund"
        );
        Assert.Equal(2, refunds.Count);
        // Authorized = captured + refunded; the customer pays the packed goods and the fee.
        var summary = await order.Ledger.SummaryAsync();
        Assert.Equal(500 + 2 * 300 + Fee, summary.PaidMinor);
        Assert.Equal(2 * 500 + 4000, summary.RefundedMinor);
        Assert.Null(summary.MarginMinor);
    }

    [Fact]
    public async Task An_order_without_entries_has_no_billing()
    {
        var shop = await TestShop.OpenAsync(api);
        var order = await shop.PlaceAsync((await shop.SellsAsync("BREAD"), 1));

        Assert.Equal(NotFound, await shop.Admin.StatusAsync(ApiRoutes.OrderBilling.With(order.Id)));
    }

    [Fact]
    public async Task A_cancelled_order_is_refunded_in_full_with_its_tip()
    {
        var shop = await TestShop.OpenAsync(api);
        var bread = await shop.SellsAsync("BREAD", priceMinor: 500);
        var order = await shop.PlaceAsync(shop.Order((bread, 3)) with { TipPercent = 10 });
        await order.CancelAsync("Changed my mind");

        await order.Ledger.AuthorizeAsync();
        await order.Ledger.RefundAsync("order-cancelled", "Changed my mind");

        var entries = await order.Ledger.EntriesAsync();
        Assert.Equal(3 * 500 + Fee + 150, entries.Amount(EntryKind.Authorization));
        Assert.Equal(3 * 500 + Fee + 150, entries.Amount(EntryKind.Refund));
        Assert.Equal(0, (await order.Ledger.SummaryAsync()).PaidMinor);
    }

    [Fact]
    public async Task A_failed_delivery_gives_the_captures_back_too()
    {
        var shop = await TestShop.OpenAsync(api);
        var bread = await shop.SellsAsync("BREAD", priceMinor: 500);
        var wine = await shop.SellsAsync("WINE", priceMinor: 4000);
        var order = await shop.PlaceAsync((bread, 1), (wine, 1));
        await order.PackAsync(1, 0);
        await order.Ledger.AuthorizeAsync();
        await order.Ledger.SettleAsync();

        await order.Ledger.RefundAsync("shipment-failed", "Customer absent");

        var summary = await order.Ledger.SummaryAsync();
        Assert.Equal(0, summary.PaidMinor);
        Assert.Equal(500 + 4000 + Fee, summary.RefundedMinor);
    }

    [Fact]
    public async Task An_event_delivered_again_or_under_another_id_books_nothing_new()
    {
        var shop = await TestShop.OpenAsync(api);
        var bread = await shop.SellsAsync("BREAD");
        var (placed, picked, cancelled) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        var packed = await shop.PlaceAsync((bread, 2));
        await packed.PackAsync(1);
        var dropped = await shop.PlaceAsync((bread, 1));
        await dropped.CancelAsync("Changed my mind");
        await dropped.Ledger.AuthorizeAsync();

        foreach (
            var (first, second, third) in new[]
            {
                (placed, picked, cancelled),
                (placed, picked, cancelled),
                (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid()),
            }
        )
        {
            await packed.Ledger.AuthorizeAsync(first);
            await packed.Ledger.SettleAsync(second);
            await dropped.Ledger.RefundAsync("order-cancelled", "Changed my mind", third);
        }

        Assert.Equal(
            [
                EntryKind.Authorization,
                EntryKind.CaptureGoods,
                EntryKind.CaptureFee,
                EntryKind.Refund,
            ],
            (await packed.Ledger.EntriesAsync()).Select(e => e.Kind).Order()
        );
        Assert.Equal(
            [EntryKind.Authorization, EntryKind.Refund],
            (await dropped.Ledger.EntriesAsync()).Select(e => e.Kind).Order()
        );
    }

    [Fact]
    public async Task One_event_delivered_twice_at_once_authorizes_once()
    {
        var shop = await TestShop.OpenAsync(api);
        var order = await shop.PlaceAsync((await shop.SellsAsync("BREAD", priceMinor: 500), 1));
        var eventId = Guid.NewGuid();

        await api.ReactTwiceAtOnceAsync<AuthorizePayment.Handler>(h =>
            h.Handle(eventId, order.Id, Ct)
        );

        var entry = Assert.Single(await order.Ledger.EntriesAsync());
        Assert.Equal(EntryKind.Authorization, entry.Kind);
        Assert.Equal(500 + Fee, entry.AmountMinor);
    }

    [Fact]
    public async Task Two_order_picked_events_at_once_capture_once()
    {
        var shop = await TestShop.OpenAsync(api);
        var order = await shop.PlaceAsync((await shop.SellsAsync("BREAD"), 2));
        await order.PackAsync(1);
        await order.Ledger.AuthorizeAsync();

        await api.ReactTwiceAtOnceAsync<SettleOrder.Handler>(h =>
            h.Handle(Guid.NewGuid(), order.Id, Ct)
        );

        var entries = await order.Ledger.EntriesAsync();
        Assert.Single(entries, e => e.Kind == EntryKind.CaptureGoods);
        Assert.Single(entries, e => e.Kind == EntryKind.CaptureFee);
        Assert.Single(entries, e => e.Kind == EntryKind.Refund);
    }
}
