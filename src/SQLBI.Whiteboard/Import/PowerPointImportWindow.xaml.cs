using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using SQLBI.Whiteboard.Core.Settings;
using SQLBI.Whiteboard.Localization;

namespace SQLBI.Whiteboard.Import;

/// <summary>
/// What an import brought back: the deck, a picture per slide, and how to lay them out.
/// </summary>
internal sealed record DeckImport(
    DeckInfo Deck,
    IReadOnlyList<SlidePicture> Pictures,
    SlideArrangement Arrangement,
    bool Frames);

/// <summary>
/// The PowerPoint import dialog. It opens the deck in PowerPoint as it appears, so it
/// can say how many slides, hidden slides, and sections there are, and it stays open
/// while the slides are exported, with their progress and a way to stop.
/// </summary>
public partial class PowerPointImportWindow : Window
{
    private const double LayoutSampleWidth = 64;
    private const double LayoutSampleHeight = 40;

    private readonly string _path;
    private readonly PowerPointImportSettings _settings;
    private readonly Action _persistSettings;

    private PowerPointDeck? _deck;
    private CancellationTokenSource? _export;
    private bool _finished;
    private bool _closed;
    private SlidePictures _pictures;
    private SlideArrangement _arrangement;

    public PowerPointImportWindow(string path, PowerPointImportSettings settings, Action persistSettings)
    {
        ArgumentNullException.ThrowIfNull(path);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(persistSettings);
        _path = path;
        _settings = settings;
        _persistSettings = persistSettings;
        _pictures = settings.Pictures;
        _arrangement = settings.Arrangement;
        InitializeComponent();
        DeckName.Text = Path.GetFileName(path);
        PopulateOptions();
    }

    /// <summary>
    /// The slides to put on the board, or null when nothing was imported.
    /// </summary>
    internal DeckImport? Result { get; private set; }

    private void PopulateOptions()
    {
        // Each tile shows its description. A tooltip is not used, because pen and touch
        // input cannot hover.
        AddTiles(PicturesChoices, UiStrings.Get("Code_PowerPointImportWindow_Pictures"), _pictures, value => _pictures = value, OnPicturesChanged,
        [
            (SlidePictures.Auto, TextTile(UiStrings.Get("Code_PowerPointImportWindow_Auto"), UiStrings.Get("Code_PowerPointImportWindow_SvgOrPngForASlide"))),
            (SlidePictures.Svg, TextTile("SVG", UiStrings.Get("Code_PowerPointImportWindow_SharpAtAnyZoomDrawnFrom"))),
            (SlidePictures.Png, TextTile("PNG", UiStrings.Get("Code_PowerPointImportWindow_ExactlyAsPowerpointDrawsItAt"))),
        ]);

        AddTiles(LayoutChoices, UiStrings.Get("Code_PowerPointImportWindow_Layout"), _arrangement, value => _arrangement = value, onChanged: null,
        [
            (SlideArrangement.RowPerSection, DrawnTile(RowPerSectionSample(), UiStrings.Get("Code_PowerPointImportWindow_ARowPerSection"))),
            (SlideArrangement.OneRow, DrawnTile(OneRowSample(), UiStrings.Get("Code_PowerPointImportWindow_OneRow"))),
            (SlideArrangement.OneColumn, DrawnTile(OneColumnSample(), UiStrings.Get("Code_PowerPointImportWindow_OneColumn"))),
        ]);

        foreach (var width in PowerPointImportSettings.PngWidthChoices)
        {
            ResolutionCombo.Items.Add(new Choice(UiStrings.Format("Code_PowerPointImportWindow_0PixelsWide", width), width));
        }

        ResolutionCombo.SelectedItem = ResolutionCombo.Items.OfType<Choice>()
            .FirstOrDefault(choice => choice.Value.Equals(_settings.PngWidth)) ?? ResolutionCombo.Items[0];
        ShowResolution();

        FramesSwitch.IsChecked = _settings.Frames;
        HiddenSwitch.IsChecked = _settings.IncludeHidden;
        OnPicturesChanged();
    }

