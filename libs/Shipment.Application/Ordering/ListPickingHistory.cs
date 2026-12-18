using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Shipment.Application.Common;
using Shipment.Application.Http;
using Shipment.Domain.Ordering;
using Shipment.Persistence;

namespace Shipment.Application.Ordering;

public sealed record PickingHistoryRow(
    Guid Id,
    string Code,
    OrderStatus Status,
    Guid PartnerId,
    string PartnerName,
    Guid PickupPointId,
    string PickupPointName,
    string CustomerName,
    Guid? PickedBy,
    string? PickedByName,
    DateTimeOffset? PickingStartedAt,
    DateTimeOffset? PickingEndedAt,
    int PickingMinutes,
    int LineCount,
    int ItemCount,
    int ItemsPicked,
    int ItemsMissing,
    int MissingLineCount,
    bool HasMissing,
    long GoodsOrderedMinor,
    long? GoodsPickedMinor,
    string Currency,
    uint RowVersion
);

/// <summary>
/// Finished pickings (ready or cancelled at picking), whatever happened later, newest first; orders cancelled before
/// picking are not here.
/// </summary>
public static class ListPickingHistory
{
    public sealed record Filter(
        Guid? PickupPointId = null,
        DateTimeOffset? From = null,
        DateTimeOffset? To = null,
        bool? HasMissing = null
    );

    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapGet(ApiRoutes.PickingHistory, Endpoint)
            .WithName("Get picking history")
            .WithSummary("Finished pickings, newest first");

    private static Task<Slice<PickingHistoryRow>> Endpoint(
        Guid? pickupPointId,
        DateTimeOffset? from,
        DateTimeOffset? to,
        bool? hasMissing,
        int? take,
        Handler handler,
        CancellationToken ct
    ) => handler.Handle(new Filter(pickupPointId, from, to, hasMissing), take ?? 50, ct);

    public sealed class Handler(IDbContextFactory<ShipmentDbContext> factory) : IHandler
    {
        public async Task<Slice<PickingHistoryRow>> Handle(
            Filter? filter = null,
            int take = 50,
            CancellationToken ct = default
        )
        {
            filter ??= new Filter();
            take = Math.Clamp(take, 1, Lists.Max);
            await using var db = await factory.CreateDbContextAsync(ct);
            var orders = db.Orders.Where(o =>
                o.PickingStartedAt != null && (o.ReadyAt ?? o.CancelledAt) != null
            );
            if (filter.PickupPointId is { } point)
                orders = orders.Where(o => o.PickupPointId == point);
            if (filter.From is { } from)
                orders = orders.Where(o => (o.ReadyAt ?? o.CancelledAt) >= from);
            if (filter.To is { } to)
                orders = orders.Where(o => (o.ReadyAt ?? o.CancelledAt) < to);
            if (filter.HasMissing is { } hasMissing)
                orders = orders.Where(o =>
                    o.Lines.Any(l => (l.PickedQuantity ?? 0) < l.Quantity) == hasMissing
                );
            var rows = await orders
                .OrderByDescending(o => o.ReadyAt ?? o.CancelledAt)
                .ThenBy(o => o.Id)
                .Take(take + 1)
                .Select(o => new
                {
                    o.Id,
                    o.Code,
                    o.Status,
                    o.PartnerId,
                    o.PartnerName,
                    o.PickupPointId,
                    o.PickupPointName,
                    o.CustomerName,
                    o.PickedBy,
                    // ReSharper disable once AccessToDisposedClosure - an expression tree, translated to SQL before the context is disposed
                    PickedByName = db
                        .Users.Where(u => u.Id == o.PickedBy)
                        .Select(u => u.DisplayName)
                        .FirstOrDefault(),
                    o.PickingStartedAt,
                    EndedAt = o.ReadyAt ?? o.CancelledAt,
                    LineCount = o.Lines.Count,
                    ItemCount = o.Lines.Sum(l => l.Quantity),
                    ItemsPicked = o.Lines.Sum(l => l.PickedQuantity ?? 0),
                    MissingLineCount = o.Lines.Count(l => (l.PickedQuantity ?? 0) < l.Quantity),
                    o.GoodsOrderedMinor,
                    o.GoodsPickedMinor,
                    o.Version,
                })
                .ToListAsync(ct);
            return rows.Select(r => new PickingHistoryRow(
                    r.Id,
                    r.Code,
                    r.Status,
                    r.PartnerId,
                    r.PartnerName,
                    r.PickupPointId,
                    r.PickupPointName,
                    r.CustomerName,
                    r.PickedBy,
                    r.PickedByName,
                    r.PickingStartedAt,
                    r.EndedAt,
                    r is { EndedAt: { } end, PickingStartedAt: { } start }
                        ? (int)Math.Round((end - start).TotalMinutes)
                        : 0,
                    r.LineCount,
                    r.ItemCount,
                    r.ItemsPicked,
                    r.ItemCount - r.ItemsPicked,
                    r.MissingLineCount,
                    r.MissingLineCount > 0,
                    r.GoodsOrderedMinor,
                    r.GoodsPickedMinor,
                    Order.Currency,
                    r.Version
                ))
                .ToList()
                .ToSlice(take);
        }
    }
}
