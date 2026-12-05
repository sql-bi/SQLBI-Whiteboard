using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using SQLBI.Whiteboard.Core.Geometry;
using SQLBI.Whiteboard.Core.Model;
using SQLBI.Whiteboard.Core.Settings;
using SQLBI.Whiteboard.Localization;

namespace SQLBI.Whiteboard.SmokeTests;

internal static class PreferencesSmokeTests
{
    public static void Run()
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            // Load the real styles without starting the application or touching
            // the user's settings. One Application to a process, so every check
            // in here shares it.
            var previousDefaultUiCulture = CultureInfo.DefaultThreadCurrentUICulture;
            var app = new App(new AppSettings { InterfaceLanguage = "en" }, CultureInfo.CurrentUICulture);
            try
            {
                app.InitializeComponent();
                CheckImportSliders();
                CheckAutoFullScreen();
                CheckDrawnChoices();
                CheckLanguageAndSearch();
            }
            catch (Exception exception)
            {
                failure = exception;
            }
            finally
            {
                app.Shutdown();
                CultureInfo.DefaultThreadCurrentUICulture = previousDefaultUiCulture;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (failure is not null)
        {
            throw new InvalidOperationException("Preferences smoke tests failed.", failure);
        }
    }

    private static void CheckLanguageAndSearch()
    {
        var numericCulture = CultureInfo.CurrentCulture;
        var englishUi = CultureInfo.CurrentUICulture;
        var settings = new AppSettings();
        static string Resolve(string? preference, string system) =>
            UiLanguageSelection.ResolveCulture(preference, CultureInfo.GetCultureInfo(system)).Name;
        Assert(UiLanguageSelection.SupportedLanguages.Any(language => language.Name == "en") &&
            UiLanguageSelection.SupportedLanguages.Any(language => language.Name == "ru"),
            "The build should record English and every Strings.<culture>.resx as interface languages.");
        Assert(Resolve(null, "ru-RU") == "ru-RU" && Resolve(null, "en-GB") == "en-GB" && Resolve(null, "sv-SE") == "en-US" &&
            Resolve(null, "pt-PT") == "pt-PT" && Resolve(null, "zh-CN") == "zh-CN" && Resolve(null, "zh-TW") == "en-US",
            "Automatic uses supported system languages and falls back to English.");
        Assert(Resolve("en", "ru-RU") == "en-US" && Resolve("ru", "en-GB") == "ru" && Resolve("ru", "ru-RU") == "ru-RU",
            "An explicit language takes precedence over the Windows display language, keeping Windows' region when it matches.");
        Assert(Resolve("xx-unknown", "sv-SE") == "en-US" && Resolve("xx-unknown", "ru-RU") == "ru-RU",
            "A language this build does not carry follows Windows.");
        Assert(settings.InterfaceLanguage is null,
            "An absent language choice follows the system language.");
        Assert(AppSettingsSerializer.Parse("""
            { "interfaceLanguage": 7, "startFullScreen": true }
            """) is { InterfaceLanguage: null, StartFullScreen: true },
            "A malformed language should preserve the rest of the preferences.");

        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("ru-RU");
        string? saved = null;
        var window = new PreferencesWindow(settings, () => saved = AppSettingsSerializer.Format(settings));
        try
        {
            Assert(window.Title == "Настройки", "Russian preferences should load strings from the satellite assembly.");
            var language = Descendants(window).OfType<ComboBox>()
                .Single(combo => AutomationProperties.GetName(combo) == "Язык интерфейса");
            Assert(language.Items.Count == UiLanguageSelection.SupportedLanguages.Count + 1 && language.SelectedItem is SettingChoice selected &&
                selected.Id == UiLanguageSelection.Automatic, "The language picker should show Automatic and all choices.");
            foreach (var choiceId in new[] { "en", "ru", UiLanguageSelection.Automatic })
            {
                language.SelectedItem = language.Items.OfType<SettingChoice>().Single(choice => choice.Id == choiceId);
                Assert(saved is not null && (AppSettingsSerializer.Parse(saved).InterfaceLanguage ?? UiLanguageSelection.Automatic) == choiceId,
                    "Changing the UI language exposes the new value to the existing persistence callback.");
            }
            Assert(CultureInfo.CurrentUICulture.Name == "ru-RU" && Equals(CultureInfo.CurrentCulture, numericCulture),
                "Selecting a language applies only after restart and never changes numeric culture.");

            var search = Descendants(window).OfType<TextBox>()
                .Single(textBox => AutomationProperties.GetName(textBox) == "Найти настройку");
            foreach (var query in new[] { "стёрка", "стерка", "eraser" })
            {
                search.Text = query;
                var displayed = Descendants(window).OfType<TextBlock>()
                    .Select(text => new TextRange(text.ContentStart, text.ContentEnd).Text)
                    .Where(text => !string.IsNullOrWhiteSpace(text))
                    .ToArray();
                Assert(displayed.Contains("Всегда показывать ластик"),
                    $"Preferences should find the eraser setting for {query}. Visible text: {string.Join(" | ", displayed)}");
            }

            Assert(SettingsCatalog.MatchIndex("вперёд", "вперед") == 0,
                "Search and visible highlighting should both fold ё to е.");
            CheckRussianFillTooltip();
            CheckRussianPageCounts();
        }
        finally
        {
            window.Close();
            CultureInfo.CurrentUICulture = englishUi;
        }

        Assert(SettingsCatalog.Filter("миллиметровка", null, settings)
            .Any(setting => setting.Id == SettingsCatalog.Ids.Grid),
            "Russian synonyms should also find settings in the English interface.");
    }

