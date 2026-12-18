using Microsoft.EntityFrameworkCore;
using Shipment.Application.Common;
using Shipment.Domain.Common;
using Shipment.Persistence;

namespace Shipment.Application.Billing;

/// <summary>order-placed: the customer's payment authorized for the total - goods as ordered, fee and tip.</summary>
public static class AuthorizePayment
{
    public sealed class Handler(IDbContextFactory<ShipmentDbContext> factory, TimeProvider time)
        : IHandler
    {
        public Task<Result> Handle(Guid eventId, Guid orderId, CancellationToken ct = default) =>
            Ledger.BookAsync(
                factory,
                time,
                eventId,
                "order-placed",
                orderId,
                (db, order, entries, now) =>
                {
                    Ledger.Book(entries, db, Ledger.Authorization(eventId, order, now));
                    return Task.CompletedTask;
                },
                ct
            );
    }
}
