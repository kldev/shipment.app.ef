using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Shipment.Application.Common;
using Shipment.Application.Http;
using Shipment.Domain.Tracking;
using Shipment.Persistence;

namespace Shipment.Application.Tracking;

public sealed record PingRow(
    long Id,
    Guid ShipmentId,
    Guid CourierId,
    RouteLeg Leg,
    decimal Latitude,
    decimal Longitude,
    DateTimeOffset RecordedAt
);

public static class ListPings
{
    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapGet(ApiRoutes.ShipmentPings, Endpoint)
            .WithName("Get shipment pings")
            .WithSummary("The path driven so far");

    private static Task<IReadOnlyList<PingRow>> Endpoint(
        Guid shipmentId,
        Handler handler,
        CancellationToken ct
    ) => handler.Handle(shipmentId, ct);

    public sealed class Handler(IDbContextFactory<ShipmentDbContext> factory) : IHandler
    {
        public async Task<IReadOnlyList<PingRow>> Handle(
            Guid shipmentId,
            CancellationToken ct = default
        )
        {
            await using var db = await factory.CreateDbContextAsync(ct);
            return await db
                .Pings.Where(p => p.ShipmentId == shipmentId)
                .OrderBy(p => p.Id)
                .Select(p => new PingRow(
                    p.Id,
                    p.ShipmentId,
                    p.CourierId,
                    p.Leg,
                    p.Latitude,
                    p.Longitude,
                    p.RecordedAt
                ))
                .ToListAsync(ct);
        }
    }
}
