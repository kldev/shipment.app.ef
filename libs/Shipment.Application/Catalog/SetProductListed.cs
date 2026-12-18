using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Shipment.Application.Common;
using Shipment.Application.Http;
using Shipment.Domain.Common;
using Shipment.Persistence;

namespace Shipment.Application.Catalog;

/// <summary>The catalog tab's quick toggle; picking takes a missing product off through <see cref="Domain.Catalog.Product"/> itself.</summary>
public static class SetProductListed
{
    public sealed record Command(Guid Id, bool ListedAvailable, uint RowVersion);

    public sealed record Request(bool ListedAvailable, uint RowVersion);

    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapPut(ApiRoutes.ProductListed, Endpoint)
            .WithName("Change product listed")
            .WithSummary("Show or hide a product in the catalog")
            .ProducesRefusals();

    private static async Task<Results<Ok<Saved>, ProblemHttpResult>> Endpoint(
        Guid productId,
        Request request,
        Handler handler,
        CancellationToken ct
    ) =>
        ApiResults.Ok(
            (
                await handler.Handle(
                    new Command(productId, request.ListedAvailable, request.RowVersion),
                    ct
                )
            ).AsSaved()
        );

    public sealed class Handler(IDbContextFactory<ShipmentDbContext> factory) : IHandler
    {
        public async Task<Result<uint>> Handle(Command command, CancellationToken ct = default)
        {
            await using var db = await factory.CreateDbContextAsync(ct);
            var product = await db.Products.FindAsync([command.Id], ct);
            if (product is null)
                return Error.NotFound("Product not found.");
            if (!db.Expect(product, command.RowVersion))
                return Error.Stale(ProductInput.Entity);
            if (!product.SetListed(command.ListedAvailable))
                return product.Version;
            return await db.SaveAsync(ProductInput.Entity, ct) is { Error: { } error }
                ? error
                : product.Version;
        }
    }
}
