using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Shipment.Application.Common;
using Shipment.Application.Http;
using Shipment.Persistence;

namespace Shipment.Application.Dispatch;

public static class GetShipment
{
    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapGet(ApiRoutes.Shipment, Endpoint)
            .WithName("Get shipment")
            .WithSummary("A shipment");

    private static async Task<Results<Ok<ShipmentRow>, NotFound>> Endpoint(
        Guid shipmentId,
        Handler handler,
        CancellationToken ct
    ) => ApiResults.Found(await handler.Handle(shipmentId, ct));

    public sealed class Handler(IDbContextFactory<ShipmentDbContext> factory, TimeProvider time)
        : IHandler
    {
        public async Task<ShipmentRow?> Handle(Guid id, CancellationToken ct = default)
        {
            await using var db = await factory.CreateDbContextAsync(ct);
            return (
                await ShipmentRows.ReadAsync(
                    db,
                    db.Shipments.Where(s => s.Id == id),
                    time.GetUtcNow(),
                    ct
                )
            ).FirstOrDefault();
        }
    }
}
