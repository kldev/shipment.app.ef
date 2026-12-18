using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Shipment.Application.Common;
using Shipment.Application.Http;
using Shipment.Domain.Ordering;
using Shipment.Persistence;

namespace Shipment.Application.Ordering;

public static class ListOrders
{
    public sealed record Filter(
        OrderStatus? Status = null,
        Guid? CustomerId = null,
        Guid? PartnerId = null,
        Guid? PickupPointId = null
    );

    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapGet(ApiRoutes.Orders, Endpoint)
            .WithName("Get orders")
            .WithSummary("Orders, newest first, with their totals");

    private static Task<IReadOnlyList<OrderRow>> Endpoint(
        Wire<OrderStatus>? status,
        Guid? customerId,
        Guid? partnerId,
        Guid? pickupPointId,
        int? take,
        Handler handler,
        CancellationToken ct
    ) =>
        handler.Handle(
            new Filter(status?.Value, customerId, partnerId, pickupPointId),
            take ?? 200,
            ct
        );

    public sealed class Handler(IDbContextFactory<ShipmentDbContext> factory, TimeProvider time)
        : IHandler
    {
        public async Task<IReadOnlyList<OrderRow>> Handle(
            Filter? filter = null,
            int take = Lists.Max,
            CancellationToken ct = default
        )
        {
            filter ??= new Filter();
            await using var db = await factory.CreateDbContextAsync(ct);
            var list = await db
                .Orders.AsNoTracking()
                .Include(o => o.Lines)
                .WhereIf(filter.Status is not null, o => o.Status == filter.Status)
                .WhereIf(filter.CustomerId is not null, o => o.CustomerId == filter.CustomerId)
                .WhereIf(filter.PartnerId is not null, o => o.PartnerId == filter.PartnerId)
                .WhereIf(filter.PickupPointId is not null, o =>
                    o.PickupPointId == filter.PickupPointId
                )
                .OrderByDescending(o => o.PlacedAt)
                .ThenBy(o => o.Id)
                .Take(Math.Clamp(take, 1, Lists.Max))
                .AsSplitQuery()
                .ToListAsync(ct);
            var now = time.GetUtcNow();
            return list.Select(o => o.ToRow(now)).ToList();
        }
    }
}
