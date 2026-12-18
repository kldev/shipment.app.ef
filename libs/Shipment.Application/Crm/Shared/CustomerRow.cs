using Shipment.Domain.Crm;

namespace Shipment.Application.Crm;

public sealed record CustomerRow(
    Guid Id,
    string DisplayName,
    string Email,
    string? Phone,
    int AddressCount,
    string? DefaultCity,
    DateTimeOffset CreatedAt,
    uint RowVersion
);

internal static class CustomerRows
{
    extension(IQueryable<Customer> customers)
    {
        public IQueryable<CustomerRow> ToRows() =>
            customers.Select(c => new CustomerRow(
                c.Id,
                c.DisplayName,
                c.Email,
                c.Phone,
                c.Addresses.Count,
                c.Addresses.Where(a => a.IsDefault).Select(a => a.City).FirstOrDefault(),
                c.CreatedAt,
                c.Version
            ));
    }
}
