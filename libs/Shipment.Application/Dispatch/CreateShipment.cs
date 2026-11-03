using Microsoft.EntityFrameworkCore;
using Shipment.Application.Common;
using Shipment.Application.Ordering;
using Shipment.Domain.Common;
using Shipment.Domain.Dispatch;
using Shipment.Domain.Ordering;
using Shipment.Persistence;

namespace Shipment.Application.Dispatch;

/// <summary>
/// The runner's reaction to order-picked (ADR 0007): a shipment for what the store packed, with the smallest vehicle
/// type whose limits carry it (the biggest when none does - a person sees it). One per order: a repeated event
/// does nothing; an order that is no longer ready gets none.
/// </summary>
public static class CreateShipment
{
    public sealed class Handler(IDbContextFactory<ShipmentDbContext> factory, TimeProvider time)
        : IHandler
    {
        private const string ShipmentName = "Shipment";

        public async Task<Result> Handle(Guid orderId, CancellationToken ct = default)
        {
            await using var db = await factory.CreateDbContextAsync(ct);
            if (await db.Shipments.AnyAsync(s => s.OrderId == orderId, ct))
                return Result.Success;
            var order = await db
                .Orders.AsNoTracking()
                .Include(o => o.Lines)
                .FirstOrDefaultAsync(o => o.Id == orderId, ct);
            if (order is null)
                return Error.NotFound("Order not found.");
            if (order.Status != OrderStatus.Ready)
                return Result.Success;

            var freight = order.ToRow(time.GetUtcNow());
            var largest = freight.LargestSizeClass ?? SizeClass.S;
            var vehicles = await db
                .VehicleTypes.AsNoTracking()
                .OrderBy(v => v.SortOrder)
                .ToListAsync(ct);
            var vehicle = vehicles.FirstOrDefault(v =>
                v.Carries(freight.WeightG, largest, freight.DistanceM)
            ) ?? vehicles[^1];

            db.Shipments.Add(
                new Delivery(
                    Guid.CreateVersion7(),
                    await db.NextShipmentCodeAsync(ct),
                    new DeliveryTrip(
                        order.Id,
                        order.Code,
                        order.CustomerId,
                        order.CustomerName,
                        order.PartnerName,
                        order.PickupPointId,
                        order.PickupPointName,
                        order.PickupAddressLine,
                        order.PickupLatitude,
                        order.PickupLongitude,
                        order.AddressLabel,
                        order.AddressLine,
                        order.AddressCity,
                        order.AddressNotes,
                        order.AddressLatitude,
                        order.AddressLongitude,
                        order.DistanceM,
                        freight.ItemCount,
                        freight.WeightG,
                        largest,
                        freight.AgeRestricted
                    ),
                    vehicle.Code
                )
            );
            var saved = await db.SaveAsync(ShipmentName, ct);
            // Another runner created it at the same moment (unique order id): done all the same.
            return saved.Error is { Kind: ErrorKind.Conflict } ? Result.Success : saved;
        }
    }
}
