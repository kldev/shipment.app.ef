using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Shipment.Application.Common;
using Shipment.Application.Http;
using Shipment.Persistence;

namespace Shipment.Application.Carriers;

public static class GetCourier
{
    internal static void Map(RouteGroupBuilder group) =>
        group.MapGet(ApiRoutes.Courier, Endpoint).WithName("Get courier").WithSummary("A courier");

    private static async Task<Results<Ok<CourierRow>, NotFound>> Endpoint(
        Guid courierId,
        Handler handler,
        CancellationToken ct
    ) => ApiResults.Found(await handler.Handle(courierId, ct));

    public sealed class Handler(IDbContextFactory<ShipmentDbContext> factory, TimeProvider time)
        : IHandler
    {
        public async Task<CourierRow?> Handle(Guid id, CancellationToken ct = default)
        {
            await using var db = await factory.CreateDbContextAsync(ct);
            return (
                await CourierRows.ReadAsync(
                    db,
                    db.Couriers.Where(c => c.Id == id),
                    time.GetUtcNow(),
                    ct
                )
            ).FirstOrDefault();
        }
    }
}
