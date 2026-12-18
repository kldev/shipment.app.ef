using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Shipment.Application.Common;
using Shipment.Application.Http;
using Shipment.Domain.Catalog;
using Shipment.Domain.Common;
using Shipment.Persistence;

namespace Shipment.Application.Catalog;

public static class CreateProduct
{
    public sealed record Command(
        Guid Id,
        Guid PartnerId,
        string Sku,
        string Name,
        string Category,
        long PriceMinor,
        int WeightG,
        SizeClass SizeClass,
        bool AgeRestricted = false,
        string? Description = null
    );

    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapPost(ApiRoutes.Products, Endpoint)
            .WithName("Create product")
            .WithSummary("Add a product, listed as available; the SKU is unique within the partner")
            .ProducesRefusals();

    private static async Task<Results<Created<Saved>, ProblemHttpResult>> Endpoint(
        Command request,
        Handler handler,
        CancellationToken ct
    ) =>
        ApiResults.Created(
            (await handler.Handle(request, ct)).AsSaved(),
            $"{ApiRoutes.Products}/{request.Id}"
        );

    public sealed class Handler(IDbContextFactory<ShipmentDbContext> factory) : IHandler
    {
        public Task<Result<uint>> Handle(Command command, CancellationToken ct = default) =>
            Races.OnceMoreOnConflictAsync(() => HandleOnceAsync(command, ct));

        private async Task<Result<uint>> HandleOnceAsync(Command command, CancellationToken ct)
        {
            if (command.Id == Guid.Empty)
                return Error.Validation("Product id is required.");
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
            if (await db.Products.FindAsync([command.Id], ct) is { } existing)
                return existing.PartnerId == command.PartnerId && existing.Same(data)
                    ? existing.Version
                    : Error.Conflict("This id is already used by another product.");
            if (!await db.Partners.AnyAsync(p => p.Id == command.PartnerId, ct))
                return Error.NotFound("Partner not found.");
            if (
                await db.Products.AnyAsync(
                    p => p.PartnerId == command.PartnerId && p.Sku == data.Sku,
                    ct
                )
            )
                return Error.Conflict("This partner already has a product with this SKU.");

            var product = new Product(command.Id, command.PartnerId, data);
            db.Products.Add(product);
            return await db.SaveAsync(ProductInput.Entity, ct) is { Error: { } error }
                ? error
                : product.Version;
        }
    }
}
