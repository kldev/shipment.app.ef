using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Shipment.Application.Common;
using Shipment.Application.Http;
using Shipment.Domain.Dispatch;
using Shipment.Persistence;

namespace Shipment.Application.Tracking;

public static class ListTracking
{
    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapGet(ApiRoutes.Tracking, Endpoint)
            .WithName("Get tracking")
            .WithSummary("Where the shipments are and when they arrive");

    private static Task<IReadOnlyList<TrackingRow>> Endpoint(
        Wire<ShipmentStatus>? status,
        Handler handler,
        CancellationToken ct
    ) => handler.Handle(status?.Value, ct);

    public sealed class Handler(IDbContextFactory<ShipmentDbContext> factory, TimeProvider time)
        : IHandler
    {
        public async Task<IReadOnlyList<TrackingRow>> Handle(
            ShipmentStatus? status = null,
            CancellationToken ct = default
        )
        {
            await using var db = await factory.CreateDbContextAsync(ct);
            return await db
                .Shipments.WhereIf(status is not null, s => s.Status == status)
                .ToTrackingAsync(db, time.GetUtcNow(), ct);
        }
    }
}
