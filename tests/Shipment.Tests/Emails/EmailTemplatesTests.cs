using Shipment.Emails;

namespace Shipment.Tests.Emails;

/// <summary>The customer's order e-mails: every kind renders, each line once, values encoded in HTML only.</summary>
[Trait("verify", "emails")]
public sealed class EmailTemplatesTests
{
    private static readonly OrderEmailModel Model = new(
        CustomerFirstName: "Anna",
        OrderCode: "ORD-1",
        PartnerName: "Bloom & Gift",
        PickupPointName: "Kazimierz",
        DeliveryAddress: "ul. Miodowa 22",
        Lines: [new(2, "Rye <b>bread</b>", "PLN 11.98"), new(1, "Milk 1 l", "PLN 3.89")],
        MissingLines: [new(1, "Red wine", "PLN 39.99")],
        Goods: "PLN 15.87",
        DeliveryFee: "PLN 8.99",
        Tip: "PLN 1.59",
        HasTip: true,
        Total: "PLN 26.45",
        Refund: "PLN 39.99",
        Reason: "Nothing was available",
        DeliveredAt: "12:30",
        CourierFirstName: "Jan",
        Year: 2026
    );

    [Theory]
    [InlineData(OrderEmails.Placed)]
    [InlineData(OrderEmails.PartlyAvailable)]
    [InlineData(OrderEmails.Delivered)]
    public async Task Each_line_and_the_total_is_rendered_once(string kind)
    {
        var (html, text) = await new EmailTemplates().RenderAsync(kind, Model);

        Assert.Equal(1, Count(html, "Rye &lt;b&gt;bread&lt;/b&gt;"));
        Assert.Equal(1, Count(html, "Milk 1 l"));
        Assert.Equal(1, Count(html, Model.Total));
        Assert.Equal(1, Count(text, "Rye <b>bread</b>"));
        Assert.Equal(1, Count(text, "Milk 1 l"));
        Assert.Equal(1, Count(text, Model.Total));
    }

    [Fact]
    public async Task A_cancelled_order_says_what_is_refunded()
    {
        var (html, text) = await new EmailTemplates().RenderAsync(OrderEmails.Cancelled, Model);

        Assert.Contains(Model.Refund, html);
        Assert.Contains(Model.Refund, text);
    }

    private static int Count(string text, string value) => text.Split(value).Length - 1;
}
