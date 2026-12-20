using Shipment.Application.Billing;
using Shipment.Application.Carriers;
using Shipment.Application.Catalog;
using Shipment.Application.Compliance;
using Shipment.Application.Crm;
using Shipment.Application.Dispatch;
using Shipment.Application.Ordering;
using Shipment.Application.Tracking;
using Shipment.Domain.Common;
using Shipment.Domain.Compliance;
using Shipment.Domain.Crm;
using Shipment.Domain.Dispatch;
using Shipment.Domain.Ordering;

namespace Shipment.Runner.Tests.Support;

/// <summary>
/// One order of a partner, a customer and a courier of its own. A test does what people do; what the runner does in
/// between it waits for.
/// </summary>
internal sealed class Trip
{
    private const decimal PointLatitude = 50.0513m;
    private const decimal PointLongitude = 19.9446m;

    private readonly RunnerFixture _runner;

    private Trip(RunnerFixture runner) => _runner = runner;

    public Guid OrderId { get; } = Guid.CreateVersion7();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>Two products of 10.00 for an address in the 8.99 fee band, with a tip of 10 %; 15 % commission.</summary>
    public static async Task<Trip> PlaceAsync(RunnerFixture runner)
    {
        var trip = new Trip(runner);
        var (partner, point, product) = (NewId(), NewId(), NewId());
        var (customer, address) = (NewId(), NewId());
        await runner.DoAsync<CreatePartner.Handler, uint>(h =>
            h.Handle(
                new(
                    partner,
                    $"R{Guid.NewGuid():N}"[..10].ToUpperInvariant(),
                    "Runner Grocer",
                    PartnerKind.Grocery,
                    1500
                ),
                Ct
            )
        );
        await runner.DoAsync<CreatePickupPoint.Handler, uint>(h =>
            h.Handle(
                new(
                    point,
                    partner,
                    "Kazimierz",
                    "ul. Miodowa 22",
                    "Kraków",
                    "31-055",
                    PointLatitude,
                    PointLongitude,
                    OpensMinute: 0,
                    ClosesMinute: 1440
                ),
                Ct
            )
        );
        await runner.DoAsync<CreateProduct.Handler, uint>(h =>
            h.Handle(
                new(product, partner, "BREAD", "Rye bread", "groceries", 1000, 600, SizeClass.S),
                Ct
            )
        );
        await runner.DoAsync<CreateCustomer.Handler, uint>(h =>
            h.Handle(
                new(customer, "Runner Customer", $"{customer:N}@example.com", "+48 600 100 200"),
                Ct
            )
        );
        await runner.DoAsync<CreateCustomerAddress.Handler, uint>(h =>
            h.Handle(
                new(
                    address,
                    customer,
                    "Home",
                    "ul. Długa 15",
                    "Kraków",
                    "31-147",
                    50.0706m,
                    19.9377m,
                    Notes: null,
                    IsDefault: true
                ),
                Ct
            )
        );
        await runner.DoAsync<PlaceOrder.Handler, PlacedOrder>(h =>
            h.Handle(new(trip.OrderId, customer, address, point, [new(product, 2)], 10), Ct)
        );
        return trip;
    }

    /// <summary>The store packs so many of the two.</summary>
    public async Task PackAsync(int quantity)
    {
        var order = await OrderAsync();
        var version = await _runner.DoAsync<StartPicking.Handler, uint>(h =>
            h.Handle(new(OrderId, order.RowVersion), Ct)
        );
        await _runner.DoAsync<FinishPicking.Handler, PickingFinished>(h =>
            h.Handle(new(OrderId, [new LinePick(1, quantity, false)], version), Ct)
        );
    }

