using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Shipment.Application.Common;
using Shipment.Application.Http;
using Shipment.Persistence;

namespace Shipment.Application.Crm;

public sealed record FoundCustomerRow(Guid Id, string DisplayName, string Email, string? Phone);

/// <summary>Customers by name, e-mail or phone.</summary>
public static class SearchCustomers
{
    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapGet(ApiRoutes.CustomerSearch, Endpoint)
            .WithName("Search customers")
            .WithSummary("Customers by name, e-mail or phone, at most 5");

    private static Task<IReadOnlyList<FoundCustomerRow>> Endpoint(
        string? text,
        Handler handler,
        CancellationToken ct
    ) => handler.Handle(text, ct);

    public sealed class Handler(IDbContextFactory<ShipmentDbContext> factory) : IHandler
    {
        public async Task<IReadOnlyList<FoundCustomerRow>> Handle(
            string? text,
            CancellationToken ct = default
        )
        {
            if (SearchTerm.Parse(text) is not { } term)
                return [];
            await using var db = await factory.CreateDbContextAsync(ct);
            return await db
                .Customers.Matching(term)
                .OrderBy(c => c.DisplayName)
                .ThenBy(c => c.Id)
                .Take(SearchTerm.Take)
                .Select(c => new FoundCustomerRow(c.Id, c.DisplayName, c.Email, c.Phone))
                .ToListAsync(ct);
        }
    }
}
