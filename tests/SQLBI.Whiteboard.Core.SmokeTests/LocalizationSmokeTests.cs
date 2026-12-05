using System.Collections;
using System.Globalization;
using System.Resources;
using System.Text;
using SQLBI.Whiteboard.Localization;

namespace SQLBI.Whiteboard.Core.SmokeTests;

/// <summary>
/// Checks every interface language against the English resources. A string that is
/// not translated yet is reported, not failed: the interface shows it in English, and a
/// change to the English text must not wait for every translation. What a translation
/// can break is failed: a key English no longer has, an empty value, different format
/// arguments, or changed file patterns.
/// </summary>
internal static class LocalizationSmokeTests
{
    public static void Run()
    {
        var resources = new ResourceManager("SQLBI.Whiteboard.Core.Localization.Strings", typeof(UiStrings).Assembly);
        var english = ReadResourceSet(resources, CultureInfo.InvariantCulture);
        var languages = UiStrings.Languages.Where(language => language.Name != "en").ToArray();
        if (languages.Length == 0)
        {
            throw new InvalidOperationException("The build recorded no interface language besides English.");
        }

        var failures = new List<string>();
        foreach (var language in languages)
        {
            var translated = ReadResourceSet(resources, language);
            failures.AddRange(translated.Keys.Except(english.Keys, StringComparer.Ordinal)
                .Select(key => $"{language.Name}: '{key}' is not an English resource."));

            foreach (var (key, value) in translated.Where(item => english.ContainsKey(item.Key)))
            {
                if (string.IsNullOrWhiteSpace(value))
                {
                    failures.Add($"{language.Name}: '{key}' is empty.");
                }
                else if (!FormatArguments(english[key]).SequenceEqual(FormatArguments(value)))
                {
                    failures.Add($"{language.Name}: '{key}' has different format arguments than English.");
                }
                else if (!SameFileFilter(english[key], value))
                {
                    failures.Add($"{language.Name}: file filter '{key}' changed its patterns or lost a description.");
                }
            }

            var missing = english.Keys.Where(key => !translated.ContainsKey(key)).Order(StringComparer.Ordinal).ToArray();
            Console.WriteLine(missing.Length == 0
                ? $"Localization: {language.Name} has all {english.Count} strings."
                : $"Localization: {language.Name} shows {missing.Length} of {english.Count} strings in English: {string.Join(", ", missing.Take(10))}{(missing.Length > 10 ? ", ..." : "")}");
        }

        if (failures.Count > 0)
        {
            throw new InvalidOperationException("Interface translations are broken:" + Environment.NewLine + string.Join(Environment.NewLine, failures));
        }

        // A language this build does not carry falls back to English. Greenlandic stands
        // in for it because nobody plans to ship it.
        AssertResource("About_Close", "en-US", "Close");
        AssertResource("About_Close", "kl-GL", "Close");
        foreach (var language in languages.Where(language => ReadResourceSet(resources, language).ContainsKey("About_Close")))
        {
            AssertResource("About_Close", language.Name, ReadResourceSet(resources, language)["About_Close"]);
        }

        Console.WriteLine($"Localization smoke tests passed ({english.Count} strings, {languages.Length} languages besides English).");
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

    /// <summary>
    /// A file dialog filter alternates descriptions and patterns. A translation may
    /// change the descriptions only.
    /// </summary>
    private static bool SameFileFilter(string english, string translated)
    {
        if (!english.Contains("|*.", StringComparison.Ordinal))
        {
            return true;
        }

        var original = english.Split('|');
        var segments = translated.Split('|');
        return segments.Length == original.Length && segments.Length % 2 == 0 &&
            !segments.Where((segment, index) => index % 2 == 0
                ? string.IsNullOrWhiteSpace(segment)
                : segment != original[index]).Any();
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
