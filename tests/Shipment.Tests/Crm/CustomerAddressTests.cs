using System.Net;
using Shipment.Application.Crm;
using Shipment.Application.Http;
using Shipment.Tests.Scenarios;
using Shipment.Tests.Support;
using static System.Net.HttpStatusCode;

namespace Shipment.Tests.Crm;

/// <summary>A customer's delivery addresses: exactly one of them is the default (spec 001).</summary>
[Trait("verify", "crm")]
[Collection(ApiCollection.Name)]
public sealed class CustomerAddressTests(ApiFixture api)
{
    [Fact]
    public async Task An_address_is_created_with_201_and_its_location()
    {
        var (admin, _, route) = await CustomerAsync();
        var address = Valid.Address();

        var response = await admin.PostRawAsync(route, address);

        Assert.Equal(Created, response.StatusCode);
        Assert.Equal(
            ApiRoutes.CustomerAddress.With(address.Id),
            response.Headers.Location?.OriginalString
        );
    }

    [Fact]
    public async Task The_same_create_again_answers_the_same_version()
    {
        var (admin, _, route) = await CustomerAsync();
        var address = Valid.Address();

        var created = await admin.PostAsync(route, address);

        // The first address took the default flag, which it did not ask for: still the same request.
        Assert.Equal(created, await admin.PostAsync(route, address));
        Assert.Single(await ListAsync(admin, route));
    }

    [Fact]
    public async Task A_retry_with_more_decimals_than_stored_is_the_same_address()
    {
        // Coordinates are numeric(9,6): rounded to 6 places before comparing.
        var (admin, _, route) = await CustomerAsync();
        var address = Valid.Address() with { Latitude = 50.07001234m };

        var created = await admin.PostAsync(route, address);

        Assert.Equal(created, await admin.PostAsync(route, address));
        Assert.Equal(50.070012m, Assert.Single(await ListAsync(admin, route)).Latitude);
    }

    [Fact]
    public async Task An_id_belongs_to_one_address_of_one_customer()
    {
        var (admin, _, route) = await CustomerAsync();
        var (_, _, otherCustomersRoute) = await CustomerAsync();
        var address = Valid.Address();
        await admin.PostAsync(route, address);

        await admin.PostRefusedAsync(
            route,
            address with
            {
                Label = "Office",
            },
            Conflict,
            "already used"
        );
        await admin.PostRefusedAsync(otherCustomersRoute, address, Conflict, "already used");
    }

    [Fact]
    public async Task The_first_address_is_the_default_until_another_one_takes_the_flag()
    {
        var (admin, customerId, route) = await CustomerAsync();
        var home = Valid.Address();
        var office = Valid.Address() with { Label = "Office", IsDefault = true };

        await admin.PostAsync(route, home);
        Assert.Equal([home.Id], await DefaultsAsync(admin, route));
        await admin.PostAsync(route, office);
        Assert.Equal([office.Id], await DefaultsAsync(admin, route));

        Assert.Equal(2, (await ListAsync(admin, route)).Count);
        Assert.Equal(
            office.Id,
            Assert.Single(await ListAsync(admin, $"{route}?isDefault=true")).Id
        );
        var customer = await admin.ReadAsync<CustomerRow>(ApiRoutes.Customer.With(customerId));
        Assert.Equal(2, customer.AddressCount);
        Assert.Equal("Kraków", customer.DefaultCity);
    }

    [Fact]
    public async Task An_edit_moves_the_default_flag_but_never_unsets_it()
    {
        var (admin, route, home, office) = await HomeAndOfficeAsync();
        var officeRoute = ApiRoutes.CustomerAddress.With(office.Id);
        Assert.Equal([home.Id], await DefaultsAsync(admin, route));

        var version = await admin.PutAsync(officeRoute, office.Edit() with { IsDefault = true });
        Assert.NotEqual(office.RowVersion, version);
        Assert.Equal([office.Id], await DefaultsAsync(admin, route));

        // "Not default" on the default: another address must take it, until then it stays.
        await admin.PutAsync(
            officeRoute,
            office.Edit() with
            {
                Label = "Office (2)",
                IsDefault = false,
                RowVersion = version,
            }
        );
        Assert.Equal([office.Id], await DefaultsAsync(admin, route));
    }

