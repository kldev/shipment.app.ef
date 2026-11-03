using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Shipment.Application.Common;
using Shipment.Application.Http;
using Shipment.Persistence;

namespace Shipment.Application.Dispatch;

/// <summary>
/// Who can take the shipment (docs/domain.md, "Courier choice"): on shift and available, cleared by compliance, on
/// the required vehicle or a bigger one - nearest to the pickup point first (unknown position last). Empty once the
/// shipment has a courier.
/// </summary>
public static class ListProposals
{
    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapGet(ApiRoutes.ShipmentProposals, Endpoint)
            .WithName("Get courier proposals")
            .WithSummary("Couriers who can take the shipment, nearest to the pickup point first");

    private static Task<IReadOnlyList<ProposalRow>> Endpoint(
        Guid shipmentId,
        Handler handler,
        CancellationToken ct
    ) => handler.Handle(shipmentId, ct);

    public sealed class Handler(IDbContextFactory<ShipmentDbContext> factory, TimeProvider time)
        : IHandler
    {
        public async Task<IReadOnlyList<ProposalRow>> Handle(
            Guid shipmentId,
            CancellationToken ct = default
        )
        {
            await using var db = await factory.CreateDbContextAsync(ct);
            return await Proposals.ReadAsync(db, shipmentId, time.GetUtcNow(), ct);
        }
    }
}
