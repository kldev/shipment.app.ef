using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Shipment.Application.Common;
using Shipment.Domain.Billing;
using Shipment.Domain.Common;
using Shipment.Persistence;

namespace Shipment.Application.Billing;

/// <summary>
/// shipment-delivered: the partner's commission on the packed goods (the fee is the operator's), the courier's payout
/// - the vehicle's base plus per km of the route (straight-line distance without a route) - and the tip, all of it,
/// to the courier.
/// </summary>
public static class SettleDelivery
{
    public sealed class Handler(IDbContextFactory<ShipmentDbContext> factory, TimeProvider time)
        : IHandler
    {
        public async Task<Result> Handle(
            Guid eventId,
            Guid shipmentId,
            CancellationToken ct = default
        )
        {
            await using var lookup = await factory.CreateDbContextAsync(ct);
            var shipment = await lookup
                .Shipments.AsNoTracking()
                .FirstOrDefaultAsync(s => s.Id == shipmentId, ct);
            if (shipment is null)
                return Error.NotFound("Shipment not found.");
            return await Ledger.BookAsync(
                factory,
                time,
                eventId,
                "shipment-delivered",
                shipment.OrderId,
                async (db, order, entries, now) =>
                {
                    var partner = await db
                        .Partners.AsNoTracking()
                        .FirstOrDefaultAsync(p => p.Id == order.PartnerId, ct);
                    var rate = await db
                        .Couriers.Where(c => c.Id == shipment.CourierId)
                        .Join(db.PayoutRates, c => c.VehicleType, r => r.VehicleType, (_, r) => r)
                        .FirstOrDefaultAsync(ct);
                    var metres = await db
                        .Routes.Where(r => r.ShipmentId == shipmentId)
                        .Select(r => (long?)(r.ToPickupDistanceM + r.ToCustomerDistanceM))
                        .FirstOrDefaultAsync(ct)
                        ?? shipment.DistanceM;
                    var goods = order.GoodsPickedMinor ?? order.GoodsOrderedMinor;
                    var percent = (partner?.CommissionBps ?? 0) / 100m;
                    Book(
                        EntryKind.Commission,
                        partner?.CommissionFor(goods) ?? 0,
                        $"Commission {percent.ToString("0.##", CultureInfo.InvariantCulture)} % on the packed goods",
                        null,
                        goods
                    );
                    Book(
                        EntryKind.Payout,
                        rate?.PayoutFor(metres) ?? 0,
                        $"Payout: {rate?.VehicleType ?? "vehicle"}, {(metres / 1000m).ToString("0.0", CultureInfo.InvariantCulture)} km",
                        shipment.CourierId,
                        metres
                    );
                    if (order.TipMinor > 0)
                        Book(
                            EntryKind.Tip,
                            order.TipMinor,
                            "Tip from the customer",
                            shipment.CourierId,
                            null
                        );
                    return;

                    void Book(
                        EntryKind kind,
                        long amountMinor,
                        string description,
                        Guid? courierId,
                        long? basis
                    ) =>
                        Ledger.Book(
                            entries,
                            db,
                            Ledger
                                .Entry(eventId, kind, order, amountMinor, description, now)
                                .ForDelivery(shipmentId, courierId, basis)
                        );
                },
                ct
            );
        }
    }
}
