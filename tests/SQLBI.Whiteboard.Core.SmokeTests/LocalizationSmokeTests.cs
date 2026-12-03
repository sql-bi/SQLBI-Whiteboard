using System.Collections;
using System.Globalization;
using System.Resources;
using System.Text;
using SQLBI.Whiteboard.Localization;

namespace SQLBI.Whiteboard.Core.SmokeTests;

internal static class LocalizationSmokeTests
{
    public static void Run()
    {
        var resources = new ResourceManager("SQLBI.Whiteboard.Core.Localization.Strings", typeof(UiStrings).Assembly);
        var english = ReadResourceSet(resources, CultureInfo.InvariantCulture);
        var russian = ReadResourceSet(resources, CultureInfo.GetCultureInfo("ru"));

        if (!english.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(russian.Keys))
        {
            var missing = english.Keys.Except(russian.Keys, StringComparer.Ordinal);
            var extra = russian.Keys.Except(english.Keys, StringComparer.Ordinal);
            throw new InvalidOperationException($"Russian resource keys differ. Missing: {string.Join(", ", missing)}. Extra: {string.Join(", ", extra)}.");
        }

        foreach (var (key, value) in english)
        {
            if (string.IsNullOrWhiteSpace(russian[key]) ||
                !FormatArguments(value).SequenceEqual(FormatArguments(russian[key])))
            {
                throw new InvalidOperationException($"Russian resource '{key}' has an empty value or mismatched format arguments.");
            }
        }

        AssertResource("About_Close", "ru-RU", "Закрыть");
        AssertResource("About_Close", "en-US", "Close");
        AssertResource("About_Close", "de-DE", "Close");
        CheckFileFilters(english, russian);
        Console.WriteLine($"Localization smoke tests passed ({english.Count} resource pairs).");
    }

    private static Dictionary<string, string> ReadResourceSet(ResourceManager resources, CultureInfo culture) =>
        (resources.GetResourceSet(culture, createIfNotExists: true, tryParents: false)
            ?? throw new InvalidOperationException($"Missing resource set for '{culture.Name}'."))
        .Cast<DictionaryEntry>()
        .ToDictionary(entry => (string)entry.Key, entry => (string)entry.Value!, StringComparer.Ordinal);

    private static IEnumerable<(int Index, string? Format)> FormatArguments(string value)
    {
        var compositeFormat = CompositeFormat.Parse(value);
        var items = new List<(int Index, string? Format)>();
        object[] arguments = Enumerable.Range(0, compositeFormat.MinimumArgumentCount)
            .Select(index => (object)new CapturedArgument(index, items))
            .ToArray();
        _ = string.Format(CultureInfo.InvariantCulture, compositeFormat, arguments);
        return items.OrderBy(item => item.Index).ThenBy(item => item.Format, StringComparer.Ordinal);
    }

    private static void AssertResource(string key, string culture, string expected)
    {
        if (UiStrings.Get(key, CultureInfo.GetCultureInfo(culture)) != expected)
        {
            throw new InvalidOperationException($"Resource '{key}' did not resolve as expected in '{culture}'.");
        }
    }

    private static void CheckFileFilters(Dictionary<string, string> english, Dictionary<string, string> russian)
    {
        foreach (var (key, value) in english.Where(item => item.Value.Contains("|*.", StringComparison.Ordinal)))
        {
            var original = value.Split('|');
            var translated = russian[key].Split('|');
            if (translated.Length != original.Length || translated.Length % 2 != 0 ||
                translated.Where((segment, index) => index % 2 == 0
                    ? string.IsNullOrWhiteSpace(segment)
                    : segment != original[index]).Any())
            {
                throw new InvalidOperationException($"Russian file filter '{key}' has changed file patterns or an empty description.");
            }
        }
    }

    private sealed class CapturedArgument(int index, List<(int Index, string? Format)> items) : IFormattable
    {
        public string ToString(string? format, IFormatProvider? formatProvider)
        {
            items.Add((index, format));
            return string.Empty;
        }
    }
}
