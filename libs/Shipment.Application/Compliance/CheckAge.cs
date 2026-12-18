using System.ComponentModel;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Shipment.Application.Common;
using Shipment.Application.Http;
using Shipment.Persistence;

namespace Shipment.Application.Compliance;

/// <summary>Whether a set of products needs an ID check at the door, and which of them (by name).</summary>
public sealed record AgeCheckResult(bool IdCheckRequired, IReadOnlyList<string> RestrictedProducts);

/// <summary>The 18+ products among the given ones (alcohol, tobacco - catalog's age restricted flag).</summary>
public static class CheckAge
{
    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapGet(ApiRoutes.AgeCheck, Endpoint)
            .WithName("Get age check")
            .WithSummary("Whether the products need an ID check at the door, and which");

    private static Task<AgeCheckResult> Endpoint(
        [Description("Product ids, the parameter repeated.")] Guid[] productIds,
        Handler handler,
        CancellationToken ct
    ) => handler.Handle(productIds, ct);

    public sealed class Handler(IDbContextFactory<ShipmentDbContext> factory) : IHandler
    {
        public async Task<AgeCheckResult> Handle(
            IReadOnlyCollection<Guid> productIds,
            CancellationToken ct = default
        )
        {
            var ids = productIds.ToList();
            await using var db = await factory.CreateDbContextAsync(ct);
            var restricted = await db
                .Products.Where(p => ids.Contains(p.Id) && p.AgeRestricted)
                .OrderBy(p => p.Name)
                .Select(p => p.Name)
                .ToListAsync(ct);
            return new AgeCheckResult(restricted.Count > 0, restricted);
        }
    }
}
