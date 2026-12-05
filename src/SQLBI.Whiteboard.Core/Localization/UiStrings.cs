using System.Globalization;
using System.Reflection;
using System.Resources;

namespace SQLBI.Whiteboard.Localization;

public static class UiStrings
{
    private static readonly ResourceManager Resources = new(
        "SQLBI.Whiteboard.Core.Localization.Strings", typeof(UiStrings).Assembly);

    /// <summary>
    /// The interface languages this build carries: English, which is the neutral
    /// resources, then one culture per Localization\Strings.&lt;culture&gt;.resx, as the
    /// build recorded them.
    /// </summary>
    public static IReadOnlyList<CultureInfo> Languages { get; } =
    [
        CultureInfo.GetCultureInfo("en"),
        .. typeof(UiStrings).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .Where(attribute => attribute.Key == "SQLBI.Whiteboard.InterfaceLanguages")
            .SelectMany(attribute => (attribute.Value ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            .Select(CultureInfo.GetCultureInfo),
    ];

    public static string Get(string key) => Get(key, CultureInfo.CurrentUICulture);

    public static string Get(string key, CultureInfo culture) =>
        Resources.GetString(key, culture)
        ?? throw new InvalidOperationException($"Missing neutral UI resource: {key}");

    public static string Format(string key, params object?[] values) =>
        string.Format(CultureInfo.CurrentCulture, Get(key), values);

    /// <summary>
    /// A counted string: <paramref name="key"/>_One, _Few, _Many and so on, chosen by the
    /// interface language's plural rule, with {0} as the count. English has _One and
    /// _Other, and _Other is used for any form a translation does not supply.
    /// </summary>
    public static string FormatCount(string key, long count)
    {
        var culture = CultureInfo.CurrentUICulture;
        var text = Resources.GetString($"{key}_{PluralRules.Select(culture, count)}", culture)
            ?? Get($"{key}_Other", culture);
        return string.Format(CultureInfo.CurrentCulture, text, count);
    }
}
