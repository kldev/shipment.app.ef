using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Shipment.Application.Common;
using Shipment.Application.Http;
using Shipment.Persistence;

namespace Shipment.Application.Crm;

public static class ListPartners
{
    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapGet(ApiRoutes.Partners, Endpoint)
            .WithName("Get partners")
            .WithSummary("Partners with their active pickup points");

    private static Task<IReadOnlyList<PartnerRow>> Endpoint(
        Handler handler,
        CancellationToken ct
    ) => handler.Handle(ct);

    public sealed class Handler(IDbContextFactory<ShipmentDbContext> factory) : IHandler
    {
        public async Task<IReadOnlyList<PartnerRow>> Handle(CancellationToken ct = default)
        {
            await using var db = await factory.CreateDbContextAsync(ct);
            return await db
                .Partners.OrderBy(p => p.Name)
                .Take(Lists.Max)
                .ToRows(db)
                .ToListAsync(ct);
        }
    }
}
