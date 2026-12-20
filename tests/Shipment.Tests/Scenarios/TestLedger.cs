using Shipment.Application.Billing;
using Shipment.Application.Http;
using Shipment.Domain.Billing;
using Shipment.Tests.Support;

namespace Shipment.Tests.Scenarios;

/// <summary>
/// The ledger of one order. The writes are the runner's reactions to the order's events, called without a user; an event
/// has an id of its own unless the test delivers the same one twice.
/// </summary>
internal sealed class TestLedger(TestShop shop, Guid orderId)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>The reaction to order-placed.</summary>
    public Task AuthorizeAsync(Guid? eventId = null) =>
        shop.Api.ReactAsync<AuthorizePayment.Handler>(h =>
            h.Handle(eventId ?? Guid.NewGuid(), orderId, Ct)
        );

    /// <summary>The reaction to order-picked.</summary>
    public Task SettleAsync(Guid? eventId = null) =>
        shop.Api.ReactAsync<SettleOrder.Handler>(h =>
            h.Handle(eventId ?? Guid.NewGuid(), orderId, Ct)
        );

    /// <summary>The reaction to order-cancelled or shipment-failed.</summary>
    public Task RefundAsync(string messageType, string reason, Guid? eventId = null) =>
        shop.Api.ReactAsync<RefundOrder.Handler>(h =>
            h.Handle(eventId ?? Guid.NewGuid(), messageType, orderId, reason, Ct)
        );

    /// <summary>The reaction to shipment-delivered.</summary>
    public Task SettleDeliveryAsync(TestShipment shipment, Guid? eventId = null) =>
        shop.Api.ReactAsync<SettleDelivery.Handler>(h =>
            h.Handle(eventId ?? Guid.NewGuid(), shipment.Id, Ct)
        );

    public async Task<List<EntryRow>> EntriesAsync() =>
        (await shop.Admin.ListAsync<EntryRow>($"{ApiRoutes.BillingEntries}?orderId={orderId}"))
            .OrderBy(e => e.Id)
            .ToList();

    public Task<OrderBillingRow> SummaryAsync() =>
        shop.Admin.ReadAsync<OrderBillingRow>(ApiRoutes.OrderBilling.With(orderId));
}

internal static class LedgerEntries
{
    extension(IEnumerable<EntryRow> entries)
    {
        /// <summary>The amount of every entry of the kind together.</summary>
        public long Amount(EntryKind kind) =>
            entries.Where(e => e.Kind == kind).Sum(e => e.AmountMinor);
    }
}
