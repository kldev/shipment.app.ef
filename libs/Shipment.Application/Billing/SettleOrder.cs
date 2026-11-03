using Microsoft.EntityFrameworkCore;
using Shipment.Application.Common;
using Shipment.Domain.Billing;
using Shipment.Domain.Common;
using Shipment.Persistence;

namespace Shipment.Application.Billing;

/// <summary>
/// order-picked: the customer pays for what was packed - captures of the goods, the fee and the tip (missing items
/// do not lower it) - and every missing line is refunded (unit price x missing).
/// </summary>
public static class SettleOrder
{
    public sealed class Handler(IDbContextFactory<ShipmentDbContext> factory, TimeProvider time)
        : IHandler
    {
        public Task<Result> Handle(Guid eventId, Guid orderId, CancellationToken ct = default) =>
            Ledger.BookAsync(
                factory,
                time,
                eventId,
                "order-picked",
                orderId,
                async (db, order, entries, now) =>
                {
                    // Should order-placed have been lost, the authorization comes first all the same.
                    Ledger.Book(entries, db, Ledger.Authorization(eventId, order, now));
                    Ledger.Book(
                        entries,
                        db,
                        Ledger.Entry(
                            eventId,
                            EntryKind.CaptureGoods,
                            order,
                            order.GoodsPickedMinor ?? 0,
                            "Packed goods charged",
                            now
                        )
                    );
                    Ledger.Book(
                        entries,
                        db,
                        Ledger.Entry(
                            eventId,
                            EntryKind.CaptureFee,
                            order,
                            order.DeliveryFeeMinor,
                            "Delivery fee charged",
                            now
                        )
                    );
                    if (order.TipMinor > 0)
                        Ledger.Book(
                            entries,
                            db,
                            Ledger.Entry(
                                eventId,
                                EntryKind.CaptureTip,
                                order,
                                order.TipMinor,
                                "Tip for the courier charged",
                                now
                            )
                        );
                    var missing = await db
                        .OrderLines.Where(l =>
                            l.OrderId == order.Id && l.PickedQuantity < l.Quantity
                        )
                        .OrderBy(l => l.LineNo)
                        .ToListAsync(ct);
                    foreach (var line in missing)
                    {
                        var quantity = line.Quantity - line.PickedQuantity!.Value;
                        Ledger.Book(
                            entries,
                            db,
                            Ledger
                                .Entry(
                                    eventId,
                                    EntryKind.Refund,
                                    order,
                                    line.UnitPriceMinor * quantity,
                                    $"Missing: {quantity} x {line.Name}",
                                    now
                                )
                                .ForLine(line.LineNo, line.ProductId, quantity)
                        );
                    }
                },
                ct
            );
    }
}
