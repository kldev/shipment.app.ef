using System.Text.Json.Nodes;
using Shipment.Application.Http;
using Shipment.Application.Tracking;
using Shipment.Domain.Dispatch;
using Shipment.Domain.Tracking;
using Shipment.Tests.Scenarios;
using Shipment.Tests.Support;
using static System.Net.HttpStatusCode;

namespace Shipment.Tests.Tracking;

/// <summary>The stored route, the ETA that follows the courier, and the simulator that moves them (spec 005).</summary>
[Trait("verify", "tracking")]
[Collection(ApiCollection.Name)]
public sealed class LiveTrackingTests(ApiFixture api)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_router_is_asked_from_the_couriers_position_by_their_vehicle()
    {
        var (_, shipment, courier) = await AssignedAsync();

        var request = await api.RunnerAsync<GetRouteRequest.Handler, RouteRequest?>(h =>
            h.Handle(shipment.Id, Ct)
        );

        Assert.NotNull(request);
        Assert.Equal(courier.Id, request.CourierId);
        Assert.Equal("bike", request.Profile);
        Assert.Equal(50.0520m, request.CourierLatitude);
    }

    [Fact]
    public async Task Until_the_router_answers_there_is_nothing_to_track()
    {
        var (admin, shipment, _) = await AssignedAsync();

        Assert.Equal(
            NotFound,
            await admin.StatusAsync(ApiRoutes.ShipmentTracking.With(shipment.Id))
        );
        await admin.PutRefusedAsync(
            ApiRoutes.ShipmentSimulation.With(shipment.Id),
            new SetSimulation.Request(Simulated: true),
            NotFound,
            "No route yet"
        );
    }

    [Fact]
    public async Task The_eta_is_both_legs_and_the_promise_ten_minutes_more()
    {
        var (admin, shipment, courier) = await AssignedAsync();

        await shipment.RouteAsync(courier, toPickupM: 1000, toCustomerM: 2000, approximate: true);

        var tracking = await shipment.TrackingAsync();
        Assert.True(tracking.Approximate);
        Assert.Equal(1000, tracking.ToPickupDistanceM);
        Assert.Equal(NextStop.Pickup, tracking.NextStop);
        Assert.Equal(3000, tracking.RemainingM);
        Assert.Equal(600, tracking.RemainingS);
        Assert.Equal(
            TimeSpan.FromSeconds(600) + TimeSpan.FromMinutes(10),
            tracking.PromisedAt - tracking.AssignedAt
        );
        Assert.Equal(
            "LineString",
            JsonNode.Parse(tracking.ToCustomer)!["type"]!.GetValue<string>()
        );
        Assert.Contains(await admin.ListAsync<TrackingRow>(ApiRoutes.Tracking), t =>
            t.ShipmentId == shipment.Id
        );
    }

    [Fact]
    public async Task An_assignment_delivered_twice_stores_one_route()
    {
        var (_, shipment, courier) = await AssignedAsync();
        await shipment.RouteAsync(courier, toPickupM: 1000);

        await shipment.RouteAsync(courier, toPickupM: 5000);

        Assert.Equal(1000, (await shipment.TrackingAsync()).ToPickupDistanceM);
    }

    [Fact]
    public async Task Another_courier_replaces_the_route_and_the_simulator_starts_over()
    {
        var (admin, shipment, courier) = await AssignedAsync();
        await shipment.RouteAsync(courier);
        await SimulateAsync(admin, shipment, simulated: true);
        await PingAsync(shipment, travelledM: 400, 50.0516m, 19.9448m);
        var other = await TestCourier.ReadyAsync(admin);

        await shipment.RouteAsync(other, toPickupM: 1500);

        var tracking = await shipment.TrackingAsync();
        Assert.Equal(other.Id, tracking.CourierId);
        Assert.Equal(1500, tracking.ToPickupDistanceM);
        Assert.False(tracking.Simulated);
        Assert.False(tracking.Approximate);
    }

    [Fact]
    public async Task The_simulator_moves_the_courier_and_waits_at_the_end_of_the_leg()
    {
        var (admin, shipment, courier) = await AssignedAsync();
        await shipment.RouteAsync(courier, toPickupM: 1000, toCustomerM: 2000);
        Assert.True(await SimulateAsync(admin, shipment, simulated: true));
        Assert.True(await SimulateAsync(admin, shipment, simulated: true));
        var due = Assert.Single(await DueAsync(), s => s.ShipmentId == shipment.Id);
        Assert.Equal(RouteLeg.ToPickup, due.Leg);
        Assert.Equal(0, due.TravelledM);

        // Half of the way to the pickup point.
        await PingAsync(shipment, travelledM: 500, 50.0516m, 19.9448m);

        var tracking = await shipment.TrackingAsync();
        Assert.Equal(2500, tracking.RemainingM);
        Assert.Equal(500, tracking.RemainingS);
        Assert.Equal(50.0516m, tracking.Latitude);
        Assert.False(tracking.Late);
        var ping = Assert.Single(
            await admin.ListAsync<PingRow>(ApiRoutes.ShipmentPings.With(shipment.Id))
        );
        Assert.Equal(RouteLeg.ToPickup, ping.Leg);

        // At the end of the leg it waits for the status button: no longer due.
        await PingAsync(shipment, travelledM: 1000, 50.0513m, 19.9446m);
        Assert.DoesNotContain(await DueAsync(), s => s.ShipmentId == shipment.Id);
        Assert.False(await SimulateAsync(admin, shipment, simulated: false));
        Assert.False((await shipment.TrackingAsync()).Simulated);
    }

    [Fact]
    public async Task A_shipment_on_its_way_is_listed_behind_any_number_of_delivered_ones()
    {
        var (admin, shipment, courier) = await AssignedAsync();
        await shipment.RouteAsync(courier);
        await using var old = await DeliveredCopiesAsync(shipment.Id, count: 210);

        var moving = await admin.ListAsync<TrackingRow>($"{ApiRoutes.Tracking}?onTheWay=true");

        Assert.Contains(moving, t => t.ShipmentId == shipment.Id);
        Assert.DoesNotContain(moving, t => t.Status == ShipmentStatus.Delivered);
    }

    /// <summary>A shipment with a bike courier assigned, no route yet.</summary>
    private async Task<(
        HttpClient Admin,
        TestShipment Shipment,
        TestCourier Courier
    )> AssignedAsync()
    {
        var shop = await TestShop.OpenAsync(api);
        var shipment = await shop.ShipmentAsync();
        var courier = await TestCourier.ReadyAsync(
            shop.Admin,
            latitude: 50.0520m,
            longitude: 19.9450m
        );
        await shipment.AssignAsync(courier);
        return (shop.Admin, shipment, courier);
    }

    /// <summary>The simulator on or off; the answer is its state.</summary>
    private static Task<bool> SimulateAsync(
        HttpClient admin,
        TestShipment shipment,
        bool simulated
    ) =>
        admin.PutAsync<bool>(
            ApiRoutes.ShipmentSimulation.With(shipment.Id),
            new SetSimulation.Request(simulated)
        );

    private Task PingAsync(
        TestShipment shipment,
        int travelledM,
        decimal latitude,
        decimal longitude
    ) =>
        api.ReactAsync<RecordPing.Handler>(h =>
            h.Handle(shipment.Id, RouteLeg.ToPickup, travelledM, latitude, longitude, Ct)
        );

    private Task<IReadOnlyList<SimulationStep>> DueAsync() =>
        api.RunnerAsync<ListSimulationSteps.Handler, IReadOnlyList<SimulationStep>>(h =>
            h.Handle(Ct)
        );

    /// <summary>Copies of the shipment with its order and route, delivered a year ago; removed when disposed.</summary>
    private async Task<IAsyncDisposable> DeliveredCopiesAsync(Guid shipmentId, int count)
    {
        await api.ExecuteAsync(
            $"""
            CREATE TABLE public.old_trips AS
                SELECT n, gen_random_uuid() AS order_id, gen_random_uuid() AS shipment_id
                FROM generate_series(1, {count}) AS n;
            INSERT INTO ordering.orders
                SELECT (jsonb_populate_record(o, jsonb_build_object('id', t.order_id, 'code', 'OLD-' || t.n))).*
                FROM public.old_trips AS t, ordering.orders AS o
                WHERE o.id = (SELECT order_id FROM dispatch.shipments WHERE id = '{shipmentId}');
            INSERT INTO dispatch.shipments
                SELECT (jsonb_populate_record(s, jsonb_build_object('id', t.shipment_id, 'order_id', t.order_id,
                    'code', 'OLD-' || t.n, 'status', 'delivered', 'delivered_at', now(),
                    'created_at', now() - interval '1 year'))).*
                FROM public.old_trips AS t, dispatch.shipments AS s WHERE s.id = '{shipmentId}';
            INSERT INTO tracking.routes
                SELECT (jsonb_populate_record(r, jsonb_build_object('shipment_id', t.shipment_id))).*
                FROM public.old_trips AS t, tracking.routes AS r WHERE r.shipment_id = '{shipmentId}';
            """
        );
        return new Cleanup(
            api,
            """
            DELETE FROM tracking.routes WHERE shipment_id IN (SELECT shipment_id FROM public.old_trips);
            DELETE FROM dispatch.shipments WHERE id IN (SELECT shipment_id FROM public.old_trips);
            DELETE FROM ordering.orders WHERE id IN (SELECT order_id FROM public.old_trips);
            DROP TABLE public.old_trips;
            """
        );
    }
}
