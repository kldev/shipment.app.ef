using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Shipment.Application.Common;
using Shipment.Application.Crm;
using Shipment.Application.Http;
using Shipment.Domain.Dispatch;
using Shipment.Persistence;

namespace Shipment.Application.Dispatch;

public sealed record FoundShipmentRow(
    Guid Id,
    string Code,
    ShipmentStatus Status,
    string OrderCode,
    string CustomerName
);

/// <summary>Shipments by their code, their order or their customer, newest first, ended ones included.</summary>
public static class SearchShipments
{
    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapGet(ApiRoutes.ShipmentSearch, Endpoint)
            .WithName("Search shipments")
            .WithSummary(
                "Shipments by code, order code or customer (name, e-mail, phone), newest first, at most 5"
            );

    private static Task<IReadOnlyList<FoundShipmentRow>> Endpoint(
        string? text,
        Handler handler,
        CancellationToken ct
    ) => handler.Handle(text, ct);

    public sealed class Handler(IDbContextFactory<ShipmentDbContext> factory) : IHandler
    {
        public async Task<IReadOnlyList<FoundShipmentRow>> Handle(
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
                .Shipments.Where(s =>
                    EF.Functions.ILike(s.Code, pattern, SearchTerm.Escape)
                    || EF.Functions.ILike(s.OrderCode, pattern, SearchTerm.Escape)
                    || customers.Contains(s.CustomerId)
                )
                .OrderByDescending(s => s.CreatedAt)
                .ThenBy(s => s.Id)
                .Take(SearchTerm.Take)
                .Select(s => new FoundShipmentRow(
                    s.Id,
                    s.Code,
                    s.Status,
                    s.OrderCode,
                    s.CustomerName
                ))
                .ToListAsync(ct);
        }
    }
}
