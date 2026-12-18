using Microsoft.EntityFrameworkCore;
using Shipment.Application.Common;
using Shipment.Domain.Billing;
using Shipment.Domain.Common;
using Shipment.Persistence;

namespace Shipment.Application.Billing;

/// <summary>
/// order-cancelled or a failed delivery: everything back - what was captured (packed goods, fee and tip) or, before
/// any capture, what was authorized. One full refund per order.
/// </summary>
public static class RefundOrder
{
    public sealed class Handler(IDbContextFactory<ShipmentDbContext> factory, TimeProvider time)
        : IHandler
    {
        public Task<Result> Handle(
            Guid eventId,
            string messageType,
            Guid orderId,
            string? reason,
            CancellationToken ct = default
        ) =>
            Ledger.BookAsync(
                factory,
                time,
                eventId,
                messageType,
                orderId,
                (db, order, entries, now) =>
                {
                    var captured = entries.Where(e => Ledger.Captures.Contains(e.Kind)).ToList();
                    var authorized = entries.Where(e => e.Kind == EntryKind.Authorization).ToList();
                    var amount =
                        captured.Count > 0 ? captured.Sum(e => e.AmountMinor)
                        : authorized.Count > 0 ? authorized.Sum(e => e.AmountMinor)
                        : order.GoodsOrderedMinor + order.DeliveryFeeMinor + order.TipMinor;
                    Ledger.Book(
                        entries,
                        db,
                        Ledger.Entry(
                            eventId,
                            EntryKind.Refund,
                            order,
                            amount,
                            $"Refunded in full: {Text.Clean(reason) ?? "order ended"}",
                            now
                        )
                    );
                    return Task.CompletedTask;
                },
                ct
            );
    }
}
