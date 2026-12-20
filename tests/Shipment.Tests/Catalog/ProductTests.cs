using Shipment.Application.Catalog;
using Shipment.Application.Http;
using Shipment.Domain.Common;
using Shipment.Tests.Scenarios;
using Shipment.Tests.Support;
using static System.Net.HttpStatusCode;

namespace Shipment.Tests.Catalog;

/// <summary>Products: what a partner sells and what the app lists as available (spec 001).</summary>
[Trait("verify", "catalog")]
[Collection(ApiCollection.Name)]
public sealed class ProductTests(ApiFixture api)
{
    private static readonly Cases<(
        Func<CreateProduct.Command, CreateProduct.Command> Change,
        string Message
    )> Refused = new()
    {
        ["no id"] = (p => p with { Id = Guid.Empty }, "Product id is required"),
        ["no name"] = (p => p with { Name = " " }, "Product name is required"),
        ["a one-letter SKU"] = (p => p with { Sku = "a" }, "SKU must be 2 to 40 letters"),
        ["no price"] = (p => p with { PriceMinor = 0 }, "Price must be more than 0"),
        ["no weight"] = (p => p with { WeightG = 0 }, "Weight must be between 1 g and 500 kg"),
        ["a category with punctuation"] = (
            p => p with { Category = "Furniture!" },
            "Category must be 2 to 40"
        ),
    };

    public static TheoryData<string> RefusedNames => Refused.Names;

    [Fact]
    public async Task A_new_product_is_listed_with_its_sku_in_capitals()
    {
        var shop = await TestShop.OpenAsync(api);
        var product = Valid.Product(shop.PartnerId) with { Sku = "beer-1", AgeRestricted = true };

        var created = await shop.Admin.PostAsync(ApiRoutes.Products, product);

        var read = await shop.ProductAsync(product.Id);
        Assert.Equal("BEER-1", read.Sku);
        Assert.True(read.ListedAvailable);
        Assert.True(read.AgeRestricted);
        Assert.Equal(SizeClass.S, read.SizeClass);
        Assert.Equal("Test Grocer", read.PartnerName);
        // The same create again answers the same, also with the SKU as it was stored.
        Assert.Equal(
            created,
            await shop.Admin.PostAsync(ApiRoutes.Products, product with { Sku = "BEER-1" })
        );
    }

    [Fact]
    public async Task An_id_and_a_sku_within_the_partner_belong_to_one_product()
    {
        var shop = await TestShop.OpenAsync(api);
        var otherShop = await TestShop.OpenAsync(api);
        var product = Valid.Product(shop.PartnerId);
        await shop.Admin.PostAsync(ApiRoutes.Products, product);

        await shop.Admin.PostRefusedAsync(
            ApiRoutes.Products,
            product with
            {
                PriceMinor = 1,
            },
            Conflict,
            "already used by another product"
        );
        await shop.Admin.PostRefusedAsync(
            ApiRoutes.Products,
            Valid.Product(shop.PartnerId),
            Conflict,
            "already has a product with this SKU"
        );
        // Another partner may use the same SKU.
        await shop.Admin.PostAsync(ApiRoutes.Products, Valid.Product(otherShop.PartnerId));
    }

    [Theory]
    [MemberData(nameof(RefusedNames))]
    public async Task A_product_is_refused_with(string mistake)
    {
        var shop = await TestShop.OpenAsync(api);
        var (change, message) = Refused[mistake];

        await shop.Admin.PostRefusedAsync(
            ApiRoutes.Products,
            change(Valid.Product(shop.PartnerId)),
            BadRequest,
            message
        );
    }

    [Fact]
    public async Task An_unknown_size_and_a_null_flag_do_not_bind()
    {
        var (shop, product) = await SellingAsync();

        var size = await shop.Admin.PostRawAsync(
            ApiRoutes.Products,
            ApiCalls.JsonWith(Valid.Product(shop.PartnerId), "sizeClass", "xxl")
        );
        var flag = await shop.Admin.PutRawAsync(
            ApiRoutes.Product.With(product.Id),
            ApiCalls.JsonWith(product.Edit(), "ageRestricted", null)
        );

        Assert.Equal(BadRequest, size.StatusCode);
        Assert.Equal(BadRequest, flag.StatusCode);
    }

    [Fact]
    public async Task A_hidden_product_leaves_the_list_and_is_counted_in_its_category()
    {
        var (shop, product) = await SellingAsync();
        var route = ApiRoutes.ProductListed.With(product.Id);

        var hidden = await shop.Admin.PutAsync(
            route,
            new SetProductListed.Request(ListedAvailable: false, product.RowVersion)
        );

        Assert.NotEqual(product.RowVersion, hidden);
        Assert.Empty(
            await shop.Admin.ListAsync<ProductRow>(
                $"{ApiRoutes.Products}?partnerId={shop.PartnerId}&listedAvailable=true"
            )
        );
        var category = Assert.Single(
            await shop.Admin.ListAsync<CategoryRow>(
                ApiRoutes.PartnerCategories.With(shop.PartnerId)
            )
        );
        Assert.Equal("groceries", category.Category);
        Assert.Equal(0, category.Listed);
        Assert.Equal(1, category.Hidden);
        // Hidden already: a no-op, the version stays.
        Assert.Equal(
            hidden,
            await shop.Admin.PutAsync(
                route,
                new SetProductListed.Request(ListedAvailable: false, hidden)
            )
        );
    }

    [Fact]
    public async Task Listing_with_a_stale_version_is_a_conflict()
    {
        var (shop, product) = await SellingAsync();
        var route = ApiRoutes.ProductListed.With(product.Id);
        await shop.Admin.PutAsync(route, new SetProductListed.Request(false, product.RowVersion));

        await shop.Admin.PutRefusedAsync(
            route,
            new SetProductListed.Request(true, product.RowVersion),
            Conflict,
            "was changed by someone else"
        );
    }

    [Fact]
    public async Task An_edit_changes_the_price_and_lists_the_product_again()
    {
        var (shop, product) = await SellingAsync();
        var hidden = await shop.Admin.PutAsync(
            ApiRoutes.ProductListed.With(product.Id),
            new SetProductListed.Request(ListedAvailable: false, product.RowVersion)
        );

        var edited = await shop.Admin.PutAsync(
            ApiRoutes.Product.With(product.Id),
            product.Edit() with
            {
                PriceMinor = 1499,
                ListedAvailable = true,
                RowVersion = hidden,
            }
        );

        Assert.NotEqual(hidden, edited);
        var read = await shop.ProductAsync(product.Id);
        Assert.Equal(1499, read.PriceMinor);
        Assert.True(read.ListedAvailable);
    }

    [Fact]
    public async Task An_unknown_partner_or_product_is_not_found()
    {
        var (shop, product) = await SellingAsync();
        var unknown = Guid.CreateVersion7();

        await shop.Admin.PostRefusedAsync(
            ApiRoutes.Products,
            Valid.Product(partnerId: unknown),
            NotFound,
            "Partner not found"
        );
        await shop.Admin.PutRefusedAsync(
            ApiRoutes.Product.With(unknown),
            product.Edit(),
            NotFound,
            "Product not found"
        );
        await shop.Admin.PutRefusedAsync(
            ApiRoutes.ProductListed.With(unknown),
            new SetProductListed.Request(ListedAvailable: true, RowVersion: 1),
            NotFound,
            "Product not found"
        );
    }

    private async Task<(TestShop Shop, ProductRow Product)> SellingAsync()
    {
        var shop = await TestShop.OpenAsync(api);
        return (shop, await shop.ProductAsync(await shop.SellsAsync("BREAD")));
    }
}