    private async void Window_Loaded(object sender, RoutedEventArgs e)
    {
        // Starting PowerPoint and opening the deck take a few seconds, and the options
        // stay disabled until the deck is read, so the dialog shows the current step.
        Cursor = Cursors.Wait;
        var opening = new Progress<OpenProgress>(report =>
        {
            OpeningProgress.IsIndeterminate = report.Total == 0;
            if (report.Total > 0)
            {
                OpeningProgress.Maximum = report.Total;
                OpeningProgress.Value = report.Done;
                DeckFacts.Text = $"{report.Step}: {report.Done * 100 / report.Total}%";
            }
            else
            {
                DeckFacts.Text = report.Step + "…";
            }
        });

        try
        {
            _deck = await PowerPointDeck.OpenAsync(_path, opening);
        }
        catch (Exception exception)
        {
            Cursor = null;
            OpeningProgress.Visibility = Visibility.Collapsed;
            DeckFacts.Text = UiStrings.Get("Code_PowerPointImportWindow_PowerpointCouldNotOpenIt");
            Summary.Text = exception.Message;
            CancelButton.Content = UiStrings.Get("Code_PowerPointImportWindow_Close");
            return;
        }
        finally
        {
            Cursor = null;
        }

        // The dialog was closed while PowerPoint was opening the deck, so the deck is
        // released here.
        if (_closed)
        {
            await _deck.DisposeAsync();
            _deck = null;
            return;
        }

        var info = _deck.Info;
        var hidden = info.Slides.Count(slide => slide.Hidden);
        var facts = new List<string>
        {
            LocalizedCount.Format(info.Slides.Count, "Import_SlideCount_One", "Import_SlideCount_Few", "Import_SlideCount_Many"),
        };
        if (hidden > 0)
        {
            facts.Add(UiStrings.Format("Code_PowerPointImportWindow_0Hidden", hidden));
        }

        if (info.Sections.Count > 1)
        {
            facts.Add(LocalizedCount.Format(info.Sections.Count,
                "Import_SectionCount_One", "Import_SectionCount_Few", "Import_SectionCount_Many"));
        }

        OpeningProgress.Visibility = Visibility.Collapsed;
        DeckFacts.Text = string.Join(", ", facts);

        // The switch is always shown, so its position does not change between decks.
        // It is disabled when the deck has no hidden slides.
        HiddenSwitch.IsEnabled = hidden > 0;
        HiddenHint.Text = hidden > 0
            ? UiStrings.Format("Import_HiddenSlideHint", LocalizedCount.Format(hidden,
                "Import_SlideCount_One", "Import_SlideCount_Few", "Import_SlideCount_Many"))
            : UiStrings.Get("Import_NoHiddenSlides");
        Options.IsEnabled = true;
        ImportButton.IsEnabled = info.Slides.Count > 0;
        ImportButton.Focus();
    }

    private void OnPicturesChanged()
    {
        // The resolution applies to PNG only.
        var usesPng = _pictures != SlidePictures.Svg;
        ResolutionLine.Visibility = usesPng && ResolutionCombo.Visibility != Visibility.Visible
            ? Visibility.Visible
            : Visibility.Collapsed;
        if (!usesPng)
        {
            ResolutionCombo.Visibility = Visibility.Collapsed;
        }
    }

    private void ResolutionLink_Click(object sender, RoutedEventArgs e)
    {
        ResolutionLine.Visibility = Visibility.Collapsed;
        ResolutionCombo.Visibility = Visibility.Visible;
        ResolutionCombo.Focus();
        ResolutionCombo.IsDropDownOpen = true;
    }

    private void ResolutionCombo_DropDownClosed(object? sender, EventArgs e)
    {
        ShowResolution();
        ResolutionCombo.Visibility = Visibility.Collapsed;
        OnPicturesChanged();
    }

    private void ShowResolution() =>
        ResolutionText.Text = ResolutionCombo.SelectedItem is Choice choice ? choice.Title : string.Empty;

