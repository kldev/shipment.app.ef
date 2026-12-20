using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Shipment.Application.Common;
using Shipment.Application.Crm;
using Shipment.Application.Http;
using Shipment.Domain.Ordering;
using Shipment.Persistence;

namespace Shipment.Application.Ordering;

public sealed record FoundOrderRow(
    Guid Id,
    string Code,
    OrderStatus Status,
    string CustomerName,
    string PartnerName,
    DateTimeOffset PlacedAt
);

/// <summary>Orders by their code or their customer, newest first, ended ones included.</summary>
public static class SearchOrders
{
    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapGet(ApiRoutes.OrderSearch, Endpoint)
            .WithName("Search orders")
            .WithSummary(
                "Orders by code or by customer (name, e-mail, phone), newest first, at most 5"
            );

    private static Task<IReadOnlyList<FoundOrderRow>> Endpoint(
        string? text,
        Handler handler,
        CancellationToken ct
    ) => handler.Handle(text, ct);

    public sealed class Handler(IDbContextFactory<ShipmentDbContext> factory) : IHandler
    {
        public async Task<IReadOnlyList<FoundOrderRow>> Handle(
            string? text,
            CancellationToken ct = default
        )
        {
            if (SearchTerm.Parse(text) is not { } term)
                return [];
            var pattern = term.Pattern;
            await using var db = await factory.CreateDbContextAsync(ct);
            var customers = db.Customers.Matching(term).Select(c => c.Id);
            return await db
                .Orders.Where(o =>
                    EF.Functions.ILike(o.Code, pattern, SearchTerm.Escape)
                    || customers.Contains(o.CustomerId)
                )
                .OrderByDescending(o => o.PlacedAt)
                .ThenBy(o => o.Id)
                .Take(SearchTerm.Take)
                .Select(o => new FoundOrderRow(
                    o.Id,
                    o.Code,
                    o.Status,
                    o.CustomerName,
                    o.PartnerName,
                    o.PlacedAt
                ))
                .ToListAsync(ct);
        }
    }
}
