using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Shipment.Application.Common;
using Shipment.Application.Http;
using Shipment.Domain.Common;
using Shipment.Domain.Ordering;
using Shipment.Persistence;

namespace Shipment.Application.Ordering;

/// <summary>Distance and delivery fee from a pickup point to an address; beyond the last band nothing is delivered.</summary>
public sealed record QuoteRow(int DistanceM, long? DeliveryFeeMinor, bool Deliverable);

/// <summary>The summary before placing; null when the point or the address is unknown.</summary>
public static class GetQuote
{
    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapGet(ApiRoutes.Quote, Endpoint)
            .WithName("Get quote")
            .WithSummary("Distance and delivery fee from a pickup point to an address");

    private static async Task<Results<Ok<QuoteRow>, NotFound>> Endpoint(
        Guid pickupPointId,
        Guid addressId,
        Handler handler,
        CancellationToken ct
    ) => ApiResults.Found(await handler.Handle(pickupPointId, addressId, ct));

    public sealed class Handler(IDbContextFactory<ShipmentDbContext> factory) : IHandler
    {
        public async Task<QuoteRow?> Handle(
            Guid pickupPointId,
            Guid addressId,
            CancellationToken ct = default
        )
        {
            await using var db = await factory.CreateDbContextAsync(ct);
            var point = await db
                .PickupPoints.AsNoTracking()
                .FirstOrDefaultAsync(p => p.Id == pickupPointId, ct);
            var address = await db
                .CustomerAddresses.AsNoTracking()
                .FirstOrDefaultAsync(a => a.Id == addressId, ct);
            if (point is null || address is null)
                return null;
            var distance = Distance.Metres(
                point.Latitude,
                point.Longitude,
                address.Latitude,
                address.Longitude
            );
            var fee = DeliveryFeeBand.FeeFor(
                await db.DeliveryFeeBands.AsNoTracking().ToListAsync(ct),
                distance
            );
            return new QuoteRow(distance, fee, fee is not null);
        }
    }
}
