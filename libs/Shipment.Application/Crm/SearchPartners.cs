using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Shipment.Application.Common;
using Shipment.Application.Http;
using Shipment.Domain.Crm;
using Shipment.Persistence;

namespace Shipment.Application.Crm;

public sealed record FoundPartnerRow(Guid Id, string Code, string Name, PartnerKind Kind);

/// <summary>Partners by name or code.</summary>
public static class SearchPartners
{
    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapGet(ApiRoutes.PartnerSearch, Endpoint)
            .WithName("Search partners")
            .WithSummary("Partners by name or code, at most 5");

    private static Task<IReadOnlyList<FoundPartnerRow>> Endpoint(
        string? text,
        Handler handler,
        CancellationToken ct
    ) => handler.Handle(text, ct);

    public sealed class Handler(IDbContextFactory<ShipmentDbContext> factory) : IHandler
    {
        public async Task<IReadOnlyList<FoundPartnerRow>> Handle(
            string? text,
            CancellationToken ct = default
        )
        {
            if (SearchTerm.Parse(text) is not { } term)
                return [];
            var pattern = term.Pattern;
            await using var db = await factory.CreateDbContextAsync(ct);
            return await db
                .Partners.Where(p =>
                    EF.Functions.ILike(
                        EF.Functions.Unaccent(p.Name),
                        EF.Functions.Unaccent(pattern),
                        SearchTerm.Escape
                    ) || EF.Functions.ILike(p.Code, pattern, SearchTerm.Escape)
                )
                .OrderBy(p => p.Name)
                .ThenBy(p => p.Id)
                .Take(SearchTerm.Take)
                .Select(p => new FoundPartnerRow(p.Id, p.Code, p.Name, p.Kind))
                .ToListAsync(ct);
        }
    }
}
