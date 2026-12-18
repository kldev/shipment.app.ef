using Microsoft.EntityFrameworkCore;
using Shipment.Domain.Billing;
using Shipment.Domain.Common;
using Shipment.Persistence;

namespace Shipment.Application.Billing;

/// <summary>The append-only ledger: how a reaction books its entries once, and the entries of a period.</summary>
internal static class Ledger
{
    public static readonly EntryKind[] Captures =
    [
        EntryKind.CaptureGoods,
        EntryKind.CaptureFee,
        EntryKind.CaptureTip,
    ];

    /// <summary>
    /// One reaction in one save: the event marked processed and its entries. The same event again does nothing; a
    /// booking that races another one fails on the unique keys, and the runner's retry then finds it done.
    /// </summary>
    public static async Task<Result> BookAsync(
        IDbContextFactory<ShipmentDbContext> factory,
        TimeProvider time,
        Guid eventId,
        string messageType,
        Guid orderId,
        Func<
            ShipmentDbContext,
            Domain.Ordering.Order,
            List<LedgerEntry>,
            DateTimeOffset,
            Task
        > book,
        CancellationToken ct
    )
    {
        // Two deliveries of one event, or two events booking the same kind, at the same moment: the second save hits a
        // unique key. Booking again in a fresh context sees what the first one saved and books nothing more - the
        // reaction stays a no-op instead of a refusal the runner would retry.
        var result = await BookOnceAsync(factory, time, eventId, messageType, orderId, book, ct);
        return result.Error is { Kind: ErrorKind.Conflict }
            ? await BookOnceAsync(factory, time, eventId, messageType, orderId, book, ct)
            : result;
    }

    private static async Task<Result> BookOnceAsync(
        IDbContextFactory<ShipmentDbContext> factory,
        TimeProvider time,
        Guid eventId,
        string messageType,
        Guid orderId,
        Func<
            ShipmentDbContext,
            Domain.Ordering.Order,
            List<LedgerEntry>,
            DateTimeOffset,
            Task
        > book,
        CancellationToken ct
    )
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        if (await db.ProcessedEvents.AnyAsync(e => e.EventId == eventId, ct))
            return Result.Success;
        var order = await db.Orders.AsNoTracking().FirstOrDefaultAsync(o => o.Id == orderId, ct);
        if (order is null)
            return Error.NotFound("Order not found.");
        var now = time.GetUtcNow();
        db.ProcessedEvents.Add(
            new ProcessedEvent
            {
                EventId = eventId,
                MessageType = messageType,
                ProcessedAt = now,
            }
        );
        var entries = await db.LedgerEntries.Where(e => e.OrderId == orderId).ToListAsync(ct);
        await book(db, order, entries, now);
        return await db.SaveAsync("Ledger", ct);
    }

    /// <summary>Adds the entry unless the order already has one of its kind (or of its refunded line).</summary>
    public static void Book(List<LedgerEntry> entries, ShipmentDbContext db, LedgerEntry entry)
    {
        var taken = entry.Kind switch
        {
            EntryKind.Refund when entry.LineNo is { } line => entries.Any(e =>
                e.Kind == EntryKind.Refund && e.LineNo == line
            ),
            EntryKind.Refund => entries.Any(e => e is { Kind: EntryKind.Refund, LineNo: null }),
            _ => entries.Any(e => e.Kind == entry.Kind),
        };
        if (taken)
            return;
        entries.Add(entry);
        db.LedgerEntries.Add(entry);
    }

    public static LedgerEntry Authorization(
        Guid eventId,
        Domain.Ordering.Order order,
        DateTimeOffset now
    ) =>
        Entry(
            eventId,
            EntryKind.Authorization,
            order,
            order.GoodsOrderedMinor + order.DeliveryFeeMinor + order.TipMinor,
            "Payment authorized for the order",
            now
        );

    public static LedgerEntry Entry(
        Guid eventId,
        EntryKind kind,
        Domain.Ordering.Order order,
        long amountMinor,
        string description,
        DateTimeOffset now
    ) => new(eventId, kind, order.Id, order.Code, order.PartnerId, amountMinor, description, now);

    public static async Task<List<LedgerEntry>> BookedAsync(
        IDbContextFactory<ShipmentDbContext> factory,
        DateOnly from,
        DateOnly to,
        EntryKind? kind,
        CancellationToken ct
    )
    {
        var (start, end) = (OperatorTime.StartOf(from), OperatorTime.StartOf(to.AddDays(1)));
        await using var db = await factory.CreateDbContextAsync(ct);
        var entries = db
            .LedgerEntries.AsNoTracking()
            .Where(e => e.BookedAt >= start && e.BookedAt < end);
        if (kind is { } wanted)
            entries = entries.Where(e => e.Kind == wanted);
        return await entries.ToListAsync(ct);
    }
}
