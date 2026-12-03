using System.Globalization;

namespace SQLBI.Whiteboard.Localization;

internal static class LocalizedCount
{
    public static string Format(int count, string one, string few, string many)
    {
        string key;
        if (CultureInfo.CurrentUICulture.TwoLetterISOLanguageName != "ru")
        {
            key = count == 1 ? one : many;
        }
        else if (count % 100 is >= 11 and <= 14)
        {
            key = many;
        }
        else
        {
            key = (count % 10) switch
            {
                1 => one,
                >= 2 and <= 4 => few,
                _ => many,
            };
        }

        return UiStrings.Format(key, count);
    }
}
