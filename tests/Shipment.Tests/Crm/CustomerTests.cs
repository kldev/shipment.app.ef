using Shipment.Application.Crm;
using Shipment.Application.Http;
using Shipment.Tests.Scenarios;
using Shipment.Tests.Support;
using static System.Net.HttpStatusCode;

namespace Shipment.Tests.Crm;

/// <summary>Customers and their unique e-mail (spec 001).</summary>
[Trait("verify", "crm")]
[Collection(ApiCollection.Name)]
public sealed class CustomerTests(ApiFixture api)
{
    private static readonly Cases<(CreateCustomer.Command Body, string Message)> Refused = new()
    {
        ["no id"] = (Valid.Customer() with { Id = Guid.Empty }, "Customer id is required"),
        ["no name"] = (Valid.Customer() with { DisplayName = " " }, "Customer name is required"),
        ["an e-mail that is none"] = (
            Valid.Customer() with
            {
                Email = "not-an-email",
            },
            "Enter a valid e-mail address"
        ),
        ["a phone in words"] = (
            Valid.Customer() with
            {
                Phone = "call me maybe",
            },
            "Phone may contain digits"
        ),
    };

    public static TheoryData<string> RefusedNames => Refused.Names;

    [Fact]
    public async Task The_same_create_again_answers_the_same_version()
    {
        var admin = await api.AsAsync(ApiFixture.Admin);
        var customer = Valid.Customer();

        var created = await admin.PostAsync(ApiRoutes.Customers, customer);

        Assert.Equal(created, await admin.PostAsync(ApiRoutes.Customers, customer));
    }

    [Theory]
    [MemberData(nameof(RefusedNames))]
    public async Task A_customer_is_refused_with(string mistake)
    {
        var admin = await api.AsAsync(ApiFixture.Admin);
        var (body, message) = Refused[mistake];

        await admin.PostRefusedAsync(ApiRoutes.Customers, body, BadRequest, message);
    }

    [Fact]
    public async Task An_email_belongs_to_one_customer_whatever_its_case_also_on_edit()
    {
        const string taken = "Another customer already uses this e-mail";
        var admin = await api.AsAsync(ApiFixture.Admin);
        var first = Valid.Customer();
        await admin.PostAsync(
            ApiRoutes.Customers,
            first with
            {
                Email = first.Email.ToUpperInvariant(),
            }
        );
        Assert.Equal(first.Email, (await ReadAsync(admin, first.Id)).Email);

        await admin.PostRefusedAsync(
            ApiRoutes.Customers,
            Valid.Customer() with
            {
                Email = first.Email,
            },
            Conflict,
            taken
        );
        var (_, second) = await CreateAsync();
        await admin.PutRefusedAsync(
            ApiRoutes.Customer.With(second.Id),
            second.Edit() with
            {
                Email = first.Email,
            },
            Conflict,
            taken
        );
    }

    [Fact]
    public async Task An_edit_that_changes_nothing_keeps_the_version()
    {
        var (admin, customer) = await CreateAsync();

        Assert.Equal(
            customer.RowVersion,
            await admin.PutAsync(ApiRoutes.Customer.With(customer.Id), customer.Edit())
        );
    }

    [Fact]
    public async Task An_edit_changes_the_version_and_the_old_one_is_a_conflict()
    {
        var (admin, customer) = await CreateAsync();
        var route = ApiRoutes.Customer.With(customer.Id);

        var version = await admin.PutAsync(
            route,
            customer.Edit() with
            {
                DisplayName = "Ola Test-Nowak",
            }
        );

        Assert.NotEqual(customer.RowVersion, version);
        Assert.Equal("Ola Test-Nowak", (await ReadAsync(admin, customer.Id)).DisplayName);
        await admin.PutRefusedAsync(
            route,
            customer.Edit(),
            Conflict,
            "was changed by someone else"
        );
    }

    [Fact]
    public async Task An_unknown_customer_is_not_found()
    {
        var (admin, customer) = await CreateAsync();

        await admin.PutRefusedAsync(
            ApiRoutes.Customer.With(Guid.CreateVersion7()),
            customer.Edit() with
            {
                Email = "nobody@example.com",
            },
            NotFound,
            "Customer not found"
        );
    }

    private async Task<(HttpClient Admin, CustomerRow Customer)> CreateAsync()
    {
        var admin = await api.AsAsync(ApiFixture.Admin);
        var customer = Valid.Customer();
        await admin.PostAsync(ApiRoutes.Customers, customer);
        return (admin, await ReadAsync(admin, customer.Id));
    }

    private static Task<CustomerRow> ReadAsync(HttpClient admin, Guid id) =>
        admin.ReadAsync<CustomerRow>(ApiRoutes.Customer.With(id));
}
