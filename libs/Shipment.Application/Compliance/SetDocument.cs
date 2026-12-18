using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Shipment.Application.Common;
using Shipment.Application.Http;
using Shipment.Domain.Common;
using Shipment.Domain.Compliance;
using Shipment.Persistence;

namespace Shipment.Application.Compliance;

/// <summary>
/// Records a courier's document. One per kind: a renewal replaces the current one (it keeps its id) and needs
/// verifying again when the number or the date changed. A new kind takes the id from the page (ADR 0009).
/// </summary>
public static class SetDocument
{
    public sealed record Command(
        Guid Id,
        Guid CourierId,
        DocumentKind Kind,
        string Number,
        DateOnly ValidUntil
    );

    // POST /api/v1/courier-documents - one per kind: a renewal replaces the courier's current one
    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapPost(ApiRoutes.CourierDocuments, Endpoint)
            .WithName("Set courier document")
            .WithSummary(
                "Record a courier's document; another number or date needs verifying again"
            )
            .ProducesRefusals();

    private static async Task<Results<Ok<Saved>, ProblemHttpResult>> Endpoint(
        Command request,
        Handler handler,
        CancellationToken ct
    ) => ApiResults.Ok((await handler.Handle(request, ct)).AsSaved());

    public sealed class Handler(IDbContextFactory<ShipmentDbContext> factory) : IHandler
    {
        private const string DocumentName = "Document";

        public Task<Result<uint>> Handle(Command command, CancellationToken ct = default) =>
            Races.OnceMoreOnConflictAsync(() => HandleOnceAsync(command, ct));

        private async Task<Result<uint>> HandleOnceAsync(Command command, CancellationToken ct)
        {
            if (command.Id == Guid.Empty)
                return Error.Validation("Document id is required.");
            if (!Enum.IsDefined(command.Kind))
                return Error.Validation(
                    "Document must be an ID card, a driving licence, vehicle insurance or a food hygiene certificate."
                );
            var number = Text.Clean(command.Number)?.ToUpperInvariant();
            if (number is null)
                return Error.Validation("Document number is required.");
            if (command.ValidUntil == default)
                return Error.Validation("Say until when the document is valid.");

            await using var db = await factory.CreateDbContextAsync(ct);
            if (!await db.Couriers.AnyAsync(c => c.Id == command.CourierId, ct))
                return Error.NotFound("Courier not found.");
            var current = await db.CourierDocuments.FirstOrDefaultAsync(
                d => d.CourierId == command.CourierId && d.Kind == command.Kind,
                ct
            );
            if (current is not null)
            {
                if (!current.Renew(number, command.ValidUntil))
                    return current.Version;
                return await db.SaveAsync(DocumentName, ct) is { Error: { } renewError }
                    ? renewError
                    : current.Version;
            }
            if (await db.CourierDocuments.AnyAsync(d => d.Id == command.Id, ct))
                return Error.Conflict("This id is already used by another document.");

            var document = new CourierDocument(
                command.Id,
                command.CourierId,
                command.Kind,
                number,
                command.ValidUntil
            );
            db.CourierDocuments.Add(document);
            return await db.SaveAsync(DocumentName, ct) is { Error: { } error }
                ? error
                : document.Version;
        }
    }
}
