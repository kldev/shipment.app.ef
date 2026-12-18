using Shipment.Domain.Ordering;

namespace Shipment.Application.Ordering;

/// <summary>What the store's screens mean by "waiting" and "ended", in one place.</summary>
internal static class OrderQueries
{
    extension(IQueryable<Order> orders)
    {
        /// <summary>The picking queue: placed, or being packed now.</summary>
        public IQueryable<Order> WaitingForStore() =>
            orders.Where(o => o.Status == OrderStatus.Placed || o.Status == OrderStatus.Picking);

        /// <summary>The picking history: the store started, then packed the order or had nothing of it.</summary>
        public IQueryable<Order> PickingEnded() =>
            orders.Where(o => o.PickingStartedAt != null && (o.ReadyAt ?? o.CancelledAt) != null);
    }
}
