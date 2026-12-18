using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Shipment.Application.Common;
using Shipment.Application.Http;
using Shipment.Domain.Dispatch;
using Shipment.Persistence;

namespace Shipment.Application.Dispatch;

public static class ListShipments
{
    public sealed record Filter(
        ShipmentStatus? Status = null,
        Guid? OrderId = null,
        Guid? CourierId = null
    );

    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapGet(ApiRoutes.Shipments, Endpoint)
            .WithName("Get shipments")
            .WithSummary("Shipments, oldest waiting first");

    private static Task<IReadOnlyList<ShipmentRow>> Endpoint(
        Wire<ShipmentStatus>? status,
        Guid? orderId,
        Guid? courierId,
        Handler handler,
        CancellationToken ct
    ) => handler.Handle(new Filter(status?.Value, orderId, courierId), ct);

    public sealed class Handler(IDbContextFactory<ShipmentDbContext> factory, TimeProvider time)
        : IHandler
    {
        public async Task<IReadOnlyList<ShipmentRow>> Handle(
            Filter? filter = null,
            CancellationToken ct = default
        )
        {
            filter ??= new Filter();
            await using var db = await factory.CreateDbContextAsync(ct);
            var shipments = db.Shipments.AsQueryable();
            if (filter.Status is { } status)
                shipments = shipments.Where(s => s.Status == status);
            if (filter.OrderId is { } order)
                shipments = shipments.Where(s => s.OrderId == order);
            if (filter.CourierId is { } courier)
                shipments = shipments.Where(s => s.CourierId == courier);
            return await ShipmentRows.ReadAsync(
                db,
                shipments.OrderBy(s => s.CreatedAt).ThenBy(s => s.Id).Take(Lists.Max),
                time.GetUtcNow(),
                ct
            );
        }
    }
}
