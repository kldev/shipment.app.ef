using System.Text.RegularExpressions;
using Shipment.Domain.Catalog;
using Shipment.Domain.Common;

namespace Shipment.Application.Catalog;

/// <summary>What the product forms share: the tidy values or the refusal.</summary>
internal static partial class ProductInput
{
    public const string Entity = "Product";

    public static Result<ProductData> Check(
        string? sku,
        string? name,
        string? category,
        string? description,
        long priceMinor,
        int weightG,
        SizeClass sizeClass,
        bool ageRestricted
    )
    {
        var cleanName = Text.Clean(name);
        if (cleanName is null)
            return Error.Validation("Product name is required.");
        var cleanSku = Text.Clean(sku)?.ToUpperInvariant();
        if (cleanSku is null || !SkuPattern().IsMatch(cleanSku))
            return Error.Validation("SKU must be 2 to 40 letters, digits or dashes.");
        var cleanCategory = Text.Clean(category)?.ToLowerInvariant();
        if (cleanCategory is null || !CategoryPattern().IsMatch(cleanCategory))
            return Error.Validation(
                "Category must be 2 to 40 lower-case letters or underscores, e.g. fruit_veg."
            );
        if (priceMinor is < 1 or > Product.MaxPriceMinor)
            return Error.Validation("Price must be more than 0 and at most 1 000 000 PLN.");
        if (weightG is < 1 or > Product.MaxWeightG)
            return Error.Validation("Weight must be between 1 g and 500 kg.");
        if (!Enum.IsDefined(sizeClass))
            return Error.Validation("Size class must be S, M, L or XL.");
        return new ProductData(
            cleanSku,
            cleanName,
            cleanCategory,
            Text.Clean(description),
            priceMinor,
            weightG,
            sizeClass,
            ageRestricted
        );
    }

    [GeneratedRegex("^[A-Z0-9][A-Z0-9-]{1,39}$")]
    private static partial Regex SkuPattern();

    [GeneratedRegex("^[a-z][a-z_]{1,39}$")]
    private static partial Regex CategoryPattern();
}