    private static void CheckRussianFillTooltip()
    {
        var color = InkPalettes.Pen[0];
        var fill = ShapeSettings.Tint(color.Argb);
        var shape = ShapeBoardObject.Create(Guid.NewGuid(), 0, new RectD(0, 0, 100, 100),
            ShapeKind.Rectangle, color.Argb, fill, 2);
        var bar = new PropertyBar();
        bar.Update([shape]);
        var fillButton = Descendants(bar).OfType<ToggleButton>().Single(button => Equals(button.Tag, fill));
        Assert(fillButton.ToolTip is string tooltip &&
            tooltip == UiStrings.Format("PropertyBar_FillTooltip", color.DisplayName),
            "Fill tooltips must use the localized color name.");
    }

    private static void CheckRussianPageCounts()
    {
        foreach (var (count, form) in new[] { (0, "Many"), (1, "One"), (2, "Few"), (5, "Many"), (11, "Many"), (12, "Many"), (21, "One"), (22, "Few"), (111, "Many") })
        {
            Assert(UiStrings.FormatCount("Export_PageCount", count) ==
                UiStrings.Format($"Export_PageCount_{form}", count), $"Unexpected Russian page count form for {count}.");
        }
    }

    private static void CheckAutoFullScreen()
    {
        var settings = new AppSettings();
        int changes = 0;
        string saved = string.Empty;
        var window = new PreferencesWindow(settings, () =>
        {
            changes++;
            saved = AppSettingsSerializer.Format(settings);
        });
        try
        {
            var category = Descendants(window).OfType<ToggleButton>()
                .Single(button => button.Content is "Startup");
            category.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            var toggle = Descendants(window).OfType<ToggleButton>()
                .Single(button => AutomationProperties.GetName(button) == "Go full screen when idle");
            Assert(toggle.IsChecked == false && changes == 0,
                "Startup must expose auto full screen as an initially disabled option without applying it.");
            toggle.IsChecked = true;
            Assert(changes == 1 && settings.EnableAutoFullScreen && !settings.StartFullScreen &&
                AppSettingsSerializer.Parse(saved).EnableAutoFullScreen,
                "Enabling auto full screen must apply and save immediately, independently of Start full screen.");
            var reopened = new PreferencesWindow(AppSettingsSerializer.Parse(saved), () =>
                throw new InvalidOperationException("Reopening Preferences must not apply a change."));
            try
            {
                Assert(Descendants(reopened).OfType<ToggleButton>()
                    .Single(button => AutomationProperties.GetName(button) == "Go full screen when idle").IsChecked == true,
                    "Auto full screen must display its saved value when Preferences is reopened.");
            }
            finally { reopened.Close(); }
            toggle.IsChecked = false;
            Assert(changes == 2 && !settings.EnableAutoFullScreen &&
                !AppSettingsSerializer.Parse(saved).EnableAutoFullScreen,
                "Disabling auto full screen must apply and save immediately.");
        }
        finally { window.Close(); }
    }

