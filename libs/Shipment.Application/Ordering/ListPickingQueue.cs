using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Shipment.Application.Common;
using Shipment.Application.Http;
using Shipment.Domain.Ordering;
using Shipment.Persistence;

namespace Shipment.Application.Ordering;

public sealed record PickingQueueRow(
    Guid Id,
    string Code,
    OrderStatus Status,
    Guid PartnerId,
    string PartnerName,
    Guid PickupPointId,
    string PickupPointName,
    string CustomerName,
    int LineCount,
    int ItemCount,
    bool AgeRestricted,
    DateTimeOffset PlacedAt,
    DateTimeOffset? PickingStartedAt,
    int WaitingMinutes,
    uint RowVersion
);

/// <summary>Orders placed or being picked, oldest first.</summary>
public static class ListPickingQueue
{
    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapGet(ApiRoutes.PickingQueue, Endpoint)
            .WithName("Get picking queue")
            .WithSummary("Orders the stores have to pack, oldest first");

    private static Task<IReadOnlyList<PickingQueueRow>> Endpoint(
        Guid? pickupPointId,
        Handler handler,
        CancellationToken ct
    ) => handler.Handle(pickupPointId, ct);

    public sealed class Handler(IDbContextFactory<ShipmentDbContext> factory, TimeProvider time)
        : IHandler
    {
        public async Task<IReadOnlyList<PickingQueueRow>> Handle(
            Guid? pickupPointId = null,
            CancellationToken ct = default
        )
        {
            await using var db = await factory.CreateDbContextAsync(ct);
            var orders = db.Orders.Where(o =>
                o.Status == OrderStatus.Placed || o.Status == OrderStatus.Picking
            );
            if (pickupPointId is { } point)
                orders = orders.Where(o => o.PickupPointId == point);
            var rows = await orders
                .OrderBy(o => o.PlacedAt)
                .ThenBy(o => o.Id)
                .Take(Lists.Max)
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
                    LineCount = o.Lines.Count,
                    ItemCount = o.Lines.Sum(l => l.Quantity),
                    AgeRestricted = o.Lines.Any(l => l.AgeRestricted),
                    o.PlacedAt,
                    o.PickingStartedAt,
                    o.Version,
                })
                .ToListAsync(ct);
            var now = time.GetUtcNow();
            return rows.Select(r => new PickingQueueRow(
                    r.Id,
                    r.Code,
                    r.Status,
                    r.PartnerId,
                    r.PartnerName,
                    r.PickupPointId,
                    r.PickupPointName,
                    r.CustomerName,
                    r.LineCount,
                    r.ItemCount,
                    r.AgeRestricted,
                    r.PlacedAt,
                    r.PickingStartedAt,
                    (int)Math.Round((now - r.PlacedAt).TotalMinutes),
                    r.Version
                ))
                .ToList();
        }
    }
}
