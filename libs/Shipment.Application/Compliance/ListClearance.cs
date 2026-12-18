using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Shipment.Application.Common;
using Shipment.Application.Http;
using Shipment.Domain.Common;
using Shipment.Persistence;

namespace Shipment.Application.Compliance;

public static class ListClearance
{
    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapGet(ApiRoutes.CourierClearance, Endpoint)
            .WithName("Get courier clearance")
            .WithSummary("Whether each courier may take orders, with the reasons when not");

    private static Task<IReadOnlyList<ClearanceRow>> Endpoint(
        Guid? courierId,
        Handler handler,
        CancellationToken ct
    ) => handler.Handle(courierId, ct);

    public sealed class Handler(IDbContextFactory<ShipmentDbContext> factory, TimeProvider time)
        : IHandler
    {
        public async Task<IReadOnlyList<ClearanceRow>> Handle(
            Guid? courierId = null,
            CancellationToken ct = default
        )
        {
            await using var db = await factory.CreateDbContextAsync(ct);
            return await Clearances.ReadAsync(
                db,
                courierId is { } id ? [id] : null,
                OperatorTime.Today(time.GetUtcNow()),
                ct
            );
        }
    }
}
