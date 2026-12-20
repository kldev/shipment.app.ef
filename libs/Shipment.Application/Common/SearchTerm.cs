using Shipment.Domain.Common;

namespace Shipment.Application.Common;

/// <summary>
/// What a person typed into the search of the top bar (spec 009), as LIKE patterns: any part of a text, without regard
/// to case and diacritics ("krol" finds "Król"), and a phone number without regard to its spaces and dashes.
/// </summary>
internal sealed record SearchTerm(string Pattern, string? Digits)
{
    /// <summary>The most rows one context answers with: the list under the field shows every context at once.</summary>
    public const int Take = 5;

    private const int MinLength = 2;
    private const int MinDigits = 3;

    /// <summary>The escape character of the patterns, for ILike.</summary>
    public const string Escape = @"\";

    /// <summary>Null when there is too little to search for.</summary>
    public static SearchTerm? Parse(string? text)
    {
        var clean = Text.Clean(text);
        if (clean is null || clean.Length < MinLength)
            return null;
        var literal = clean.Replace(@"\", @"\\").Replace("%", @"\%").Replace("_", @"\_");
        var digits = string.Concat(clean.Where(char.IsAsciiDigit));
        var phone =
            digits.Length >= MinDigits
            && clean.All(c => char.IsAsciiDigit(c) || " +()-".Contains(c));
        return new SearchTerm($"%{literal}%", phone ? digits : null);
    }
}
