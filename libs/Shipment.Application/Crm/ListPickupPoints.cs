using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Shipment.Application.Common;
using Shipment.Application.Http;
using Shipment.Domain.Common;
using Shipment.Domain.Crm;
using Shipment.Persistence;

namespace Shipment.Application.Crm;

public static class ListPickupPoints
{
    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapGet(ApiRoutes.PickupPoints, Endpoint)
            .WithName("Get pickup points")
            .WithSummary("Pickup points with whether they are open now (Europe/Warsaw)");

    private static Task<IReadOnlyList<PickupPointRow>> Endpoint(
        Guid? partnerId,
        Wire<PickupPointStatus>? status,
        Handler handler,
        CancellationToken ct
    ) => handler.Handle(partnerId, status?.Value, ct);

    public sealed class Handler(IDbContextFactory<ShipmentDbContext> factory, TimeProvider time)
        : IHandler
    {
        public async Task<IReadOnlyList<PickupPointRow>> Handle(
            Guid? partnerId = null,
            PickupPointStatus? status = null,
            CancellationToken ct = default
        )
        {
            await using var db = await factory.CreateDbContextAsync(ct);
            var points = db.PickupPoints.AsQueryable();
            if (partnerId is { } partner)
                points = points.Where(p => p.PartnerId == partner);
            if (status is { } wanted)
                points = points.Where(p => p.Status == wanted);
            return await points
                .OrderBy(p => p.Partner.Name)
                .ThenBy(p => p.Name)
                .Take(Lists.Max)
                .Select(PickupPointRows.At(OperatorTime.MinuteOfDay(time.GetUtcNow())))
                .ToListAsync(ct);
        }
    }
}
