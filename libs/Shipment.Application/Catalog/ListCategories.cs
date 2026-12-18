using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Shipment.Application.Common;
using Shipment.Application.Http;
using Shipment.Persistence;

namespace Shipment.Application.Catalog;

/// <summary>A category a partner uses, with how many of its products are listed and hidden.</summary>
public sealed record CategoryRow(Guid PartnerId, string Category, int Listed, int Hidden);

public static class ListCategories
{
    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapGet(ApiRoutes.PartnerCategories, Endpoint)
            .WithName("Get partner categories")
            .WithSummary("The categories a partner uses, with listed and hidden counts");

    private static Task<IReadOnlyList<CategoryRow>> Endpoint(
        Guid partnerId,
        Handler handler,
        CancellationToken ct
    ) => handler.Handle(partnerId, ct);

    public sealed class Handler(IDbContextFactory<ShipmentDbContext> factory) : IHandler
    {
        public async Task<IReadOnlyList<CategoryRow>> Handle(
            Guid partnerId,
            CancellationToken ct = default
        )
        {
            await using var db = await factory.CreateDbContextAsync(ct);
            return await db
                .Products.Where(p => p.PartnerId == partnerId)
                .GroupBy(p => p.Category)
                .OrderBy(g => g.Key)
                .Select(g => new CategoryRow(
                    partnerId,
                    g.Key,
                    g.Sum(p => p.ListedAvailable ? 1 : 0),
                    g.Sum(p => p.ListedAvailable ? 0 : 1)
                ))
                .ToListAsync(ct);
        }
    }
}
