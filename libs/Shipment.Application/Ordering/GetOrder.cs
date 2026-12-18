using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Shipment.Application.Common;
using Shipment.Application.Http;
using Shipment.Persistence;

namespace Shipment.Application.Ordering;

public static class GetOrder
{
    internal static void Map(RouteGroupBuilder group) =>
        group.MapGet(ApiRoutes.Order, Endpoint).WithName("Get order").WithSummary("An order");

    private static async Task<Results<Ok<OrderRow>, NotFound>> Endpoint(
        Guid orderId,
        Handler handler,
        CancellationToken ct
    ) => ApiResults.Found(await handler.Handle(orderId, ct));

    public sealed class Handler(IDbContextFactory<ShipmentDbContext> factory, TimeProvider time)
        : IHandler
    {
        public async Task<OrderRow?> Handle(Guid id, CancellationToken ct = default)
        {
            await using var db = await factory.CreateDbContextAsync(ct);
            var order = await db
                .Orders.AsNoTracking()
                .Include(o => o.Lines)
                .FirstOrDefaultAsync(o => o.Id == id, ct);
            return order?.ToRow(time.GetUtcNow());
        }
    }
}
