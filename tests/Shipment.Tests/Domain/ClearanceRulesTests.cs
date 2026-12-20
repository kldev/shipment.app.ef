using Shipment.Domain.Compliance;

namespace Shipment.Tests.Domain;

/// <summary>Which documents clear a courier, and when a document expires. Without a database, through the public API of the domain only.</summary>
[Trait("verify", "domain")]
public sealed class ClearanceRulesTests
{
    private static readonly DateOnly Today = new(2026, 11, 1);

    private static DocumentFacts Doc(DocumentKind kind, int daysLeft, bool verified = true) =>
        new(kind, Today.AddDays(daysLeft), verified);

    [Fact]
    public void A_bike_needs_only_a_verified_valid_id_card()
    {
        var cleared = Clearance.Of(false, [Doc(DocumentKind.IdCard, 365)], Today);
        Assert.True(cleared.Cleared);
        Assert.Empty(cleared.Reasons);
        Assert.False(cleared.ExpiringSoon);
        Assert.Equal(Today.AddDays(365), cleared.NextExpiry);

        var none = Clearance.Of(false, [], Today);
        Assert.False(none.Cleared);
        Assert.Equal(["ID card missing"], none.Reasons);
        Assert.Null(none.NextExpiry);

        // A document no vehicle needs changes nothing.
        Assert.True(
            Clearance
                .Of(
                    false,
                    [Doc(DocumentKind.IdCard, 365), Doc(DocumentKind.FoodHygiene, 365, false)],
                    Today
                )
                .Cleared
        );
    }

    [Fact]
    public void A_car_or_van_needs_the_id_a_driving_licence_and_vehicle_insurance()
    {
        var idOnly = Clearance.Of(true, [Doc(DocumentKind.IdCard, 365)], Today);
        Assert.False(idOnly.Cleared);
        Assert.Equal(
            ["Driving licence missing", "Vehicle insurance missing"],
            idOnly.Reasons.Order()
        );

        var all = Clearance.Of(
            true,
            [
                Doc(DocumentKind.IdCard, 365),
                Doc(DocumentKind.DrivingLicence, 365),
                Doc(DocumentKind.VehicleInsurance, 365),
            ],
            Today
        );
        Assert.True(all.Cleared);
        Assert.Empty(all.Reasons);
    }

    [Fact]
    public void Expired_wins_over_not_verified_and_each_document_says_what_is_wrong()
    {
        var result = Clearance.Of(
            true,
            [
                Doc(DocumentKind.IdCard, -1, verified: false),
                Doc(DocumentKind.DrivingLicence, 100, verified: false),
            ],
            Today
        );
        Assert.False(result.Cleared);
        Assert.Equal(
            ["Driving licence not verified", "ID card expired", "Vehicle insurance missing"],
            result.Reasons.Order()
        );
    }

    [Fact]
    public void A_document_valid_until_today_still_counts()
    {
        var result = Clearance.Of(false, [Doc(DocumentKind.IdCard, 0)], Today);
        Assert.True(result.Cleared);
        Assert.True(result.ExpiringSoon);
        Assert.Equal(Today, result.NextExpiry);
        Assert.Equal(DocumentState.Expiring, CourierDocument.StateOf(Today, verified: true, Today));
        Assert.Equal(
            DocumentState.Expired,
            CourierDocument.StateOf(Today.AddDays(-1), verified: true, Today)
        );
    }

    [Fact]
    public void Expiring_soon_is_a_document_valid_for_less_than_30_more_days()
    {
        Assert.True(Clearance.Of(false, [Doc(DocumentKind.IdCard, 29)], Today).ExpiringSoon);
        Assert.False(Clearance.Of(false, [Doc(DocumentKind.IdCard, 31)], Today).ExpiringSoon);
        Assert.Equal(
            DocumentState.Expiring,
            CourierDocument.StateOf(Today.AddDays(29), true, Today)
        );
        Assert.Equal(DocumentState.Valid, CourierDocument.StateOf(Today.AddDays(31), true, Today));
        // Expired wins over unverified; unverified over expiring.
        Assert.Equal(
            DocumentState.Expired,
            CourierDocument.StateOf(Today.AddDays(-5), false, Today)
        );
        Assert.Equal(
            DocumentState.Unverified,
            CourierDocument.StateOf(Today.AddDays(5), false, Today)
        );
        // An expired document is no "next expiry": that one is behind us.
        var mixed = Clearance.Of(
            false,
            [Doc(DocumentKind.IdCard, 200), Doc(DocumentKind.FoodHygiene, -3)],
            Today
        );
        Assert.Equal(Today.AddDays(200), mixed.NextExpiry);
    }

    [Fact]
    public void The_30th_day_is_no_longer_expiring()
    {
        // A document is expiring while valid_until < today + 30.
        Assert.Equal(DocumentState.Valid, CourierDocument.StateOf(Today.AddDays(30), true, Today));
        Assert.False(Clearance.Of(false, [Doc(DocumentKind.IdCard, 30)], Today).ExpiringSoon);
    }
}
