using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Shipment.Application.Common;
using Shipment.Application.Http;
using Shipment.Domain.Crm;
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
            var addresses = db.CustomerAddresses.AsQueryable();
            if (customerId is { } customer)
                addresses = addresses.Where(a => a.CustomerId == customer);
            if (isDefault is { } flag)
                addresses = addresses.Where(a => a.IsDefault == flag);
            return await Rows(
                    db,
                    addresses
                        .OrderByDescending(a => a.IsDefault)
                        .ThenBy(a => a.Label)
                        .Take(Lists.Max)
                )
                .ToListAsync(ct);
        }

        private static IQueryable<CustomerAddressRow> Rows(
            ShipmentDbContext db,
            IQueryable<CustomerAddress> addresses
        ) =>
            addresses.Select(a => new CustomerAddressRow(
                a.Id,
                a.CustomerId,
                db.Customers.Where(c => c.Id == a.CustomerId).Select(c => c.DisplayName).First(),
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
            ));
    }
}
