using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Shipment.Application.Common;
using Shipment.Application.Http;
using Shipment.Domain.Catalog;
using Shipment.Domain.Common;
using Shipment.Persistence;

namespace Shipment.Application.Catalog;

public sealed record ProductRow(
    Guid Id,
    Guid PartnerId,
    string PartnerName,
    string Sku,
    string Name,
    string Category,
    string? Description,
    long PriceMinor,
    string Currency,
    int WeightG,
    SizeClass SizeClass,
    bool AgeRestricted,
    bool ListedAvailable,
    DateTimeOffset CreatedAt,
    uint RowVersion
);

public static class ListProducts
{
    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapGet(ApiRoutes.Products, Endpoint)
            .WithName("Get products")
            .WithSummary("Products by partner, category and whether customers see them");

    private static Task<IReadOnlyList<ProductRow>> Endpoint(
        Guid? partnerId,
        string? category,
        bool? listedAvailable,
        Handler handler,
        CancellationToken ct
    ) => handler.Handle(partnerId, category, listedAvailable, ct);

    public sealed class Handler(IDbContextFactory<ShipmentDbContext> factory) : IHandler
    {
        public async Task<IReadOnlyList<ProductRow>> Handle(
            Guid? partnerId = null,
            string? category = null,
            bool? listedAvailable = null,
            CancellationToken ct = default
        )
        {
            await using var db = await factory.CreateDbContextAsync(ct);
            var wanted = Text.Clean(category);
            return await db
                .Products.WhereIf(partnerId is not null, p => p.PartnerId == partnerId)
                .WhereIf(wanted is not null, p => p.Category == wanted)
                .WhereIf(listedAvailable is not null, p => p.ListedAvailable == listedAvailable)
                .OrderBy(p => p.Category)
                .ThenBy(p => p.Name)
                .Take(1000)
                .Select(p => new ProductRow(
                    p.Id,
                    p.PartnerId,
                    // ReSharper disable once AccessToDisposedClosure - an expression tree, translated to SQL before the context is disposed
                    db.Partners.Where(partner => partner.Id == p.PartnerId)
                        .Select(partner => partner.Name)
                        .First(),
                    p.Sku,
                    p.Name,
                    p.Category,
                    p.Description,
                    p.PriceMinor,
                    Product.Currency,
                    p.WeightG,
                    p.SizeClass,
                    p.AgeRestricted,
                    p.ListedAvailable,
                    p.CreatedAt,
                    p.Version
                ))
                .ToListAsync(ct);
        }
    }
}