    /// <summary>A courier on a bike, cleared and at the pickup point, takes the shipment.</summary>
    public async Task AssignCourierAsync()
    {
        var (courier, document) = (NewId(), NewId());
        var version = await _runner.DoAsync<CreateCourier.Handler, uint>(h =>
            h.Handle(
                new(
                    courier,
                    "Runner Rider",
                    "+48 700 100 200",
                    $"{courier:N}@couriers.example",
                    "bike"
                ),
                Ct
            )
        );
        await _runner.DoAsync<SetDocument.Handler, uint>(h =>
            h.Handle(
                new(
                    document,
                    courier,
                    DocumentKind.IdCard,
                    "ABC123456",
                    OperatorTime.Today(DateTimeOffset.UtcNow).AddYears(1)
                ),
                Ct
            )
        );
        // A person verifies a document (a CHECK holds it), and the runner acts for nobody: the admin did it before.
        await _runner.SqlAsync<object>(
            """
            UPDATE compliance.courier_documents
            SET verified_at = now(), verified_by = (SELECT id FROM identity.users WHERE username = 'admin')
            WHERE id = $1
            """,
            document
        );
        await _runner.DoAsync<StartShift.Handler, uint>(h => h.Handle(new(courier, version), Ct));
        await _runner.DoAsync<SetCourierPosition.Handler, uint>(h =>
            h.Handle(new(courier, PointLatitude, PointLongitude), Ct)
        );
        var shipment = await ShipmentAsync();
        await _runner.DoAsync<AssignCourier.Handler, uint>(h =>
            h.Handle(new(shipment.Id, courier, shipment.RowVersion), Ct)
        );
    }

    /// <summary>Every step of the courier up to the customer's hands.</summary>
    public async Task DeliverAsync()
    {
        var shipment = await ShipmentAsync();
        var version = shipment.RowVersion;
        ShipmentStatus[] steps =
        [
            ShipmentStatus.ArrivedAtPickup,
            ShipmentStatus.PickedUp,
            ShipmentStatus.ArrivedAtCustomer,
            ShipmentStatus.Delivered,
        ];
        foreach (var step in steps)
        {
            var read = version;
            version = await _runner.DoAsync<AdvanceShipment.Handler, uint>(h =>
                h.Handle(new(shipment.Id, step, read), Ct)
            );
        }
    }

    public async Task<OrderRow> OrderAsync() =>
        (await _runner.CallAsync<GetOrder.Handler, OrderRow?>(h => h.Handle(OrderId, Ct)))!;

    /// <summary>The order once the runner has moved it on to this status.</summary>
    public Task<OrderRow> OrderWhenAsync(OrderStatus status) =>
        RunnerFixture.EventuallyAsync(OrderAsync, o => o.Status == status, $"order {status}");

    public Task<IReadOnlyList<ShipmentRow>> ShipmentsAsync() =>
        _runner.CallAsync<ListShipments.Handler, IReadOnlyList<ShipmentRow>>(h =>
            h.Handle(new(OrderId: OrderId), Ct)
        );

    /// <summary>The order's shipment once the runner has created it.</summary>
    public async Task<ShipmentRow> ShipmentAsync() =>
        Assert.Single(
            await RunnerFixture.EventuallyAsync(ShipmentsAsync, s => s.Count > 0, "a shipment")
        );

    /// <summary>The shipment's route once the runner has stored it.</summary>
    public async Task<TrackingRow> RouteAsync()
    {
        var shipment = await ShipmentAsync();
        var route = await RunnerFixture.EventuallyAsync(
            () =>
                _runner.CallAsync<GetShipmentTracking.Handler, TrackingRow?>(h =>
                    h.Handle(shipment.Id, Ct)
                ),
            row => row is not null,
            "a route"
        );
        return route!;
    }

    /// <summary>The order's entries as "kind amount", sorted.</summary>
    public async Task<List<string>> LedgerAsync()
    {
        var entries = await _runner.CallAsync<ListLedgerEntries.Handler, IReadOnlyList<EntryRow>>(
            h => h.Handle(new(OrderId), Ct)
        );
        return entries
            .Select(e => $"{e.Kind} {e.AmountMinor}")
            .Order(StringComparer.Ordinal)
            .ToList();
    }

    /// <summary>The entries once the runner has booked so many.</summary>
    public Task<List<string>> LedgerOfAsync(int entries) =>
        RunnerFixture.EventuallyAsync(
            LedgerAsync,
            ledger => ledger.Count >= entries,
            $"{entries} ledger entries"
        );

    private static Guid NewId() => Guid.CreateVersion7();
}