    [Fact]
    public async Task An_edit_that_changes_nothing_keeps_the_version()
    {
        var (admin, _, _, office) = await HomeAndOfficeAsync();

        Assert.Equal(
            office.RowVersion,
            await admin.PutAsync(ApiRoutes.CustomerAddress.With(office.Id), office.Edit())
        );
    }

    [Fact]
    public async Task An_edit_with_a_stale_version_is_a_conflict()
    {
        var (admin, _, _, office) = await HomeAndOfficeAsync();
        var route = ApiRoutes.CustomerAddress.With(office.Id);
        await admin.PutAsync(route, office.Edit() with { Label = "Office (2)" });

        await admin.PutRefusedAsync(route, office.Edit(), Conflict, "was changed by someone else");
    }

    [Fact]
    public async Task An_address_needs_a_label()
    {
        var (admin, route, home, _) = await HomeAndOfficeAsync();

        await admin.PostRefusedAsync(
            route,
            Valid.Address() with
            {
                Label = " ",
            },
            BadRequest,
            "Give the address a label"
        );
        await admin.PutRefusedAsync(
            ApiRoutes.CustomerAddress.With(home.Id),
            home.Edit() with
            {
                Label = " ",
            },
            BadRequest,
            "Give the address a label"
        );
    }

    [Fact]
    public async Task An_unknown_customer_or_address_is_not_found()
    {
        var (admin, _, home, _) = await HomeAndOfficeAsync();

        await admin.PostRefusedAsync(
            ApiRoutes.CustomerAddresses.With(Guid.CreateVersion7()),
            Valid.Address(),
            NotFound,
            "Customer not found"
        );
        await admin.PutRefusedAsync(
            ApiRoutes.CustomerAddress.With(Guid.CreateVersion7()),
            home.Edit(),
            NotFound,
            "Address not found"
        );
    }

    [Theory]
    [InlineData(false)] // the customer has no address yet: both would become the default
    [InlineData(true)] // it has one, and both new ones ask for the flag
    public async Task Two_new_addresses_at_once_leave_exactly_one_default(bool hasAddress)
    {
        var (admin, _, route) = await CustomerAsync();
        if (hasAddress)
            await admin.PostAsync(route, Valid.Address());

        var statuses = await ApiCalls.RaceAsync(
            () => admin.PostRawAsync(route, Valid.Address() with { IsDefault = hasAddress }),
            () => admin.PostRawAsync(route, Valid.Address() with { IsDefault = hasAddress })
        );

        Assert.Contains(Created, statuses);
        Assert.All(statuses, s => Assert.True(s is Created or HttpStatusCode.Conflict, $"{s}"));
        Assert.Single(await DefaultsAsync(admin, route));
    }

    /// <summary>A customer without an address, and the route of their addresses.</summary>
    private async Task<(HttpClient Admin, Guid CustomerId, string Route)> CustomerAsync()
    {
        var admin = await api.AsAsync(ApiFixture.Admin);
        var customer = Valid.Customer();
        await admin.PostAsync(ApiRoutes.Customers, customer);
        return (admin, customer.Id, ApiRoutes.CustomerAddresses.With(customer.Id));
    }

    /// <summary>A customer with two addresses; home is the default.</summary>
    private async Task<(
        HttpClient Admin,
        string Route,
        CustomerAddressRow Home,
        CustomerAddressRow Office
    )> HomeAndOfficeAsync()
    {
        var (admin, _, route) = await CustomerAsync();
        await admin.PostAsync(route, Valid.Address());
        await admin.PostAsync(route, Valid.Address() with { Label = "Office" });
        var rows = await ListAsync(admin, route);
        return (
            admin,
            route,
            rows.Single(a => a.Label == "Home"),
            rows.Single(a => a.Label == "Office")
        );
    }

    private static Task<List<CustomerAddressRow>> ListAsync(HttpClient admin, string route) =>
        admin.ListAsync<CustomerAddressRow>(route);

    private static async Task<List<Guid>> DefaultsAsync(HttpClient admin, string route) =>
        (await ListAsync(admin, route)).Where(a => a.IsDefault).Select(a => a.Id).ToList();
}
