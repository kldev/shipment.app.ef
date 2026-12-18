using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Shipment.Application.Common;
using Shipment.Application.Http;
using Shipment.Domain.Common;
using Shipment.Persistence;

namespace Shipment.Application.Compliance;

/// <summary>An admin saw it; it counts while valid. A document renewed meanwhile must be looked at again (409).</summary>
public static class VerifyDocument
{
    public sealed record Command(Guid Id, uint RowVersion);

    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapPost(ApiRoutes.CourierDocumentVerify, Endpoint)
            .WithName("Verify courier document")
            .WithSummary("Confirm a document was seen; it then counts while valid")
            .ProducesRefusals();

    private static async Task<Results<Ok<Saved>, ProblemHttpResult>> Endpoint(
        Guid documentId,
        VersionOf request,
        Handler handler,
        CancellationToken ct
    ) =>
        ApiResults.Ok(
            (await handler.Handle(new Command(documentId, request.RowVersion), ct)).AsSaved()
        );

    public sealed class Handler(
        IDbContextFactory<ShipmentDbContext> factory,
        TimeProvider time,
        ICurrentActor actor
    ) : IHandler
    {
        private const string DocumentName = "Document";

        public async Task<Result<uint>> Handle(Command command, CancellationToken ct = default)
        {
            await using var db = await factory.CreateDbContextAsync(ct);
            var document = await db.CourierDocuments.FindAsync([command.Id], ct);
            if (document is null)
                return Error.NotFound("Document not found.");
            if (!db.Expect(document, command.RowVersion))
                return Error.Conflict(
                    "Document was changed by someone else. Reload it and look at it again."
                );
            if (!document.Verify(actor.UserId, time.GetUtcNow()))
                return document.Version;
            return await db.SaveAsync(DocumentName, ct) is { Error: { } error }
                ? error
                : document.Version;
        }
    }
}