    private async void ImportButton_Click(object sender, RoutedEventArgs e)
    {
        if (_deck is null || _export is not null)
        {
            return;
        }

        if (_finished)
        {
            Close();
            return;
        }

        ReadSettings();
        _persistSettings();
        var slides = _deck.Info.Slides.Where(slide => _settings.IncludeHidden || !slide.Hidden).ToArray();
        if (slides.Length == 0)
        {
            Summary.Text = UiStrings.Get("Code_PowerPointImportWindow_EverySlideInThisDeckIs");
            return;
        }

        // SVG is read from the clipboard, so what was there is kept and put back.
        var clipboard = _settings.Pictures == SlidePictures.Png ? null : SlideClipboard.Snapshot.Take();
        _export = new CancellationTokenSource();
        SetBusy(true, slides.Length);
        IReadOnlyList<SlidePicture> pictures;
        try
        {
            var progress = new Progress<int>(done =>
            {
                Progress.Value = done;
                Summary.Text = UiStrings.Format("Code_PowerPointImportWindow_Slide0Of1", Math.Min(done + 1, slides.Length), slides.Length);
            });
            pictures = await _deck.ExportAsync(
                slides,
                _settings.Pictures,
                _settings.PngWidth,
                SvgImageCodec.CanDrawAsAuthored,
                progress,
                _export.Token);
        }
        catch (OperationCanceledException)
        {
            clipboard?.Restore();
            Summary.Text = string.Empty;
            SetBusy(false, 0);
            return;
        }
        catch (Exception exception)
        {
            clipboard?.Restore();
            Summary.Text = exception.Message;
            SetBusy(false, 0);
            return;
        }
        finally
        {
            _export?.Dispose();
            _export = null;
        }

        var restored = clipboard?.Restore() ?? true;
        Result = new DeckImport(_deck.Info, pictures, _settings.Arrangement, _settings.Frames);

        var notes = new List<string>();
        var fonts = pictures.Count(picture => picture.Fallback == SlideFallback.Fonts);
        var capture = pictures.Count(picture => picture.Fallback == SlideFallback.Capture);
        if (fonts > 0)
        {
            notes.Add(UiStrings.Format(fonts == 1 ? "Import_MissingFonts_One" : "Import_MissingFonts_Many", fonts));
        }

        if (capture > 0)
        {
            notes.Add(UiStrings.Format(capture == 1 ? "Import_MissingVector_One" : "Import_MissingVector_Many", capture));
        }

        if (!restored)
        {
            notes.Add(UiStrings.Get("Code_PowerPointImportWindow_WhatWasOnTheClipboardBefore"));
        }

        if (notes.Count == 0)
        {
            Close();
            return;
        }

        // The dialog stays open to show why some slides are PNG.
        _finished = true;
        SetBusy(false, 0);
        Options.IsEnabled = false;
        Summary.Text = string.Join(Environment.NewLine, notes);
        ImportButton.Content = UiStrings.Get("Code_PowerPointImportWindow_Done");
        CancelButton.Visibility = Visibility.Collapsed;
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e)
    {
        if (_export is not null)
        {
            _export.Cancel();
            return;
        }

        Close();
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        // While the resolution list is open, Escape closes the list and leaves the dialog open.
        if (e.Key != Key.Escape || ResolutionCombo.IsDropDownOpen)
        {
            return;
        }

        if (_finished)
        {
            Close();
        }
        else
        {
            CancelButton_Click(this, new RoutedEventArgs());
        }

        e.Handled = true;
    }

    private void Window_Closing(object? sender, CancelEventArgs e) => _export?.Cancel();

    private async void Window_Closed(object? sender, EventArgs e)
    {
        _closed = true;
        if (_deck is { } deck)
        {
            _deck = null;
            await deck.DisposeAsync();
        }
    }

    private void ReadSettings()
    {
        _settings.Pictures = _pictures;
        _settings.PngWidth = ResolutionCombo.SelectedItem is Choice { Value: int width }
            ? width
            : PowerPointImportSettings.DefaultPngWidth;
        _settings.Arrangement = _arrangement;
        _settings.Frames = FramesSwitch.IsChecked == true;
        _settings.IncludeHidden = HiddenSwitch.IsChecked == true;
    }

    private void SetBusy(bool busy, int total)
    {
        Options.IsEnabled = !busy;
        ImportButton.IsEnabled = !busy;
        Progress.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
        Progress.Maximum = Math.Max(1, total);
        Progress.Value = 0;
        if (busy)
        {
            Summary.Text = UiStrings.Format("Code_PowerPointImportWindow_Slide1Of0", total);
        }
    }