    private static void CheckImportSliders()
    {
        var settings = new AppSettings();
        var saved = string.Empty;
        var changes = 0;
        var window = new PreferencesWindow(settings, () =>
        {
            saved = AppSettingsSerializer.Format(settings);
            changes++;
        });
        try
        {
            var horizontal = FindSlider(window, "Horizontal spacing");
            var vertical = FindSlider(window, "Vertical spacing");
            Assert(
                horizontal.Value == 32 && vertical.Value == 32 && changes == 0,
                "Opening Preferences should show the old gaps without applying any changes.");
            Assert(
                horizontal.Orientation == Orientation.Horizontal && vertical.Orientation == Orientation.Horizontal &&
                horizontal.Minimum == 0 && horizontal.Maximum == 500 &&
                vertical.Minimum == 0 && vertical.Maximum == 500 &&
                horizontal.TickFrequency == 1 && vertical.TickFrequency == 1 &&
                horizontal.IsSnapToTickEnabled && vertical.IsSnapToTickEnabled,
                "Import should offer horizontal sliders with whole-pixel steps, including zero.");

            horizontal.Value = 80;
            Assert(
                settings.Import is { HorizontalSpacing: 80, VerticalSpacing: 32 } && ValueLabel(horizontal) == "80 px",
                "The horizontal slider should change only its gap and display pixels.");
            vertical.Value = 120;
            Assert(
                changes == 2 && ValueLabel(vertical) == "120 px" &&
                AppSettingsSerializer.Parse(saved).Import is { HorizontalSpacing: 80, VerticalSpacing: 120 },
                "Both slider changes should reach the persistence callback with their independent values.");

            var hold = FindSlider(window, "Trail duration");
            var fade = FindSlider(window, "Fade duration");
            Assert(
                hold.Value == LaserSettings.DefaultHoldSeconds && hold.TickFrequency == 0.25 &&
                hold.SmallChange == 0.25 && hold.LargeChange == 1 &&
                fade.Value == LaserSettings.DefaultFadeSeconds && fade.TickFrequency == 0.05 &&
                fade.SmallChange == 0.05 && fade.LargeChange == 0.5,
                "Adding pixel sliders must not change the laser timing controls.");
            hold.Value = 3;
            fade.Value = 1;
            Assert(
                settings.Laser is { HoldSeconds: 3, FadeSeconds: 1 } &&
                ValueLabel(hold) == "3 s" && ValueLabel(fade) == "1 s" &&
                settings.Import is { HorizontalSpacing: 80, VerticalSpacing: 120 },
                "Laser sliders should still update seconds without changing import spacing.");

            var category = Descendants(window).OfType<ToggleButton>()
                .Single(button => button.Content is "Import");
            category.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            Assert(
                Descendants(window).OfType<Slider>().Count() == 2 &&
                FindSlider(window, "Horizontal spacing").Value == 80 &&
                FindSlider(window, "Vertical spacing").Value == 120 && changes == 4,
                "The Import category should show only its sliders and retain values when rebuilt.");

            var reopened = new PreferencesWindow(AppSettingsSerializer.Parse(saved), () =>
                throw new InvalidOperationException("Reopening Preferences must not apply a change."));
            try
            {
                Assert(
                    FindSlider(reopened, "Horizontal spacing").Value == 80 &&
                    FindSlider(reopened, "Vertical spacing").Value == 120,
                    "Saved spacing should be restored into the actual controls.");
            }
            finally
            {
                reopened.Close();
            }

            var liveViewCategory = Descendants(window).OfType<ToggleButton>()
                .Single(button => button.Content is "Live View");
            liveViewCategory.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            var pause = Descendants(window).OfType<CheckBox>().Single();
            Assert(pause.IsChecked == false &&
                AutomationProperties.GetName(pause) == "Pause when Whiteboard loses focus",
                "Live View should expose an accessible, initially unchecked checkbox.");
            pause.IsChecked = true;
            Assert(changes == 5 && settings.PauseLiveViewsWhenUnfocused &&
                AppSettingsSerializer.Parse(saved).PauseLiveViewsWhenUnfocused,
                "Checking the LiveView option should apply and persist immediately.");
            var liveViewReopened = new PreferencesWindow(AppSettingsSerializer.Parse(saved), () =>
                throw new InvalidOperationException("Reopening must not apply a setting."));
            try
            {
                Assert(Descendants(liveViewReopened).OfType<CheckBox>().Single().IsChecked == true,
                    "The LiveView checkbox should restore its saved value.");
            }
            finally
            {
                liveViewReopened.Close();
            }

            pause.IsChecked = false;
            Assert(changes == 6 && !settings.PauseLiveViewsWhenUnfocused &&
                !AppSettingsSerializer.Parse(saved).PauseLiveViewsWhenUnfocused,
                "Unchecking the option should also apply immediately.");
        }
        finally
        {
            window.Close();
        }
    }

