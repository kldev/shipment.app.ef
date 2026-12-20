using Shipment.Domain.Dispatch;

namespace Shipment.Domain.Tracking;

public enum RouteLeg
{
    ToPickup,
    ToCustomer,
}

/// <summary>A leg as the router gave it: a GeoJSON LineString, metres and seconds.</summary>
public sealed record LegData(string GeoJson, int DistanceM, int DurationS);

/// <summary>The part of both legs that is still ahead.</summary>
public sealed record RemainingRoute(int DistanceM, int DurationS);

/// <summary>
/// Where the courier goes (tracking.routes): two legs - courier to the pickup point, pickup point to the customer - as
/// GeoJSON with the router's distance and duration; approximate = straight lines when the router did not answer.
/// promised_at is set with the route: assigned + both legs + 10 minutes. The simulator's place lives here too.
/// </summary>
public sealed class Route
{
    public static readonly TimeSpan PromiseMargin = TimeSpan.FromMinutes(10);

    private Route() { }

    public Route(Guid shipmentId) => ShipmentId = shipmentId;

    public Guid ShipmentId { get; private set; }

    public Guid CourierId { get; private set; }

    /// <summary>The router's profile: bike, or car for cars and vans.</summary>
    public string Profile { get; private set; } = "";

    public bool Approximate { get; private set; }

    public string ToPickup { get; private set; } = "";

    public int ToPickupDistanceM { get; private set; }

    public int ToPickupDurationS { get; private set; }

    public string ToCustomer { get; private set; } = "";

    public int ToCustomerDistanceM { get; private set; }

    public int ToCustomerDurationS { get; private set; }

    public DateTimeOffset ComputedAt { get; private set; }

    public DateTimeOffset PromisedAt { get; private set; }

    public bool Simulated { get; private set; }

    public RouteLeg? SimLeg { get; private set; }

    public int SimTravelledM { get; private set; }

    public DateTimeOffset ModifiedAt { get; private set; }

    /// <summary>A new route for a courier - the simulator starts over.</summary>
    public void Set(
        Guid courierId,
        string profile,
        bool approximate,
        LegData toPickup,
        LegData toCustomer,
        DateTimeOffset assignedAt,
        DateTimeOffset now
    )
    {
        CourierId = courierId;
        Profile = profile;
        Approximate = approximate;
        (ToPickup, ToPickupDistanceM, ToPickupDurationS) = (
            toPickup.GeoJson,
            toPickup.DistanceM,
            toPickup.DurationS
        );
        (ToCustomer, ToCustomerDistanceM, ToCustomerDurationS) = (
            toCustomer.GeoJson,
            toCustomer.DistanceM,
            toCustomer.DurationS
        );
        ComputedAt = now;
        PromisedAt =
            assignedAt
            + TimeSpan.FromSeconds(toPickup.DurationS + toCustomer.DurationS)
            + PromiseMargin;
        Simulated = false;
        SimLeg = null;
        SimTravelledM = 0;
        ModifiedAt = now;
    }

    public bool SetSimulated(bool simulated, DateTimeOffset now)
    {
        if (Simulated == simulated)
            return false;
        Simulated = simulated;
        ModifiedAt = now;
        return true;
    }

    public void Progress(RouteLeg leg, int travelledM, DateTimeOffset now)
    {
        SimLeg = leg;
        SimTravelledM = Math.Max(travelledM, 0);
        ModifiedAt = now;
    }

    /// <summary>What the courier still has to drive at the shipment's step; nothing once at the customer's door.</summary>
    public RemainingRoute Remaining(Delivery shipment)
    {
        var toPickup =
            shipment.Status == ShipmentStatus.CourierAssigned
                ? Left(RouteLeg.ToPickup, ToPickupDistanceM)
                : 0;
        var toCustomer = shipment.Status switch
        {
            ShipmentStatus.CourierAssigned or ShipmentStatus.ArrivedAtPickup => ToCustomerDistanceM,
            ShipmentStatus.PickedUp => Left(RouteLeg.ToCustomer, ToCustomerDistanceM),
            _ => 0,
        };
        return new RemainingRoute(
            toPickup + toCustomer,
            Seconds(toPickup, ToPickupDistanceM, ToPickupDurationS)
                + Seconds(toCustomer, ToCustomerDistanceM, ToCustomerDurationS)
        );
    }

    /// <summary>When it arrives: what is left from now on, the real time once delivered, never when it failed.</summary>
    public DateTimeOffset? EtaAt(Delivery shipment, DateTimeOffset now) =>
        shipment.Status switch
        {
            ShipmentStatus.Delivered => shipment.DeliveredAt,
            ShipmentStatus.Failed => null,
            _ => now.AddSeconds(Remaining(shipment).DurationS),
        };

    private int Left(RouteLeg leg, int distanceM) =>
        Math.Max(distanceM - (SimLeg == leg ? SimTravelledM : 0), 0);

    /// <summary>The router's time for the part of a leg still ahead (left / leg length).</summary>
    private static int Seconds(int leftM, int legM, int legS) =>
        legM == 0 ? 0 : (int)Math.Round((decimal)leftM / legM * legS);
}
