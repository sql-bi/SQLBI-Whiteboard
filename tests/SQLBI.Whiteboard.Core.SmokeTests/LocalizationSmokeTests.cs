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
        // A counted string is a set of keys, one per plural form, and English has _One and
        // _Other. A translation supplies the forms its own plural rule reaches.
        var counted = english.Keys.Where(key => key.EndsWith("_Other", StringComparison.Ordinal))
            .Select(key => key[..^"_Other".Length]).ToHashSet(StringComparer.Ordinal);
        var englishForms = PluralRules.CategoriesFor(CultureInfo.GetCultureInfo("en"));
        foreach (var key in counted.Where(key => englishForms.Any(form => !english.ContainsKey($"{key}_{form}"))))
        {
            throw new InvalidOperationException($"Counted string '{key}' needs {string.Join(" and ", englishForms.Select(form => $"_{form}"))} in English.");
        }
        if (languages.Length == 0)
        {
            throw new InvalidOperationException("The build recorded no interface language besides English.");
        }

        // Decision 35: a build that offers Russian also offers Ukrainian.
        if (languages.Any(language => language.Name == "ru") && languages.All(language => language.Name != "uk"))
        {
            throw new InvalidOperationException("Russian is released only together with Ukrainian (decision 35): add Strings.uk.resx.");
        }

        var failures = new List<string>();
        foreach (var language in languages)
        {
            var translated = ReadResourceSet(resources, language);
            failures.AddRange(translated.Keys.Where(key => EnglishFor(key, english, counted) is null)
                .Select(key => $"{language.Name}: '{key}' is not an English resource."));

            foreach (var (key, value) in translated)
            {
                if (EnglishFor(key, english, counted) is not { } source)
                {
                    continue;
                }

                if (string.IsNullOrWhiteSpace(value))
                {
                    failures.Add($"{language.Name}: '{key}' is empty.");
                }
                else if (!FormatArguments(source).SequenceEqual(FormatArguments(value)))
                {
                    failures.Add($"{language.Name}: '{key}' has different format arguments than English.");
                }
                else if (!SameFileFilter(source, value))
                {
                    failures.Add($"{language.Name}: file filter '{key}' changed its patterns or lost a description.");
                }
            }

            var forms = PluralRules.CategoriesFor(language);
            var missing = english.Keys.Where(key => CountedBase(key, counted) is null && !translated.ContainsKey(key))
                .Concat(counted.Where(key => forms.Any(form => !translated.ContainsKey($"{key}_{form}"))))
                .Order(StringComparer.Ordinal).ToArray();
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

        CheckPluralRules();
        CheckShortcuts();
        Console.WriteLine($"Localization smoke tests passed ({english.Count} strings, {languages.Length} languages besides English).");
    }

    private static void CheckShortcuts()
    {
        var previous = CultureInfo.CurrentUICulture;
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("en-US");
        try
        {
            if (Shortcuts.Tooltip("Open", "Ctrl+O") != "Open (Ctrl+O)" ||
                Shortcuts.Display("Ctrl+Alt+Shift+W") != "Ctrl+Alt+Shift+W" ||
                Shortcuts.Display("Ctrl+Alt+.") != "Ctrl+Alt+." ||
                Shortcuts.Display("Delete") != UiStrings.Get("Key_Delete") ||
                Shortcuts.Display("") != "")
            {
                throw new InvalidOperationException("Shortcuts should read as English gestures, with key names from the resources.");
            }
        }
        finally
        {
            CultureInfo.CurrentUICulture = previous;
        }
    }

    private static void CheckPluralRules()
    {
        // Spot checks against the CLDR charts, including the teens that trip up rules
        // written from the last digit alone.
        var cases = new (string Language, int Count, PluralCategory Expected)[]
        {
            ("en", 0, PluralCategory.Other), ("en", 1, PluralCategory.One), ("en", 2, PluralCategory.Other),
            ("it", 1, PluralCategory.One), ("de", 21, PluralCategory.Other),
            ("fr", 0, PluralCategory.One), ("fr", 2, PluralCategory.Other), ("pt", 0, PluralCategory.One),
            ("ja", 1, PluralCategory.Other), ("zh-Hans", 1, PluralCategory.Other),
            ("ru", 1, PluralCategory.One), ("ru", 3, PluralCategory.Few), ("ru", 11, PluralCategory.Many),
            ("ru", 12, PluralCategory.Many), ("ru", 21, PluralCategory.One), ("ru", 22, PluralCategory.Few), ("ru", 0, PluralCategory.Many),
            ("uk", 1, PluralCategory.One), ("uk", 4, PluralCategory.Few), ("uk", 14, PluralCategory.Many), ("uk", 101, PluralCategory.One),
            ("pl", 1, PluralCategory.One), ("pl", 21, PluralCategory.Many), ("pl", 22, PluralCategory.Few), ("pl", 13, PluralCategory.Many),
            ("cs", 1, PluralCategory.One), ("cs", 3, PluralCategory.Few), ("cs", 5, PluralCategory.Other),
        };
        foreach (var (language, count, expected) in cases)
        {
            var actual = PluralRules.Select(CultureInfo.GetCultureInfo(language), count);
            if (actual != expected)
            {
                throw new InvalidOperationException($"Plural rule for {language} gives {actual} for {count}, not {expected}.");
            }
        }
    }

    /// <summary>The English text a translated key is checked against, or null when there is none.</summary>
    private static string? EnglishFor(string key, Dictionary<string, string> english, HashSet<string> counted) =>
        english.TryGetValue(key, out var text) ? text
        : CountedBase(key, counted) is { } counter ? english[$"{counter}_Other"]
        : null;

    private static string? CountedBase(string key, HashSet<string> counted)
    {
        var separator = key.LastIndexOf('_');
        return separator > 0 && Enum.TryParse<PluralCategory>(key[(separator + 1)..], out _) && counted.Contains(key[..separator])
            ? key[..separator]
            : null;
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
