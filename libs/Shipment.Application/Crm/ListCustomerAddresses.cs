using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Shipment.Application.Common;
using Shipment.Application.Http;
using Shipment.Persistence;

namespace Shipment.Application.Crm;

public sealed record CustomerAddressRow(
    Guid Id,
    Guid CustomerId,
    string CustomerName,
    string Label,
    string AddressLine,
    string City,
    string Postcode,
    decimal Latitude,
    decimal Longitude,
    string? Notes,
    bool IsDefault,
    DateTimeOffset CreatedAt,
    uint RowVersion
);

public static class ListCustomerAddresses
{
    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapGet(ApiRoutes.CustomerAddresses, Endpoint)
            .WithName("Get customer addresses")
            .WithSummary("A customer's delivery addresses, the default first");

    private static Task<IReadOnlyList<CustomerAddressRow>> Endpoint(
        Guid customerId,
        bool? isDefault,
        Handler handler,
        CancellationToken ct
    ) => handler.Handle(customerId, isDefault, ct);

    public sealed class Handler(IDbContextFactory<ShipmentDbContext> factory) : IHandler
    {
        public async Task<IReadOnlyList<CustomerAddressRow>> Handle(
            Guid? customerId = null,
            bool? isDefault = null,
            CancellationToken ct = default
        )
        {
            await using var db = await factory.CreateDbContextAsync(ct);
            return await db
                .CustomerAddresses.WhereIf(customerId is not null, a => a.CustomerId == customerId)
                .WhereIf(isDefault is not null, a => a.IsDefault == isDefault)
                .OrderByDescending(a => a.IsDefault)
                .ThenBy(a => a.Label)
                .Take(Lists.Max)
                .Select(a => new CustomerAddressRow(
                    a.Id,
                    a.CustomerId,
                    // ReSharper disable once AccessToDisposedClosure - an expression tree, translated to SQL before the context is disposed
                    db.Customers.Where(c => c.Id == a.CustomerId)
                        .Select(c => c.DisplayName)
                        .First(),
                    a.Label,
                    a.AddressLine,
                    a.City,
                    a.Postcode,
                    a.Latitude,
                    a.Longitude,
                    a.Notes,
                    a.IsDefault,
                    a.CreatedAt,
                    a.Version
                ))
                .ToListAsync(ct);
        }
    }
}
