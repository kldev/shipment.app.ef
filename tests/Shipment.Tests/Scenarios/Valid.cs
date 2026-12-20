using Shipment.Application.Carriers;
using Shipment.Application.Catalog;
using Shipment.Application.Compliance;
using Shipment.Application.Crm;
using Shipment.Domain.Common;
using Shipment.Domain.Compliance;
using Shipment.Domain.Crm;

namespace Shipment.Tests.Scenarios;

/// <summary>
/// Bodies the API accepts, each with an id, a code and an e-mail of its own. A test changes only what it is about:
/// <c>Valid.Partner() with { Name = " " }</c>.
/// </summary>
internal static class Valid
{
    public const decimal PointLatitude = 50.0513m;
    public const decimal PointLongitude = 19.9446m;

    public static string NewCode() => $"T{Guid.NewGuid():N}"[..10].ToUpperInvariant();

    public static CreatePartner.Command Partner() =>
        new(Guid.CreateVersion7(), NewCode(), "Test Grocer", PartnerKind.Grocery, 1500);

    /// <summary>A point in Kazimierz, open all day.</summary>
    public static CreatePickupPoint.Command PickupPoint(Guid partnerId) =>
        new(
            Guid.CreateVersion7(),
            partnerId,
            "Kazimierz",
            "ul. Miodowa 22",
            "Kraków",
            "31-055",
            PointLatitude,
            PointLongitude,
            OpensMinute: 0,
            ClosesMinute: 1440
        );

    public static CreateCustomer.Command Customer()
    {
        var id = Guid.CreateVersion7();
        return new CreateCustomer.Command(
            id,
            "Test Customer",
            $"{id:N}@example.com",
            "+48 600 100 200"
        );
    }

    /// <summary>About 2.3 km from the pickup point: the second fee band (8.99).</summary>
    public static CreateCustomerAddress.Request Address() =>
        new(Guid.CreateVersion7(), "Home", "ul. Długa 15", "Kraków", "31-147", 50.0706m, 19.9377m);

    public static CreateProduct.Command Product(Guid partnerId) =>
        new(
            Guid.CreateVersion7(),
            partnerId,
            "BREAD",
            "Rye bread",
            "groceries",
            PriceMinor: 500,
            WeightG: 600,
            SizeClass.S
        );

    /// <summary>A courier on a bike.</summary>
    public static CreateCourier.Command Courier()
    {
        var id = Guid.CreateVersion7();
        return new CreateCourier.Command(
            id,
            "Kuba Rider",
            "+48 700 100 200",
            $"{id:N}@couriers.example",
            "bike"
        );
    }

    /// <summary>An ID card valid for another year (the operator's day).</summary>
    public static SetDocument.Command Document(Guid courierId) =>
        new(
            Guid.CreateVersion7(),
            courierId,
            DocumentKind.IdCard,
            "ABC123456",
            OperatorTime.Today(DateTimeOffset.UtcNow).AddYears(1)
        );
}
