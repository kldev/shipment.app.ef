using Shipment.Application.Common;
using Shipment.Domain.Dispatch;
using Shipment.Messaging.Contracts;
using Shipment.Persistence;

namespace Shipment.Application.Dispatch;

/// <summary>What every step of a shipment shares: the event it sends and the courier let go at its end.</summary>
internal static class ShipmentChanges
{
    public static async Task ReleaseCourierAsync(
        ShipmentDbContext db,
        Guid? courierId,
        CancellationToken ct
    )
    {
        if (courierId is { } id && await db.Couriers.FindAsync([id], ct) is { } courier)
            courier.Release();
    }

    public static ShipmentStatusChanged StatusChanged(Delivery shipment, string? reason = null) =>
        new(shipment.Id, shipment.OrderId, shipment.Code, Wire.Name(shipment.Status), reason);
}
