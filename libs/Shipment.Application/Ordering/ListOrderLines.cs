using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Shipment.Application.Common;
using Shipment.Application.Http;
using Shipment.Persistence;

namespace Shipment.Application.Ordering;

public static class ListOrderLines
{
    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapGet(ApiRoutes.OrderLines, Endpoint)
            .WithName("Get order lines")
            .WithSummary("The lines of an order: ordered, packed and missing");

    private static Task<IReadOnlyList<OrderLineRow>> Endpoint(
        Guid orderId,
        Handler handler,
        CancellationToken ct
    ) => handler.Handle(orderId, ct);

    public sealed class Handler(IDbContextFactory<ShipmentDbContext> factory) : IHandler
    {
        public async Task<IReadOnlyList<OrderLineRow>> Handle(
            Guid orderId,
            CancellationToken ct = default
        )
        {
            await using var db = await factory.CreateDbContextAsync(ct);
            var lines = await db
                .OrderLines.AsNoTracking()
                .Where(l => l.OrderId == orderId)
                .OrderBy(l => l.LineNo)
                .ToListAsync(ct);
            return lines.Select(l => l.ToRow()).ToList();
        }
    }
}
