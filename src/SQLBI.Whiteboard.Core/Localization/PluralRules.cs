using System.Globalization;

namespace SQLBI.Whiteboard.Localization;

/// <summary>The CLDR plural categories a counted string can have.</summary>
public enum PluralCategory
{
    Zero,
    One,
    Two,
    Few,
    Many,
    Other,
}

/// <summary>
/// The CLDR plural rules for whole numbers, for the languages Whiteboard carries or
/// plans to. A language not listed here uses the English rule, so a new language whose
/// rule differs adds a case. https://www.unicode.org/cldr/charts/latest/supplemental/language_plural_rules.html
/// </summary>
public static class PluralRules
{
    public static PluralCategory Select(CultureInfo culture, long count)
    {
        var n = Math.Abs(count);
        return culture.TwoLetterISOLanguageName switch
        {
            "ja" or "zh" or "ko" => PluralCategory.Other,
            "fr" or "pt" => n is 0 or 1 ? PluralCategory.One : PluralCategory.Other,
            "ru" or "uk" => n % 10 == 1 && n % 100 != 11 ? PluralCategory.One
                : n % 10 is >= 2 and <= 4 && n % 100 is < 12 or > 14 ? PluralCategory.Few
                : PluralCategory.Many,
            "pl" => n == 1 ? PluralCategory.One
                : n % 10 is >= 2 and <= 4 && n % 100 is < 12 or > 14 ? PluralCategory.Few
                : PluralCategory.Many,
            "cs" => n == 1 ? PluralCategory.One
                : n is >= 2 and <= 4 ? PluralCategory.Few
                : PluralCategory.Other,
            _ => n == 1 ? PluralCategory.One : PluralCategory.Other,
        };
    }

    /// <summary>
    /// The categories whole numbers reach in <paramref name="culture"/>, which are the
    /// forms a translation of a counted string has to supply.
    /// </summary>
    public static IReadOnlySet<PluralCategory> CategoriesFor(CultureInfo culture) =>
        Enumerable.Range(0, 1000).Select(n => Select(culture, n)).ToHashSet();
}
