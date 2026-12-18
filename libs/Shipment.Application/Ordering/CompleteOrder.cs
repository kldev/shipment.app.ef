using Microsoft.EntityFrameworkCore;
using Shipment.Application.Common;
using Shipment.Domain.Common;
using Shipment.Persistence;

namespace Shipment.Application.Ordering;

/// <summary>
/// The runner's reaction to a shipment that ended (ADR 0007): delivered or failed with the courier's reason. A
/// repeated event is a no-op; an order that is not ready is a refusal the runner retries, then dead-letters.
/// </summary>
public static class CompleteOrder
{
    public sealed class Handler(IDbContextFactory<ShipmentDbContext> factory, TimeProvider time)
        : IHandler
    {
        private const string OrderName = "Order";

        public async Task<Result> Handle(
            Guid orderId,
            bool delivered,
            string? reason,
            CancellationToken ct = default
        )
        {
            await using var db = await factory.CreateDbContextAsync(ct);
            var order = await db.Orders.FindAsync([orderId], ct);
            if (order is null)
                return Error.NotFound("Order not found.");
            var changed = order.Complete(delivered, reason, time.GetUtcNow());
            if (changed.Error is { } refused)
                return refused;
            return changed.Value ? await db.SaveAsync(OrderName, ct) : Result.Success;
        }
    }
}