    /// <summary>
    /// Every drawn row has a picture for every choice it offers, and a drawn
    /// boolean reads and writes the setting the switches used to. A missing
    /// picture silently drops a choice from the dialog, and on a row nobody
    /// opens it would go unnoticed.
    /// </summary>
    private static void CheckDrawnChoices()
    {
        var settings = new AppSettings
        {
            Mode = BoardMode.Custom,
            DesignTools = true,
            PropertyBar = true,
            ExtendedSelection = true,
            DepthAndDuplicate = true,
        };
        var changes = 0;
        var window = new PreferencesWindow(settings, () => changes++);
        try
        {
            var drawn = SettingsCatalog.All
                .Where(setting => setting.Editor == SettingEditorKind.DrawnChoice)
                .ToArray();
            Assert(drawn.Length == 11, "Every row meant to be drawn should say so in the catalog.");
            foreach (var setting in drawn)
            {
                Assert(setting.Choices.Count >= 2, $"{setting.Id} should offer choices to draw.");
                foreach (var choice in setting.Choices)
                {
                    Assert(
                        window.DrawnSample(setting.Id, choice.Id) is not null,
                        $"{setting.Id} should draw a sample for {choice.Id}.");
                }
            }

            Assert(
                window.DrawnSample(SettingsCatalog.Ids.Grid, "Sideways") is null &&
                window.DrawnSample(SettingsCatalog.Ids.DesignTools, "Maybe") is null &&
                window.DrawnSample(SettingsCatalog.Ids.CheckForUpdates, "On") is null,
                "A row and a choice that do not go together should draw nothing.");

            // A drawn boolean is still a boolean: the picture that is in force
            // is the one the setting holds, and pressing the other writes it.
            var segments = Descendants(window).OfType<ToggleButton>()
                .Where(button => button.Tag is string)
                .ToArray();
            var off = Segment(segments, SettingsCatalog.Ids.InsertPalette, SettingsCatalog.BooleanChoice.Off);
            var on = Segment(segments, SettingsCatalog.Ids.InsertPalette, SettingsCatalog.BooleanChoice.On);
            Assert(
                off.IsChecked == true && on.IsChecked == false && changes == 0,
                "A drawn boolean should open showing the value it holds, and apply nothing.");
            on.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            Assert(
                settings.InsertPaletteShown && changes == 1 && on.IsChecked == true && off.IsChecked == false,
                "Pressing the other picture should write the boolean once.");
            off.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            Assert(
                !settings.InsertPaletteShown && changes == 2,
                "Pressing the first picture again should write it back.");

            // The four group rows are what Custom is made of, so they are shown
            // greyed rather than hidden anywhere else - and what they show is
            // the mode's own feature set, not the arrangement Custom was left
            // holding.
            var design = new PreferencesWindow(new AppSettings { Mode = BoardMode.Design }, () =>
                throw new InvalidOperationException("Opening Preferences must not apply a change."));
            try
            {
                var groupRow = Descendants(design).OfType<ToggleButton>()
                    .Single(button =>
                        (button.Tag as string) == SettingsCatalog.BooleanChoice.On &&
                        AncestorTitle(button) == "Design tools");
                Assert(!groupRow.IsEnabled, "A group row outside Custom should be drawn but unusable.");
                Assert(
                    Chosen(design, "Property bar") == SettingsCatalog.BooleanChoice.On &&
                    Chosen(design, "Depth and duplicate") == SettingsCatalog.BooleanChoice.On,
                    "Design should show all four groups on.");
            }
            finally
            {
                design.Close();
            }

            var teaching = new AppSettings
            {
                Mode = BoardMode.Teaching,
                DesignTools = true,
                PropertyBar = true,
                ExtendedSelection = false,
                DepthAndDuplicate = true,
            };
            var taught = new PreferencesWindow(teaching, () =>
                throw new InvalidOperationException("Opening Preferences must not apply a change."));
            try
            {
                Assert(
                    Chosen(taught, "Design tools") == SettingsCatalog.BooleanChoice.Off &&
                    Chosen(taught, "Property bar") == SettingsCatalog.BooleanChoice.Off &&
                    Chosen(taught, "Extended selection") == SettingsCatalog.BooleanChoice.On &&
                    Chosen(taught, "Depth and duplicate") == SettingsCatalog.BooleanChoice.Off,
                    "Teaching should show what it resolves to, the extended selection included.");
                Assert(
                    teaching is
                    {
                        DesignTools: true,
                        PropertyBar: true,
                        ExtendedSelection: false,
                        DepthAndDuplicate: true,
                    },
                    "Showing the mode's feature set must not touch the Custom switches.");
                Assert(
                    Descendants(taught).OfType<ToggleButton>().Any(button =>
                        button.Tag is string && AncestorTitle(button) == "Area selects"),
                    "Teaching keeps the Selection rows, because the group they configure is on.");
            }
            finally
            {
                taught.Close();
            }
        }
        finally
        {
            window.Close();
        }
    }

