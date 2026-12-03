using System.Globalization;
using System.Resources;

namespace SQLBI.Whiteboard.Localization;

public static class UiStrings
{
    private static readonly ResourceManager Resources = new(
        "SQLBI.Whiteboard.Core.Localization.Strings", typeof(UiStrings).Assembly);

    public static string Get(string key) => Get(key, CultureInfo.CurrentUICulture);

    public static string Get(string key, CultureInfo culture) =>
        Resources.GetString(key, culture)
        ?? throw new InvalidOperationException($"Missing neutral UI resource: {key}");

    public static string Format(string key, params object?[] values) =>
        string.Format(CultureInfo.CurrentCulture, Get(key), values);
}
