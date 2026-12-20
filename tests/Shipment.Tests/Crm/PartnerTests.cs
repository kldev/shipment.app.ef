using Shipment.Application.Crm;
using Shipment.Application.Http;
using Shipment.Domain.Crm;
using Shipment.Tests.Scenarios;
using Shipment.Tests.Support;
using static System.Net.HttpStatusCode;

namespace Shipment.Tests.Crm;

/// <summary>Partners: creating, editing, what is refused and who is written down as the author (spec 001).</summary>
[Trait("verify", "crm")]
[Collection(ApiCollection.Name)]
public sealed class PartnerTests(ApiFixture api)
{
    private static readonly Cases<(object Body, string Message)> Refused = new()
    {
        ["no name"] = (Valid.Partner() with { Name = " " }, "Partner name is required"),
        ["a one-letter code"] = (
            Valid.Partner() with
            {
                Code = "x",
            },
            "Partner code must be 2 to 12 letters or digits"
        ),
        ["commission over 50 %"] = (
            Valid.Partner() with
            {
                CommissionBps = 6000,
            },
            "Commission must be between 0 and 50 %"
        ),
        ["no id"] = (
            new
            {
                code = Valid.NewCode(),
                name = "No id",
                kind = "shop",
                commissionBps = 100,
            },
            "Partner id is required"
        ),
        ["a name longer than its column"] = (
            Valid.Partner() with
            {
                Name = new string('x', 201),
            },
            "longer than its field allows"
        ),
    };

    public static TheoryData<string> RefusedNames => Refused.Names;

    [Fact]
    public async Task The_same_create_again_answers_the_same_version()
    {
        var admin = await api.AsAsync(ApiFixture.Admin);
        var partner = Valid.Partner();

        var created = await admin.PostAsync(ApiRoutes.Partners, partner);

        Assert.Equal(created, await admin.PostAsync(ApiRoutes.Partners, partner));
    }

    [Fact]
    public async Task The_same_create_sent_twice_at_once_makes_one_partner()
    {
        var admin = await api.AsAsync(ApiFixture.Admin);
        var partner = Valid.Partner();

        var statuses = await ApiCalls.RaceAsync(
            () => admin.PostRawAsync(ApiRoutes.Partners, partner),
            () => admin.PostRawAsync(ApiRoutes.Partners, partner)
        );

        Assert.Equal([Created, Created], statuses);
        Assert.Equal(
            1L,
            await api.ScalarAsync<long>(
                $"SELECT count(*) FROM crm.partners WHERE id = '{partner.Id}'"
            )
        );
    }

    [Fact]
    public async Task An_id_and_a_code_belong_to_one_partner()
    {
        var (admin, partner) = await CreateAsync();

        await admin.PostRefusedAsync(
            ApiRoutes.Partners,
            new CreatePartner.Command(
                partner.Id,
                partner.Code,
                "Someone Else",
                partner.Kind,
                partner.CommissionBps
            ),
            Conflict,
            "already used by another partner"
        );
        await admin.PostRefusedAsync(
            ApiRoutes.Partners,
            Valid.Partner() with
            {
                Code = partner.Code,
            },
            Conflict,
            "Another partner already uses this code"
        );
    }

    [Theory]
    [MemberData(nameof(RefusedNames))]
    public async Task A_partner_is_refused_with(string mistake)
    {
        var admin = await api.AsAsync(ApiFixture.Admin);
        var (body, message) = Refused[mistake];

        await admin.PostRefusedAsync(ApiRoutes.Partners, body, BadRequest, message);
    }

    [Fact]
    public async Task An_unknown_kind_or_status_does_not_bind()
    {
        var (admin, partner) = await CreateAsync();

        var kind = await admin.PostRawAsync(
            ApiRoutes.Partners,
            ApiCalls.JsonWith(Valid.Partner(), "kind", "bakery")
        );
        var status = await admin.PutRawAsync(
            ApiRoutes.Partner.With(partner.Id),
            ApiCalls.JsonWith(partner.Edit(), "status", "gone")
        );

        Assert.Equal(BadRequest, kind.StatusCode);
        Assert.Equal(BadRequest, status.StatusCode);
    }

