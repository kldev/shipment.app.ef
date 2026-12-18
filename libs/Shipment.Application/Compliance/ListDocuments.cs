using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Shipment.Application.Common;
using Shipment.Application.Http;
using Shipment.Domain.Common;
using Shipment.Domain.Compliance;
using Shipment.Persistence;

namespace Shipment.Application.Compliance;

public sealed record DocumentRow(
    Guid Id,
    Guid CourierId,
    string CourierName,
    DocumentKind Kind,
    string Number,
    DateOnly ValidUntil,
    int DaysLeft,
    DocumentState State,
    DateTimeOffset? VerifiedAt,
    DateTimeOffset CreatedAt,
    uint RowVersion
);

public static class ListDocuments
{
    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapGet(ApiRoutes.CourierDocuments, Endpoint)
            .WithName("Get courier documents")
            .WithSummary("Documents with their state on today's date (Europe/Warsaw)");

    private static Task<IReadOnlyList<DocumentRow>> Endpoint(
        Guid? courierId,
        Wire<DocumentKind>? kind,
        Wire<DocumentState>? state,
        Handler handler,
        CancellationToken ct
    ) => handler.Handle(courierId, kind?.Value, state?.Value, ct);

    public sealed class Handler(IDbContextFactory<ShipmentDbContext> factory, TimeProvider time)
        : IHandler
    {
        public async Task<IReadOnlyList<DocumentRow>> Handle(
            Guid? courierId = null,
            DocumentKind? kind = null,
            DocumentState? state = null,
            CancellationToken ct = default
        )
        {
            var today = OperatorTime.Today(time.GetUtcNow());
            await using var db = await factory.CreateDbContextAsync(ct);
            var documents = db.CourierDocuments.AsQueryable();
            if (courierId is { } courier)
                documents = documents.Where(d => d.CourierId == courier);
            if (kind is { } wanted)
                documents = documents.Where(d => d.Kind == wanted);
            var rows = await documents
                .Join(db.Couriers, d => d.CourierId, c => c.Id, (d, c) => new { d, c.DisplayName })
                .OrderBy(x => x.d.ValidUntil)
                .Select(x => new
                {
                    x.d.Id,
                    x.d.CourierId,
                    x.DisplayName,
                    x.d.Kind,
                    x.d.Number,
                    x.d.ValidUntil,
                    x.d.VerifiedAt,
                    x.d.CreatedAt,
                    x.d.Version,
                })
                .ToListAsync(ct);
            return rows.Select(r => new DocumentRow(
                    r.Id,
                    r.CourierId,
                    r.DisplayName,
                    r.Kind,
                    r.Number,
                    r.ValidUntil,
                    r.ValidUntil.DayNumber - today.DayNumber,
                    CourierDocument.StateOf(r.ValidUntil, r.VerifiedAt is not null, today),
                    r.VerifiedAt,
                    r.CreatedAt,
                    r.Version
                ))
                .Where(r => state is null || r.State == state)
                .ToList();
        }
    }
}
