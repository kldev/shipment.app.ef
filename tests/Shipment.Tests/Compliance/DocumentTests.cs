using Shipment.Application.Compliance;
using Shipment.Application.Http;
using Shipment.Domain.Compliance;
using Shipment.Tests.Scenarios;
using Shipment.Tests.Support;
using static System.Net.HttpStatusCode;

namespace Shipment.Tests.Compliance;

/// <summary>Courier documents: recording, verifying and renewing them (spec 002).</summary>
[Trait("verify", "compliance")]
[Collection(ApiCollection.Name)]
public sealed class DocumentTests(ApiFixture api)
{
    private static readonly Cases<(
        Func<SetDocument.Command, SetDocument.Command> Change,
        string Message
    )> Refused = new()
    {
        ["no id"] = (d => d with { Id = Guid.Empty }, "Document id is required"),
        ["no number"] = (d => d with { Number = " " }, "Document number is required"),
        ["no date"] = (
            d => d with { ValidUntil = default },
            "Say until when the document is valid"
        ),
    };

    public static TheoryData<string> RefusedNames => Refused.Names;

    [Fact]
    public async Task A_new_document_waits_for_verifying()
    {
        var courier = await AddAsync();
        await courier.Admin.PostAsync(ApiRoutes.CourierDocuments, Valid.Document(courier.Id));
        var document = await courier.DocumentAsync();
        Assert.Equal(DocumentState.Unverified, document.State);

        await courier.VerifyAsync(document);

        var verified = await courier.DocumentAsync();
        Assert.Equal(DocumentState.Valid, verified.State);
        // Verified already: a no-op, the version stays.
        Assert.Equal(verified.RowVersion, await courier.VerifyAsync(verified));
    }

    [Fact]
    public async Task Sending_the_same_document_again_keeps_it_verified()
    {
        var courier = await AddAsync();
        await courier.HasAsync(DocumentKind.IdCard);
        var verified = await courier.DocumentAsync();

        // Another client id, as the form makes a new one; the same values.
        var version = await courier.Admin.PostAsync(
            ApiRoutes.CourierDocuments,
            Valid.Document(courier.Id)
        );

        Assert.Equal(verified.RowVersion, version);
        Assert.Equal(DocumentState.Valid, (await courier.DocumentAsync()).State);
        Assert.True((await courier.ClearanceAsync()).Cleared);
    }

    [Theory]
    [InlineData("another number")]
    [InlineData("another date")]
    public async Task A_renewed_document_keeps_its_id_and_needs_verifying_again(string renewal)
    {
        var courier = await AddAsync();
        await courier.HasAsync(DocumentKind.IdCard);
        var before = await courier.DocumentAsync();
        var same = Valid.Document(courier.Id);

        await courier.Admin.PostAsync(
            ApiRoutes.CourierDocuments,
            renewal == "another number"
                ? same with
                {
                    Number = "XYZ987654",
                }
                : same with
                {
                    ValidUntil = same.ValidUntil.AddDays(30),
                }
        );

        var renewed = await courier.DocumentAsync();
        Assert.Equal(before.Id, renewed.Id);
        Assert.Equal(DocumentState.Unverified, renewed.State);
        Assert.Null(renewed.VerifiedAt);
        var clearance = await courier.ClearanceAsync();
        Assert.False(clearance.Cleared);
        Assert.Equal(["ID card not verified"], clearance.Reasons);
    }

    [Theory]
    [MemberData(nameof(RefusedNames))]
    public async Task A_document_is_refused_with(string mistake)
    {
        var courier = await AddAsync();
        var (change, message) = Refused[mistake];

        await courier.Admin.PostRefusedAsync(
            ApiRoutes.CourierDocuments,
            change(Valid.Document(courier.Id)),
            BadRequest,
            message
        );
    }

    [Fact]
    public async Task An_unknown_kind_and_a_kind_as_a_number_do_not_bind()
    {
        var courier = await AddAsync();

        var name = await courier.Admin.PostRawAsync(
            ApiRoutes.CourierDocuments,
            ApiCalls.JsonWith(Valid.Document(courier.Id), "kind", "passport")
        );
        var number = await courier.Admin.PostRawAsync(
            ApiRoutes.CourierDocuments,
            ApiCalls.JsonWith(Valid.Document(courier.Id), "kind", 1)
        );

        Assert.Equal(BadRequest, name.StatusCode);
        Assert.Equal(BadRequest, number.StatusCode);
    }

    [Fact]
    public async Task An_id_belongs_to_one_document()
    {
        var courier = await AddAsync();
        var other = await AddAsync();
        var document = Valid.Document(courier.Id);
        await courier.Admin.PostAsync(ApiRoutes.CourierDocuments, document);

        await courier.Admin.PostRefusedAsync(
            ApiRoutes.CourierDocuments,
            document with
            {
                CourierId = other.Id,
            },
            Conflict,
            "already used by another document"
        );
    }

    [Fact]
    public async Task Verifying_with_a_stale_version_is_a_conflict()
    {
        var courier = await AddAsync();
        await courier.Admin.PostAsync(ApiRoutes.CourierDocuments, Valid.Document(courier.Id));
        var document = await courier.DocumentAsync();

        await courier.Admin.PostRefusedAsync(
            ApiRoutes.CourierDocumentVerify.With(document.Id),
            new VersionOf(document.RowVersion + 1),
            Conflict,
            "was changed by someone else"
        );
    }

    [Fact]
    public async Task An_unknown_courier_or_document_is_not_found()
    {
        var courier = await AddAsync();

        await courier.Admin.PostRefusedAsync(
            ApiRoutes.CourierDocuments,
            Valid.Document(courierId: Guid.CreateVersion7()),
            NotFound,
            "Courier not found"
        );
        await courier.Admin.PostRefusedAsync(
            ApiRoutes.CourierDocumentVerify.With(Guid.CreateVersion7()),
            new VersionOf(RowVersion: 1),
            NotFound,
            "Document not found"
        );
    }

    private async Task<TestCourier> AddAsync() =>
        await TestCourier.AddAsync(await api.AsAsync(ApiFixture.Admin));
}
