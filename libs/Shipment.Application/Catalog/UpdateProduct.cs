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

public static class UpdateProduct
{
    public sealed record Command(
        Guid Id,
        string Sku,
        string Name,
        string Category,
        long PriceMinor,
        int WeightG,
        SizeClass SizeClass,
        bool AgeRestricted,
        bool ListedAvailable,
        uint RowVersion,
        string? Description = null
    );

    public sealed record Request(
        string Sku,
        string Name,
        string Category,
        long PriceMinor,
        int WeightG,
        SizeClass SizeClass,
        bool AgeRestricted,
        bool ListedAvailable,
        uint RowVersion,
        string? Description = null
    );

    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapPut(ApiRoutes.Product, Endpoint)
            .WithName("Update product")
            .WithSummary("Edit a product; a new price applies to orders placed from now on")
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
                    new Command(
                        productId,
                        request.Sku,
                        request.Name,
                        request.Category,
                        request.PriceMinor,
                        request.WeightG,
                        request.SizeClass,
                        request.AgeRestricted,
                        request.ListedAvailable,
                        request.RowVersion,
                        request.Description
                    ),
                    ct
                )
            ).AsSaved()
        );

    public sealed class Handler(IDbContextFactory<ShipmentDbContext> factory) : IHandler
    {
        public async Task<Result<uint>> Handle(Command command, CancellationToken ct = default)
        {
            var input = ProductInput.Check(
                command.Sku,
                command.Name,
                command.Category,
                command.Description,
                command.PriceMinor,
                command.WeightG,
                command.SizeClass,
                command.AgeRestricted
            );
            if (input.Error is { } invalid)
                return invalid;
            var data = input.Value;

            await using var db = await factory.CreateDbContextAsync(ct);
            var product = await db.Products.FindAsync([command.Id], ct);
            if (product is null)
                return Error.NotFound("Product not found.");
            if (!db.Expect(product, command.RowVersion))
                return Error.Stale(ProductInput.Entity);
            if (
                await db.Products.AnyAsync(
                    p =>
                        p.PartnerId == product.PartnerId && p.Sku == data.Sku && p.Id != command.Id,
                    ct
                )
            )
                return Error.Conflict("This partner already has a product with this SKU.");
            if (!product.Update(data, command.ListedAvailable))
                return product.Version;
            return await db.SaveAsync(ProductInput.Entity, ct) is { Error: { } error }
                ? error
                : product.Version;
        }
    }
}
