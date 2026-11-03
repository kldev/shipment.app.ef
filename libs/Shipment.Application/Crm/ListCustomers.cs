using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Shipment.Application.Common;
using Shipment.Application.Http;
using Shipment.Persistence;

namespace Shipment.Application.Crm;

public static class ListCustomers
{
    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapGet(ApiRoutes.Customers, Endpoint)
            .WithName("Get customers")
            .WithSummary("Customers with their default city");

    private static Task<IReadOnlyList<CustomerRow>> Endpoint(
        Handler handler,
        CancellationToken ct
    ) => handler.Handle(ct);

    public sealed class Handler(IDbContextFactory<ShipmentDbContext> factory) : IHandler
    {
        public async Task<IReadOnlyList<CustomerRow>> Handle(CancellationToken ct = default)
        {
            await using var db = await factory.CreateDbContextAsync(ct);
            return await db
                .Customers.OrderBy(c => c.DisplayName)
                .Take(Lists.Max)
                .ToRows()
                .ToListAsync(ct);
        }
    }
}
