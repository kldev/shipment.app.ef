using Shipment.Application.Crm;
using Shipment.Application.Http;
using Shipment.Tests.Support;

namespace Shipment.Tests.Scenarios;

/// <summary>A customer with one address.</summary>
internal sealed record TestCustomer(Guid Id, string Email, Guid AddressId)
{
    public static async Task<TestCustomer> CreateAsync(
        HttpClient admin,
        CreateCustomerAddress.Request? address = null
    )
    {
        var customer = Valid.Customer();
        address ??= Valid.Address();
        await admin.PostAsync(ApiRoutes.Customers, customer);
        await admin.PostAsync(ApiRoutes.CustomerAddresses.With(customer.Id), address);
        return new TestCustomer(customer.Id, customer.Email, address.Id);
    }
}
