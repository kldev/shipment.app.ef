using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Shipment.Application.Common;
using Shipment.Application.Http;
using Shipment.Persistence;

namespace Shipment.Application.Crm;

public static class GetCustomer
{
    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapGet(ApiRoutes.Customer, Endpoint)
            .WithName("Get customer")
            .WithSummary("A customer");

    private static async Task<Results<Ok<CustomerRow>, NotFound>> Endpoint(
        Guid customerId,
        Handler handler,
        CancellationToken ct
    ) => ApiResults.Found(await handler.Handle(customerId, ct));

    public sealed class Handler(IDbContextFactory<ShipmentDbContext> factory) : IHandler
    {
        public async Task<CustomerRow?> Handle(Guid id, CancellationToken ct = default)
        {
            await using var db = await factory.CreateDbContextAsync(ct);
            return await CustomerRows
                .Of(db.Customers.Where(c => c.Id == id))
                .FirstOrDefaultAsync(ct);
        }
    }
}
