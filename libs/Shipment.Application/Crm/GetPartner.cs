using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Shipment.Application.Common;
using Shipment.Application.Http;
using Shipment.Persistence;

namespace Shipment.Application.Crm;

public static class GetPartner
{
    internal static void Map(RouteGroupBuilder group) =>
        group.MapGet(ApiRoutes.Partner, Endpoint).WithName("Get partner").WithSummary("A partner");

    private static async Task<Results<Ok<PartnerRow>, NotFound>> Endpoint(
        Guid partnerId,
        Handler handler,
        CancellationToken ct
    ) => ApiResults.Found(await handler.Handle(partnerId, ct));

    public sealed class Handler(IDbContextFactory<ShipmentDbContext> factory) : IHandler
    {
        public async Task<PartnerRow?> Handle(Guid id, CancellationToken ct = default)
        {
            await using var db = await factory.CreateDbContextAsync(ct);
            return await PartnerRows
                .Of(db, db.Partners.Where(p => p.Id == id))
                .FirstOrDefaultAsync(ct);
        }
    }
}
