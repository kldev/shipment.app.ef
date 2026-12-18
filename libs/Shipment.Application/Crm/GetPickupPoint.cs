using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Shipment.Application.Common;
using Shipment.Application.Http;
using Shipment.Domain.Common;
using Shipment.Persistence;

namespace Shipment.Application.Crm;

public static class GetPickupPoint
{
    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapGet(ApiRoutes.PickupPoint, Endpoint)
            .WithName("Get pickup point")
            .WithSummary("A pickup point");

    private static async Task<Results<Ok<PickupPointRow>, NotFound>> Endpoint(
        Guid pickupPointId,
        Handler handler,
        CancellationToken ct
    ) => ApiResults.Found(await handler.Handle(pickupPointId, ct));

    public sealed class Handler(IDbContextFactory<ShipmentDbContext> factory, TimeProvider time)
        : IHandler
    {
        public async Task<PickupPointRow?> Handle(Guid id, CancellationToken ct = default)
        {
            await using var db = await factory.CreateDbContextAsync(ct);
            return await db
                .PickupPoints.Where(p => p.Id == id)
                .Select(PickupPointRows.At(OperatorTime.MinuteOfDay(time.GetUtcNow())))
                .FirstOrDefaultAsync(ct);
        }
    }
}
