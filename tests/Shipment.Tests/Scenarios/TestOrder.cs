using Shipment.Application.Dispatch;
using Shipment.Application.Http;
using Shipment.Application.Ordering;
using Shipment.Domain.Common;
using Shipment.Domain.Ordering;
using Shipment.Tests.Support;

namespace Shipment.Tests.Scenarios;

/// <summary>An order that a test moves on. It remembers the row version of the last write.</summary>
internal sealed class TestOrder(TestShop shop, Guid id, PlacedOrder placed)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public Guid Id => id;
    public string Code => placed.Code;
    public uint RowVersion { get; private set; } = placed.RowVersion;

    /// <summary>What billing wrote down about the order, and its reactions to the order's events.</summary>
    public TestLedger Ledger => new(shop, id);

    public Task<OrderRow> ReadAsync() => shop.Admin.ReadAsync<OrderRow>(ApiRoutes.Order.With(id));

    public async Task StartPickingAsync() =>
        RowVersion = await shop.Admin.PostAsync(
            ApiRoutes.OrderPickingStart.With(id),
            new VersionOf(RowVersion)
        );

    /// <summary>Starts and finishes picking with the packed quantity of every line, in the order of the lines.</summary>
    public async Task<OrderStatus> PackAsync(params int[] packed)
    {
        await StartPickingAsync();
        var finished = await shop.Admin.PostAsync<PickingFinished>(
            ApiRoutes.OrderPickingFinish.With(id),
            new FinishPicking.Request(Picks(packed), RowVersion)
        );
        RowVersion = finished.RowVersion;
        return finished.Status;
    }

    public async Task CancelAsync(string reason) =>
        RowVersion = await shop.Admin.PostAsync(
            ApiRoutes.OrderCancel.With(id),
            new CancelOrder.Request(reason, RowVersion)
        );

    /// <summary>The runner's reaction to order-picked; the shipment.</summary>
    public async Task<TestShipment> ShipAsync()
    {
        await shop.Api.ReactAsync<CreateShipment.Handler>(h => h.Handle(id, Ct));
        return new TestShipment(shop, Assert.Single(await ShipmentsAsync()));
    }

    public Task<List<ShipmentRow>> ShipmentsAsync() =>
        shop.Admin.ListAsync<ShipmentRow>($"{ApiRoutes.Shipments}?orderId={id}");

    /// <summary>The runner's reaction to the end of the shipment.</summary>
    public Task<Result> CompleteAsync(bool delivered, string? reason = null) =>
        shop.Api.RunnerAsync<CompleteOrder.Handler, Result>(h =>
            h.Handle(id, delivered, reason, Ct)
        );

    /// <summary>How many events of the type the order has in the outbox.</summary>
    public Task<long> EventsAsync(string type) => shop.Api.OutboxCountAsync(type, "orderId", id);

    public static List<LinePick> Picks(params int[] packed) =>
        packed
            .Select((quantity, i) => new LinePick(i + 1, quantity, TakeOffCatalog: false))
            .ToList();
}
