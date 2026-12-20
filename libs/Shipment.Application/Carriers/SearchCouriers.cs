using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Shipment.Application.Common;
using Shipment.Application.Http;
using Shipment.Domain.Carriers;
using Shipment.Persistence;

namespace Shipment.Application.Carriers;

public sealed record FoundCourierRow(
    Guid Id,
    string DisplayName,
    string Phone,
    string VehicleType,
    string? VehiclePlate,
    ShiftStatus ShiftStatus
);

/// <summary>Couriers by name, phone or registration plate.</summary>
public static class SearchCouriers
{
    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapGet(ApiRoutes.CourierSearch, Endpoint)
            .WithName("Search couriers")
            .WithSummary("Couriers by name, phone or registration plate, at most 5");

    private static Task<IReadOnlyList<FoundCourierRow>> Endpoint(
        string? text,
        Handler handler,
        CancellationToken ct
    ) => handler.Handle(text, ct);

    public sealed class Handler(IDbContextFactory<ShipmentDbContext> factory) : IHandler
    {
        public async Task<IReadOnlyList<FoundCourierRow>> Handle(
            string? text,
            CancellationToken ct = default
        )
        {
            if (SearchTerm.Parse(text) is not { } term)
                return [];
            var pattern = term.Pattern;
            // Plates are stored without spaces.
            var plate = pattern.Replace(" ", "");
            await using var db = await factory.CreateDbContextAsync(ct);
            var digits = term.Digits;
            return await db
                .Couriers.Where(c =>
                    EF.Functions.ILike(
                        EF.Functions.Unaccent(c.DisplayName),
                        EF.Functions.Unaccent(pattern),
                        SearchTerm.Escape
                    )
                    || c.VehiclePlate != null
                        && EF.Functions.ILike(c.VehiclePlate, plate, SearchTerm.Escape)
                    || digits != null
                        && c.Phone.Replace(" ", "")
                            .Replace("-", "")
                            .Replace("(", "")
                            .Replace(")", "")
                            .Contains(digits)
                )
                .OrderBy(c => c.DisplayName)
                .ThenBy(c => c.Id)
                .Take(SearchTerm.Take)
                .Select(c => new FoundCourierRow(
                    c.Id,
                    c.DisplayName,
                    c.Phone,
                    c.VehicleType,
                    c.VehiclePlate,
                    c.ShiftStatus
                ))
                .ToListAsync(ct);
        }
    }
}