    [Fact]
    public async Task An_edit_changes_the_partner_and_its_version()
    {
        var (admin, partner) = await CreateAsync();
        var edit = partner.Edit() with { CommissionBps = 1200, Status = PartnerStatus.Paused };

        var version = await admin.PutAsync(ApiRoutes.Partner.With(partner.Id), edit);

        Assert.NotEqual(partner.RowVersion, version);
        var read = await ReadAsync(admin, partner.Id);
        Assert.Equal(1200, read.CommissionBps);
        Assert.Equal(PartnerStatus.Paused, read.Status);
        Assert.Equal(version, read.RowVersion);
    }

    [Fact]
    public async Task An_edit_that_changes_nothing_keeps_the_version()
    {
        var (admin, partner) = await CreateAsync();

        Assert.Equal(
            partner.RowVersion,
            await admin.PutAsync(ApiRoutes.Partner.With(partner.Id), partner.Edit())
        );
    }

    [Fact]
    public async Task An_edit_with_a_stale_version_is_a_conflict()
    {
        var (admin, partner) = await CreateAsync();
        var route = ApiRoutes.Partner.With(partner.Id);
        await admin.PutAsync(route, partner.Edit() with { Name = "First edit" });

        await admin.PutRefusedAsync(
            route,
            partner.Edit() with
            {
                Name = "Second edit",
            },
            Conflict,
            "was changed by someone else"
        );
    }

    [Fact]
    public async Task Two_edits_with_the_same_version_at_once_one_wins()
    {
        var (admin, partner) = await CreateAsync();
        var route = ApiRoutes.Partner.With(partner.Id);

        var statuses = await ApiCalls.RaceAsync(
            () => admin.PutRawAsync(route, partner.Edit() with { Name = "Edit A" }),
            () => admin.PutRawAsync(route, partner.Edit() with { Name = "Edit B" })
        );

        Assert.Equal([OK, Conflict], statuses);
        Assert.Contains((await ReadAsync(admin, partner.Id)).Name, new[] { "Edit A", "Edit B" });
    }

    [Fact]
    public async Task An_edit_cannot_take_another_partners_code()
    {
        var (admin, partner) = await CreateAsync();
        var (_, other) = await CreateAsync();

        await admin.PutRefusedAsync(
            ApiRoutes.Partner.With(partner.Id),
            partner.Edit() with
            {
                Code = other.Code,
            },
            Conflict,
            "Another partner already uses this code"
        );
    }

    [Fact]
    public async Task An_unknown_partner_is_not_found()
    {
        var (admin, partner) = await CreateAsync();
        var unknown = ApiRoutes.Partner.With(Guid.CreateVersion7());

        Assert.Equal(NotFound, await admin.StatusAsync(unknown));
        await admin.PutRefusedAsync(
            unknown,
            partner.Edit() with
            {
                Code = Valid.NewCode(),
            },
            NotFound,
            "Partner not found"
        );
    }

    [Fact]
    public async Task A_write_is_signed_by_the_user_who_made_it()
    {
        var username = await api.AddAdminAsync($"editor.{Guid.NewGuid():N}"[..20], "Editor");
        var editorId = await api.ScalarAsync<Guid>(
            $"SELECT id FROM identity.users WHERE username = '{username}'"
        );
        var (_, partner) = await CreateAsync();
        Assert.Equal(ApiFixture.AdminId, await SignedByAsync("created_by"));
        Assert.Equal(ApiFixture.AdminId, await SignedByAsync("modified_by"));

        var editor = await api.AsAsync(username);
        await editor.PutAsync(
            ApiRoutes.Partner.With(partner.Id),
            partner.Edit() with
            {
                Name = "Renamed by the editor",
            }
        );

        Assert.Equal(ApiFixture.AdminId, await SignedByAsync("created_by"));
        Assert.Equal(editorId, await SignedByAsync("modified_by"));
        Assert.True(
            await api.ScalarAsync<bool>(
                $"SELECT modified_at > created_at FROM crm.partners WHERE id = '{partner.Id}'"
            )
        );

        Task<Guid> SignedByAsync(string column) =>
            api.ScalarAsync<Guid>($"SELECT {column} FROM crm.partners WHERE id = '{partner.Id}'");
    }

    private async Task<(HttpClient Admin, PartnerRow Partner)> CreateAsync()
    {
        var admin = await api.AsAsync(ApiFixture.Admin);
        var partner = Valid.Partner();
        await admin.PostAsync(ApiRoutes.Partners, partner);
        return (admin, await ReadAsync(admin, partner.Id));
    }

    private static Task<PartnerRow> ReadAsync(HttpClient admin, Guid id) =>
        admin.ReadAsync<PartnerRow>(ApiRoutes.Partner.With(id));
}
