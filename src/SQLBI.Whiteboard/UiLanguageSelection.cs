using System.Globalization;
using SQLBI.Whiteboard.Localization;

namespace SQLBI.Whiteboard;

internal static class UiLanguageSelection
{
    /// <summary>The Preferences choice that follows the Windows display language.</summary>
    public const string Automatic = "Automatic";

    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-US");

    public static IReadOnlyList<CultureInfo> SupportedLanguages => UiStrings.Languages;

    /// <summary>
    /// The language's own name, as a person looks for it in the list: "Italiano",
    /// "Українська", whatever the interface language is.
    /// </summary>
    public static string DisplayName(CultureInfo language)
    {
        var name = language.NativeName;
        return name.Length == 0 ? language.Name : language.TextInfo.ToUpper(name[0]) + name[1..];
    }

    /// <summary>
    /// The culture the interface runs in. <paramref name="preference"/> is a language's
    /// culture name, or null to follow Windows. A name this build does not carry, such as
    /// one written by a newer release, also follows Windows.
    /// </summary>
    public static CultureInfo ResolveCulture(string? preference, CultureInfo systemUiCulture)
    {
        // Windows' own culture is kept whenever resource fallback reaches the language
        // from it, so pt-PT is served by "pt" and zh-CN by "zh-Hans", but zh-TW is not.
        var served = Serves(systemUiCulture);
        var chosen = SupportedLanguages.FirstOrDefault(language =>
            string.Equals(language.Name, preference, StringComparison.OrdinalIgnoreCase));
        if (chosen is null)
        {
            return served is null ? English : systemUiCulture;
        }

        if (served?.Name == chosen.Name)
        {
            return systemUiCulture;
        }

        return chosen.Name == "en" ? English : chosen;
    }

    private static CultureInfo? Serves(CultureInfo culture)
    {
        for (var current = culture; !Equals(current, CultureInfo.InvariantCulture); current = current.Parent)
        {
            if (SupportedLanguages.FirstOrDefault(language => language.Name == current.Name) is { } language)
            {
                return language;
            }
        }

        return null;
    }
}
