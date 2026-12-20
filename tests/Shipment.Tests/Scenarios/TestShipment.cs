using Shipment.Application.Dispatch;
using Shipment.Application.Http;
using Shipment.Application.Tracking;
using Shipment.Domain.Dispatch;
using Shipment.Domain.Tracking;
using Shipment.Tests.Support;

namespace Shipment.Tests.Scenarios;

/// <summary>A shipment that a test moves on. It remembers the row version of the last write.</summary>
internal sealed class TestShipment(TestShop shop, ShipmentRow created)
{
    private const string Line =
        """{"type":"LineString","coordinates":[[19.9446,50.0513],[19.9400,50.0600],[19.9377,50.0706]]}""";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>The shipment as the runner created it.</summary>
    public ShipmentRow Created => created;
    public Guid Id => created.Id;
    public uint RowVersion { get; private set; } = created.RowVersion;

    public Task<ShipmentRow> ReadAsync() =>
        shop.Admin.ReadAsync<ShipmentRow>(ApiRoutes.Shipment.With(Id));

    /// <summary>The couriers proposed for it, the best first.</summary>
    public async Task<List<Guid>> ProposedCouriersAsync() =>
        (await shop.Admin.ListAsync<ProposalRow>(ApiRoutes.ShipmentProposals.With(Id)))
            .Select(p => p.CourierId)
            .ToList();

    public async Task AssignAsync(TestCourier courier) =>
        RowVersion = await shop.Admin.PostAsync(
            ApiRoutes.ShipmentAssign.With(Id),
            new AssignCourier.Request(courier.Id, RowVersion)
        );

    public async Task UnassignAsync() =>
        RowVersion = await shop.Admin.PostAsync(
            ApiRoutes.ShipmentUnassign.With(Id),
            new VersionOf(RowVersion)
        );

    /// <summary>The courier's steps, one after another.</summary>
    public async Task AdvanceAsync(params ShipmentStatus[] steps)
    {
        foreach (var step in steps)
            await AdvanceAsync(step, ageChecked: false);
    }

    /// <summary>Every step from the assignment to the customer's door, then delivered with the ID checked.</summary>
    public async Task DeliverAsync()
    {
        await AdvanceAsync(
            ShipmentStatus.ArrivedAtPickup,
            ShipmentStatus.PickedUp,
            ShipmentStatus.ArrivedAtCustomer
        );
        await AdvanceAsync(ShipmentStatus.Delivered, ageChecked: true);
    }

    public async Task FailAsync(string reason) =>
        RowVersion = await shop.Admin.PostAsync(
            ApiRoutes.ShipmentFail.With(Id),
            new FailShipment.Request(reason, RowVersion)
        );

    /// <summary>
    /// What the runner stores on courier-assigned once the router has answered: 200 s to the pickup point and 400 s to the
    /// customer.
    /// </summary>
    public Task RouteAsync(
        TestCourier courier,
        int toPickupM = 1000,
        int toCustomerM = 2000,
        bool approximate = false
    ) =>
        shop.Api.ReactAsync<SetRoute.Handler>(h =>
            h.Handle(
                new SetRoute.Command(
                    Id,
                    courier.Id,
                    courier.Vehicle == "bike" ? "bike" : "car",
                    approximate,
                    new LegData(Line, toPickupM, 200),
                    new LegData(Line, toCustomerM, 400)
                ),
                Ct
            )
        );

    public Task<TrackingRow> TrackingAsync() =>
        shop.Admin.ReadAsync<TrackingRow>(ApiRoutes.ShipmentTracking.With(Id));

    /// <summary>How many events of the type the shipment has in the outbox.</summary>
    public Task<long> EventsAsync(string type) => shop.Api.OutboxCountAsync(type, "shipmentId", Id);

    private async Task AdvanceAsync(ShipmentStatus step, bool ageChecked) =>
        RowVersion = await shop.Admin.PostAsync(
            ApiRoutes.ShipmentAdvance.With(Id),
            new AdvanceShipment.Request(step, RowVersion, ageChecked)
        );
}