    private static ToggleButton Segment(
        IEnumerable<ToggleButton> segments,
        string settingId,
        string choiceId)
    {
        var title = SettingsCatalog.All.Single(setting => setting.Id == settingId).Title;
        return segments.Single(button =>
            (button.Tag as string) == choiceId && AncestorTitle(button) == title);
    }

    // The choice a drawn row is showing, which is the picture that is checked.
    private static string? Chosen(DependencyObject root, string title) =>
        Descendants(root).OfType<ToggleButton>()
            .Where(button => button.Tag is string && AncestorTitle(button) == title)
            .Single(button => button.IsChecked == true)
            .Tag as string;

    // The title the row carries, which is the first line of its own words.
    private static string? AncestorTitle(DependencyObject element)
    {
        for (var parent = LogicalTreeHelper.GetParent(element); parent is not null;
             parent = LogicalTreeHelper.GetParent(parent))
        {
            if (parent is Border { Child: Grid body } &&
                body.Children.OfType<StackPanel>().FirstOrDefault() is { } copy &&
                copy.Children.OfType<TextBlock>().FirstOrDefault() is { } title)
            {
                return title.Text;
            }
        }

        return null;
    }

    private static Slider FindSlider(DependencyObject root, string name) =>
        Descendants(root).OfType<Slider>().Single(slider => AutomationProperties.GetName(slider) == name);

    private static string ValueLabel(Slider slider) =>
        ((Grid)slider.Parent).Children.OfType<TextBlock>().Single().Text;

    private static IEnumerable<DependencyObject> Descendants(DependencyObject root)
    {
        foreach (var child in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>())
        {
            yield return child;
            foreach (var descendant in Descendants(child))
            {
                yield return descendant;
            }
        }
    }

    private static void Assert(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException(message);
        }
    }
}
