using System.Globalization;
using SQLBI.Whiteboard.Core.Settings;

namespace SQLBI.Whiteboard;

internal static class UiLanguageSelection
{
    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-US");

    public static IReadOnlyList<(UiLanguage Language, CultureInfo Culture)> SupportedLanguages { get; } =
    [
        (UiLanguage.Russian, CultureInfo.GetCultureInfo("ru-RU")),
        (UiLanguage.English, English),
    ];

    public static UiLanguage EffectivePreference(UiLanguage? preference) =>
        preference ?? UiLanguage.Automatic;

    public static CultureInfo ResolveCulture(UiLanguage preference, CultureInfo systemUiCulture)
    {
        if (preference == UiLanguage.Automatic)
        {
            // Neutral satellite resources also serve regional variants of the language.
            return SupportedLanguages.Any(language =>
                language.Culture.TwoLetterISOLanguageName == systemUiCulture.TwoLetterISOLanguageName)
                ? systemUiCulture
                : English;
        }

        return SupportedLanguages.FirstOrDefault(language => language.Language == preference).Culture ?? English;
    }
}
