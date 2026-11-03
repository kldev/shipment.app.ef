using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Shipment.Application.Common;
using Shipment.Application.Http;
using Shipment.Domain.Ordering;
using Shipment.Persistence;

namespace Shipment.Application.Ordering;

public sealed record DeliveryFeeBandRow(int MaxDistanceM, long FeeMinor, string Currency);

public static class ListDeliveryFeeBands
{
    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapGet(ApiRoutes.DeliveryFeeBands, Endpoint)
            .WithName("Get delivery fee bands")
            .WithSummary("The delivery fee by straight-line distance");

    private static Task<IReadOnlyList<DeliveryFeeBandRow>> Endpoint(
        Handler handler,
        CancellationToken ct
    ) => handler.Handle(ct);

    public sealed class Handler(IDbContextFactory<ShipmentDbContext> factory) : IHandler
    {
        public async Task<IReadOnlyList<DeliveryFeeBandRow>> Handle(CancellationToken ct = default)
        {
            await using var db = await factory.CreateDbContextAsync(ct);
            return await db
                .DeliveryFeeBands.OrderBy(b => b.MaxDistanceM)
                .Select(b => new DeliveryFeeBandRow(b.MaxDistanceM, b.FeeMinor, Order.Currency))
                .ToListAsync(ct);
        }
    }
}