    /// <summary>
    /// A row of tiles of which one is chosen, drawn like the pictured rows in Preferences.
    /// </summary>
    private void AddTiles<T>(
        UniformGrid host,
        string name,
        T current,
        Action<T> choose,
        Action? onChanged,
        IReadOnlyList<(T Value, (FrameworkElement Content, string Title) Tile)> choices)
        where T : struct, Enum
    {
        var tiles = new List<ToggleButton>();
        foreach (var (value, (content, title)) in choices)
        {
            var tile = new ToggleButton
            {
                Style = (Style)FindResource("SettingsSampleSegment"),
                Content = content,
                IsChecked = value.Equals(current),
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
            };
            AutomationProperties.SetName(tile, $"{name}: {title}");
            tile.Click += (_, _) =>
            {
                foreach (var other in tiles)
                {
                    other.IsChecked = ReferenceEquals(other, tile);
                }

                choose(value);
                onChanged?.Invoke();
            };
            tiles.Add(tile);
            host.Children.Add(tile);
        }
    }

    private (FrameworkElement Content, string Title) TextTile(string title, string description)
    {
        var content = new StackPanel();
        content.Children.Add(new TextBlock
        {
            Text = title,
            FontFamily = new FontFamily("Segoe UI"),
            FontSize = 13,
            FontWeight = FontWeights.SemiBold,
            Foreground = (Brush)FindResource("SettingsTextBrush"),
            TextAlignment = TextAlignment.Center,
        });
        content.Children.Add(new TextBlock
        {
            Style = (Style)FindResource("ImportHint"),
            Text = description,
            Margin = new Thickness(0, 4, 0, 0),
            TextAlignment = TextAlignment.Center,
        });
        return (content, title);
    }

    private (FrameworkElement Content, string Title) DrawnTile(FrameworkElement sample, string title)
    {
        var content = new StackPanel();
        sample.HorizontalAlignment = HorizontalAlignment.Center;
        content.Children.Add(sample);
        content.Children.Add(new TextBlock
        {
            Style = (Style)FindResource("SettingsValueLabel"),
            Text = title,
            Margin = new Thickness(0, 8, 0, 0),
            TextAlignment = TextAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        });
        return (content, title);
    }

    // The three layouts, with slides drawn as small cards. The first slide is in the
    // accent color to show the reading order.
    private static FrameworkElement RowPerSectionSample() => LayoutSample([(0, 0), (1, 0), (2, 0), (0, 1), (1, 1), (0, 2), (1, 2), (2, 2)]);

    private static FrameworkElement OneRowSample() => LayoutSample([(0, 1), (1, 1), (2, 1), (3, 1), (4, 1)]);

    private static FrameworkElement OneColumnSample() => LayoutSample([(2, 0), (2, 1), (2, 2)]);

    private static FrameworkElement LayoutSample(IReadOnlyList<(int Column, int Row)> slides)
    {
        const double SlideWidth = 10;
        const double SlideHeight = 6;
        const double Gap = 2;
        var scene = PreferencesWindow.SampleScene(LayoutSampleWidth, LayoutSampleHeight);
        var columns = slides.Max(slide => slide.Column) + 1;
        var rows = 3;
        var left = (scene.Width - (columns * SlideWidth) - ((columns - 1) * Gap)) / 2;
        var top = (scene.Height - (rows * SlideHeight) - ((rows - 1) * Gap)) / 2;
        for (var index = 0; index < slides.Count; index++)
        {
            var (column, row) = slides[index];
            PreferencesWindow.SampleBlock(
                scene,
                left + (column * (SlideWidth + Gap)),
                top + (row * (SlideHeight + Gap)),
                SlideWidth,
                SlideHeight,
                index == 0 ? PreferencesWindow.SampleAccentBrush : PreferencesWindow.SampleGhostBrush,
                radius: 1);
        }

        return PreferencesWindow.SampleFrame(scene);
    }


    // Title and IsSeparator are what the settings combo's item template binds,
    // so a choice here is drawn like one in Preferences.
    private sealed record Choice(string Title, object Value)
    {
        public bool IsSeparator => false;

        public override string ToString() => Title;
    }
}
