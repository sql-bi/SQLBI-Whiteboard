using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using SQLBI.Whiteboard.Core.Model;
using SQLBI.Whiteboard.Core.Settings;
using SQLBI.Whiteboard.Localization;

namespace SQLBI.Whiteboard;

public partial class PreferencesWindow : Window
{
    private const double DisclosureColumnWidth = 24;

    private readonly AppSettings _settings;
    private readonly Action _applied;
    private readonly IReadOnlyList<DisplayMonitor> _monitors;
    private string? _selectedCategory;
    private bool _suppressChange;

    // The Eraser's pictures, and the Insert button's, are drawn from the Layout
    // setting, which sits in the same list and can change under them. Held as
    // the act of redrawing one editor, because rebuilding the list would lose
    // the scroll position and the rows anyone had opened.
    private readonly List<Action> _layoutFollowers = [];

    public PreferencesWindow(AppSettings settings, Action applied)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(applied);
        _settings = settings;
        _applied = applied;
        _monitors = MonitorStartupPlacement.Enumerate();
        InitializeComponent();
        Rebuild();
    }

    private void Window_Loaded(object sender, RoutedEventArgs e) => SearchBox.Focus();

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape)
        {
            return;
        }

        Close();
        e.Handled = true;
    }

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        var empty = string.IsNullOrEmpty(SearchBox.Text);
        SearchPlaceholder.Visibility = empty ? Visibility.Visible : Visibility.Collapsed;

        // Nothing to clear while the box is empty, and a permanent cross beside
        // the placeholder would read as a button that does nothing.
        SearchClear.Visibility = empty ? Visibility.Collapsed : Visibility.Visible;
        Rebuild();
    }

    private void SearchClear_Click(object sender, RoutedEventArgs e)
    {
        SearchBox.Clear();
        SearchBox.Focus();
    }

    private void Rebuild()
    {
        var query = SearchBox.Text;
        var matching = SettingsCatalog.Filter(query, category: null, _settings);
        var visibleCategories = SettingsCatalog.CategoriesFor(matching);
        if (_selectedCategory is not null &&
            !visibleCategories.Contains(_selectedCategory, StringComparer.Ordinal))
        {
            _selectedCategory = null;
        }

        var visible = SettingsCatalog.Filter(query, _selectedCategory, _settings);
        RebuildCategories(visibleCategories);
        RebuildSettings(visible, query);
    }

    private void RebuildCategories(IReadOnlyList<string> categories)
    {
        CategoryHost.Children.Clear();
        foreach (var category in categories)
        {
            var button = new ToggleButton
            {
                Style = (Style)FindResource("SettingsCategoryButton"),
                Content = SettingsCatalog.CategoryTitle(category),
                Tag = category,
                IsChecked = category == _selectedCategory,
            };
            button.Click += CategoryButton_Click;
            CategoryHost.Children.Add(button);
        }
    }

    private void CategoryButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not ToggleButton { Tag: string category })
        {
            return;
        }

        _selectedCategory = category == _selectedCategory ? null : category;
        Rebuild();
    }

    private void RebuildSettings(IReadOnlyList<SettingDescriptor> settings, string? query)
    {
        SettingsHost.Children.Clear();
        _layoutFollowers.Clear();
        var empty = settings.Count == 0;
        EmptyState.Visibility = empty ? Visibility.Visible : Visibility.Collapsed;
        if (empty)
        {
            return;
        }

        var showHeadings = DistinctCategoryCount(settings) > 1;
        string? lastCategory = null;
        var firstHeading = true;
        _suppressChange = true;
        try
        {
            foreach (var setting in settings)
            {
                if (showHeadings && setting.Category != lastCategory)
                {
                    var heading = new TextBlock
                    {
                        Style = (Style)FindResource("SettingsHeading"),
                        Text = SettingsCatalog.CategoryTitle(setting.Category).ToUpperInvariant(),
                    };
                    if (firstHeading)
                    {
                        heading.Margin = new Thickness(4, 0, 4, 4);
                        firstHeading = false;
                    }

                    SettingsHost.Children.Add(heading);
                    lastCategory = setting.Category;
                }

                SettingsHost.Children.Add(CreateRow(setting, query));
            }
        }
        finally
        {
            _suppressChange = false;
        }
    }

    // Search matches are marked where they are rather than only counted, so a
    // row shows why it is in the list. The term is matched exactly as the
    // search matched it - one case-insensitive substring - so only what the
    // search found is marked.
    private void FillText(TextBlock block, string text, string? query)
    {
        block.Inlines.Clear();
        var term = query?.Trim();
        if (string.IsNullOrEmpty(term))
        {
            block.Text = text;
            return;
        }

        var highlight = (Brush)FindResource("SettingsHighlightBrush");
        var start = 0;
        while (SettingsCatalog.MatchIndex(text, term, start) is var hit && hit >= 0)
        {
            if (hit > start)
            {
                block.Inlines.Add(new Run(text[start..hit]));
            }

            block.Inlines.Add(new Run(text.Substring(hit, term.Length)) { Background = highlight });
            start = hit + term.Length;
        }

        block.Inlines.Add(new Run(text[start..]));
    }

    // The row's own words: the title, the one line always under it, and the
    // prose that appears only when the chevron is asked for it.
    private StackPanel CreateCopy(SettingDescriptor setting, string? query)
    {
        var copy = new StackPanel();
        var title = new TextBlock { Style = (Style)FindResource("SettingsTitle") };
        FillText(title, setting.Title, query);
        copy.Children.Add(title);

        var summary = new TextBlock { Style = (Style)FindResource("SettingsSummary") };
        FillText(summary, setting.Summary, query);

        // The chevron goes under the title and in front of the summary, next to
        // the words it opens. It is not on the right-hand edge of the row,
        // because the editors are there and two of them carry chevrons of their
        // own that a disclosure beside them would be mistaken for.
        var summaryRow = new Grid();
        summaryRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(DisclosureColumnWidth) });
        summaryRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        Grid.SetColumn(summary, 1);
        summaryRow.Children.Add(summary);
        copy.Children.Add(summaryRow);

        // A setting whose summary is the whole story gets no chevron, because
        // there is no description for it to open. Its
        // summary still keeps the indent, so the column of them stays straight.
        if (setting.Description.Length == 0)
        {
            return copy;
        }

        var detail = new TextBlock
        {
            Style = (Style)FindResource("SettingsDescription"),
            Margin = new Thickness(DisclosureColumnWidth, 6, 0, 2),
            Visibility = Visibility.Collapsed,
        };
        FillText(detail, setting.Description, query);
        copy.Children.Add(detail);

        var disclosure = new ToggleButton
        {
            Style = (Style)FindResource("SettingsDisclosure"),
            ToolTip = UiStrings.Format("Settings_PreferencesWindow_More", setting.Title),
        };
        AutomationProperties.SetName(disclosure, UiStrings.Format("Settings_PreferencesWindow_More", setting.Title));
        disclosure.Checked += (_, _) => detail.Visibility = Visibility.Visible;
        disclosure.Unchecked += (_, _) => detail.Visibility = Visibility.Collapsed;

        // The match is only in the description, which the closed row does not
        // show. Marking the chevron shows where it is without opening the row
        // while someone is still typing.
        if (SettingsCatalog.MatchesDescriptionOnly(setting, query))
        {
            disclosure.Background = (Brush)FindResource("SettingsHighlightBrush");
        }

        summaryRow.Children.Add(disclosure);
        return copy;
    }

    private Border CreateRow(SettingDescriptor setting, string? query)
    {
        var editor = CreateEditor(setting);

        // Outside Custom, a group switch is greyed rather than hidden, so it
        // still shows what Custom is holding, because that arrangement is what
        // choosing Custom gives.
        editor.IsEnabled = setting.EnabledWhen is null || setting.EnabledWhen(_settings);
        var body = new Grid();
        body.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        body.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        body.Children.Add(CreateCopy(setting, query));

        if (setting.Editor == SettingEditorKind.DoubleRange)
        {
            var slider = (Slider)editor;
            var value = new TextBlock
            {
                Style = (Style)FindResource("SettingsValueLabel"),
                Text = FormatRangeValue(setting, slider.Value),
            };
            slider.ValueChanged += (_, _) => value.Text = FormatRangeValue(setting, slider.Value);
            Grid.SetColumn(value, 1);
            Grid.SetRow(slider, 1);
            Grid.SetColumnSpan(slider, 2);
            body.Children.Add(value);
            body.Children.Add(slider);
        }
        else if (!BesideTheCopy(setting) && setting.Editor is
                 SettingEditorKind.OrderedList or
                 SettingEditorKind.LaserWeightChoice or
                 SettingEditorKind.PenButtonChoice or
                 SettingEditorKind.ToolbarPlacementChoice or
                 SettingEditorKind.ToolbarLayoutChoice or
                 SettingEditorKind.EraserButtonChoice or
                 SettingEditorKind.DrawnChoice)
        {
            Grid.SetRow(editor, 1);
            Grid.SetColumnSpan(editor, 2);
            editor.Margin = new Thickness(0, 8, 0, 0);
            body.Children.Add(editor);
        }
        else
        {
            Grid.SetColumn(editor, 1);
            editor.Margin = new Thickness(16, 0, 0, 0);
            editor.VerticalAlignment = VerticalAlignment.Center;
            body.Children.Add(editor);
        }

        return new Border
        {
            Style = (Style)FindResource("SettingsRow"),
            Child = body,
        };
    }

    /// <summary>
    /// Whether a drawn row puts its pictures where a combo goes, beside the
    /// words, rather than on a line of their own below them. The Mode category
    /// is the one place this is asked: its five rows have to be on the screen
    /// together at the dialog's default size, and a line of its own costs a row
    /// the height of the words above it again. The other drawn rows keep the
    /// full width, where three or four pictures need it.
    /// </summary>
    private static bool BesideTheCopy(SettingDescriptor setting) =>
        setting.Editor == SettingEditorKind.DrawnChoice &&
        setting.Category == SettingsCatalog.Mode;

    private FrameworkElement CreateEditor(SettingDescriptor setting) =>
        setting.Editor switch
        {
            SettingEditorKind.BooleanSwitch or SettingEditorKind.BooleanCheckbox => CreateSwitch(setting),
            SettingEditorKind.DoubleRange => CreateSlider(setting),
            SettingEditorKind.MonitorChoice => CreateMonitorCombo(),
            SettingEditorKind.OrderedList => CreateOrderedList(setting),
            SettingEditorKind.LaserWeightChoice => CreateLaserWeightChoice(setting),
            SettingEditorKind.PenButtonChoice =>
                CreateSampleChoice(setting, CreatePenButtonSample),
            SettingEditorKind.ToolbarPlacementChoice =>
                CreateSampleChoice(setting, CreateToolbarPlacementSample),
            SettingEditorKind.ToolbarLayoutChoice =>
                CreateSampleChoice(setting, CreateToolbarLayoutSample),
            SettingEditorKind.EraserButtonChoice => CreateEraserButtonChoice(setting),
            SettingEditorKind.DrawnChoice => CreateDrawnChoice(setting),
            _ => CreateEnumCombo(setting),
        };

    // Options that are drawn rather than named: each is a sample under its own
    // label, and the row of them behaves as one choice. A compact row is the
    // same thing at the smaller size the rows added in 1.6.0 are drawn at, so
    // that the Mode category fits the dialog without scrolling.
    private FrameworkElement CreateSampleChoice(
        SettingDescriptor setting,
        Func<string, FrameworkElement?> sampleFor,
        bool compact = false)
    {
        var host = new ReflowingSegments(SegmentWidthFor(setting, compact));
        var segments = new List<ToggleButton>();
        foreach (var choice in setting.Choices)
        {
            if (sampleFor(choice.Id) is not { } sample)
            {
                continue;
            }

            var content = new StackPanel { HorizontalAlignment = HorizontalAlignment.Stretch };

            // The sample is drawn at a fixed size and then allowed to shrink
            // with the column. Left to its own width it overflowed a narrowed
            // dialog and was clipped, edges first, which is harder to read than
            // a smaller picture.
            sample.HorizontalAlignment = HorizontalAlignment.Center;
            content.Children.Add(new Viewbox
            {
                Child = sample,
                Stretch = Stretch.Uniform,
                StretchDirection = StretchDirection.DownOnly,
                MaxWidth = sample.Width > 0 ? sample.Width : double.PositiveInfinity,
                HorizontalAlignment = HorizontalAlignment.Center,
            });

            // Wrapping runs out at the longest word, and a clipped word reads as
            // a different one. Past that point the picture carries the meaning,
            // and the tooltip still spells it out.
            content.Children.Add(new TextBlock
            {
                Style = (Style)FindResource("SettingsValueLabel"),
                Text = choice.Title,
                Margin = new Thickness(0, compact ? 4 : 8, 0, 0),
                TextWrapping = TextWrapping.Wrap,
                TextTrimming = TextTrimming.CharacterEllipsis,
                TextAlignment = TextAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Stretch,
            });

            var segment = new ToggleButton
            {
                Style = (Style)FindResource(compact
                    ? "SettingsCompactSampleSegment"
                    : "SettingsSampleSegment"),
                Content = content,
                IsChecked = choice.Id == CurrentEnumId(setting),
                Tag = choice.Id,
                ToolTip = choice.Title,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
            };

            // A picture has no text to be read out, and the label under it is
            // the choice alone - so the setting is named with it, as the switch
            // these rows replaced was named.
            AutomationProperties.SetName(segment, UiStrings.Format("Pattern_LabelValue", setting.Title, choice.Title));
            segment.Click += (_, _) =>
            {
                foreach (var other in segments)
                {
                    other.IsChecked = ReferenceEquals(other, segment);
                }

                SetEnum(setting, choice.Id);
            };
            segments.Add(segment);
            host.Children.Add(segment);
        }

        return host;
    }

    /// <summary>
    /// The width below which a segment cannot hold the longest English word in a
    /// label - "Bottom" is 44px at the 12px label size, and the padding and
    /// border take the rest. A word too long for its line overflows and is
    /// clipped rather than wrapped or trimmed, so it reads as a different word;
    /// <see cref="SegmentWidthFor"/> widens a row whose words are longer, as
    /// translated labels often are.
    /// </summary>
    private const double StandardSegmentWidth = 82;

    /// <summary>
    /// The same for a compact segment, whose padding is smaller by half and
    /// whose picture is 40 wide: below this the picture is shrunk to fit
    /// instead, and a checked segment would then draw it smaller than the
    /// others by the two pixels its thicker border takes.
    /// </summary>
    private const double CompactSegmentWidth = 64;

    /// <summary>
    /// What a segment adds around its label: a 3px margin and 6px of padding on
    /// each side, the 2px border of a checked segment, and 2px to spare.
    /// </summary>
    private const double SegmentChrome = 24;

    /// <summary>
    /// The narrowest a row's segments can be with every word of every label
    /// whole: the widest word, measured in the label style, plus the chrome.
    /// Chinese, Japanese, and Korean text breaks between any two characters, so
    /// there the widest character is what has to fit.
    /// </summary>
    private double SegmentWidthFor(SettingDescriptor setting, bool compact)
    {
        var label = new TextBlock { Style = (Style)FindResource("SettingsValueLabel") };
        var typeface = new Typeface(label.FontFamily, label.FontStyle, label.FontWeight, label.FontStretch);
        var pixelsPerDip = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        double Width(string text) => new FormattedText(
            text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, typeface,
            label.FontSize, Brushes.Black, pixelsPerDip).Width;

        var widest = setting.Choices
            .SelectMany(choice => choice.Title.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
            .SelectMany(word => word.Any(BreaksAnywhere) ? word.Select(c => c.ToString()) : [word])
            .Select(Width)
            .DefaultIfEmpty(0)
            .Max();
        return Math.Max(compact ? CompactSegmentWidth : StandardSegmentWidth, Math.Ceiling(widest) + SegmentChrome);
    }

    private static bool BreaksAnywhere(char c) => c is >= '\u2E80' and <= '\u9FFF' or >= '\uAC00' and <= '\uD7AF' or >= '\uF900' and <= '\uFAFF';

    /// <summary>
    /// A row of drawn choices that takes a second row rather than squeezing its
    /// labels, below the width one of them needs.
    /// </summary>
    private sealed class ReflowingSegments(double minimumSegmentWidth) : Panel
    {
        private readonly double _minimumSegmentWidth = minimumSegmentWidth;

        // The width a row is measured against and the width it is finally given
        // are not the same here: measurement arrives far narrower than the
        // arrangement, so a count settled during measure put five choices on
        // three columns in a row with room for all five. Arrange has the real
        // width, so that is what the count is taken from, and the children are
        // measured again if it disagrees with what measure assumed.
        protected override Size MeasureOverride(Size availableSize)
        {
            var count = InternalChildren.Count;
            if (count == 0)
            {
                return default;
            }

            var columns = ColumnsFor(availableSize.Width, count);
            var cell = MeasureCells(columns, availableSize.Width, count);
            return new Size(
                double.IsInfinity(availableSize.Width)
                    ? cell.Width * columns
                    : availableSize.Width,
                cell.Height * RowsFor(count, columns));
        }

        protected override Size ArrangeOverride(Size finalSize)
        {
            var count = InternalChildren.Count;
            if (count == 0)
            {
                return finalSize;
            }

            var columns = ColumnsFor(finalSize.Width, count);
            MeasureCells(columns, finalSize.Width, count);

            var cellWidth = finalSize.Width / columns;
            var cellHeight = finalSize.Height / RowsFor(count, columns);
            for (var index = 0; index < count; index++)
            {
                InternalChildren[index].Arrange(new Rect(
                    index % columns * cellWidth,
                    index / columns * cellHeight,
                    cellWidth,
                    cellHeight));
            }

            return finalSize;
        }

        private int ColumnsFor(double width, int count) => Math.Clamp(
            double.IsInfinity(width) ? count : (int)(width / _minimumSegmentWidth),
            1,
            count);

        private static int RowsFor(int count, int columns) =>
            ((count - 1) / columns) + 1;

        private Size MeasureCells(int columns, double width, int count)
        {
            var cellWidth = double.IsInfinity(width)
                ? _minimumSegmentWidth
                : width / columns;
            var tallest = 0d;
            for (var index = 0; index < count; index++)
            {
                var child = InternalChildren[index];
                child.Measure(new Size(cellWidth, double.PositiveInfinity));
                tallest = Math.Max(tallest, child.DesiredSize.Height);
            }

            return new Size(cellWidth, tallest);
        }
    }

    internal static readonly Brush SampleInkBrush = Frozen(0xFF374151);
    internal static readonly Brush SampleGhostBrush = Frozen(0x59374151);
    private static readonly Brush SampleBoardBrush = Frozen(0xFFFFFFFF);
    private static readonly Brush SampleEdgeBrush = Frozen(0xFFD1D5DB);
    internal static readonly Brush SampleAccentBrush = Frozen(0xFF2563EB);

    private static Brush Frozen(uint argb)
    {
        var brush = new SolidColorBrush(Color.FromArgb(
            (byte)(argb >> 24),
            (byte)(argb >> 16),
            (byte)(argb >> 8),
            (byte)argb));
        brush.Freeze();
        return brush;
    }

    // The laser lays a fading trail behind a bright head; the straight line
    // takes the same unsteady stroke and draws it straight.
    private FrameworkElement? CreatePenButtonSample(string id)
    {
        if (!Enum.TryParse<PenButtonAction>(id, out var action))
        {
            return null;
        }

        var canvas = new Canvas { Width = 84, Height = 34 };
        if (action == PenButtonAction.Laser)
        {
            for (var step = 0; step < 7; step++)
            {
                var fraction = step / 6d;
                var size = 3 + (7 * fraction);
                var trail = new Ellipse
                {
                    Width = size,
                    Height = size,
                    Fill = Frozen((uint)((byte)(40 + (190 * fraction)) << 24) |
                                  ((uint)LaserSettings.TrailRed << 16) |
                                  ((uint)LaserSettings.TrailGreen << 8) |
                                  LaserSettings.TrailBlue),
                };
                Canvas.SetLeft(trail, 8 + (fraction * 60) - (size / 2));
                Canvas.SetTop(trail, 17 - (size / 2) - (Math.Sin(fraction * 3) * 5));
                canvas.Children.Add(trail);
            }

            return canvas;
        }

        canvas.Children.Add(new Polyline
        {
            Points = [
                new Point(6, 24), new Point(20, 12), new Point(34, 22),
                new Point(48, 10), new Point(62, 20), new Point(78, 12),
            ],
            Stroke = SampleGhostBrush,
            StrokeThickness = 2,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
            StrokeLineJoin = PenLineJoin.Round,
        });

        var ruled = new Rectangle
        {
            Width = 72,
            Height = 4,
            RadiusX = 2,
            RadiusY = 2,
            Fill = SampleInkBrush,
        };
        Canvas.SetLeft(ruled, 6);
        Canvas.SetTop(ruled, 15);
        canvas.Children.Add(ruled);
        return canvas;
    }

    // A board with the toolbar in it, so each choice shows the corner instead of naming it.
    private FrameworkElement? CreateToolbarPlacementSample(string id)
    {
        if (!Enum.TryParse<ToolbarPlacement>(id, out var placement))
        {
            return null;
        }

        var bar = new Border
        {
            Width = placement == ToolbarPlacement.BottomCenter ? 30 : 24,
            Height = 7,
            CornerRadius = new CornerRadius(3.5),
            Background = SampleAccentBrush,
            Margin = new Thickness(5),
            HorizontalAlignment = placement switch
            {
                ToolbarPlacement.TopLeft or ToolbarPlacement.BottomLeft =>
                    HorizontalAlignment.Left,
                ToolbarPlacement.BottomCenter => HorizontalAlignment.Center,
                _ => HorizontalAlignment.Right,
            },
            VerticalAlignment = placement is ToolbarPlacement.TopLeft or ToolbarPlacement.TopRight
                ? VerticalAlignment.Top
                : VerticalAlignment.Bottom,
        };

        return new Border
        {
            Width = 76,
            Height = 46,
            CornerRadius = new CornerRadius(6),
            Background = SampleBoardBrush,
            BorderBrush = SampleEdgeBrush,
            BorderThickness = new Thickness(1),
            Child = bar,
        };
    }

    // A miniature of the ink flyout each layout produces.
    private FrameworkElement? CreateToolbarLayoutSample(string id) =>
        Enum.TryParse<CalligraphyAccess>(id, out var access)
            ? SampleBoard(SampleToolbarRows(access))
            : null;

    // The Eraser's two pictures are the same toolbar twice, drawn in whichever
    // arrangement Layout has chosen, differing only in the Eraser itself - which
    // is in the accent color because it is the only difference.
    private FrameworkElement CreateEraserButtonSample(string id)
    {
        var access = _settings.CalligraphyAccess;
        var rows = SampleToolbarRows(access);
        var eraser = SampleEraser(shown: id == SettingsCatalog.BooleanChoice.On);
        if (access == CalligraphyAccess.DualPalette)
        {
            // Its own row under the palette, which is where it goes there. The
            // row is added either way, so that turning the Eraser on adds the
            // Eraser rather than moving everything else.
            var row = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Margin = new Thickness(0, 2, 0, 2),
            };
            row.Children.Add(eraser);
            rows.Children.Add(row);
        }
        else
        {
            ((StackPanel)rows.Children[^1]).Children.Add(eraser);
        }

        return SampleBoard(rows);
    }

    private static StackPanel SampleToolbarRows(CalligraphyAccess access)
    {
        var rows = new StackPanel
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };

        switch (access)
        {
            case CalligraphyAccess.DualPalette:
                // Two tools' colors and sizes, both on show at once.
                rows.Children.Add(SampleChipRow(4, chevron: false, nibs: false));
                rows.Children.Add(SampleChipRow(4, chevron: false, nibs: false));
                break;
            case CalligraphyAccess.Chevron:
                // One compact bar, the second tool behind a chevron.
                rows.Children.Add(SampleChipRow(4, chevron: true, nibs: false));
                break;
            default:
                // One bar, the nibs trailing the size chips.
                rows.Children.Add(SampleChipRow(3, chevron: false, nibs: true));
                break;
        }

        return rows;
    }

    // Hidden rather than absent when the Eraser is off, so that the two pictures
    // are the same picture in everything but the one icon.
    private System.Windows.Shapes.Path SampleEraser(bool shown) => new()
    {
        Width = 10,
        Height = 10,
        Stretch = Stretch.Uniform,
        Fill = SampleAccentBrush,
        Data = (Geometry)FindResource("EraserGeometry"),
        Margin = new Thickness(3, 0, 0, 0),
        VerticalAlignment = VerticalAlignment.Center,
        Visibility = shown ? Visibility.Visible : Visibility.Hidden,
    };

    // The board a toolbar miniature sits on, at the size the rows drawn before
    // 1.6.0 use.
    private static Border SampleBoard(UIElement content) => new()
    {
        Width = 76,
        Height = 46,
        CornerRadius = new CornerRadius(6),
        Background = SampleBoardBrush,
        BorderBrush = SampleEdgeBrush,
        BorderThickness = new Thickness(1),
        Child = content,
    };

    private static StackPanel SampleChipRow(int chips, bool chevron, bool nibs)
    {
        var row = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 2, 0, 2),
        };

        for (var index = 0; index < chips; index++)
        {
            var size = nibs ? 5 + (index * 2) : 8;
            row.Children.Add(new Ellipse
            {
                Width = size,
                Height = size,
                Margin = new Thickness(2, 0, 2, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Fill = index == 0 ? SampleAccentBrush : SampleGhostBrush,
            });
        }

        if (chevron)
        {
            row.Children.Add(new Polyline
            {
                Points = [new Point(0, 0), new Point(4, 4), new Point(8, 0)],
                Stroke = SampleInkBrush,
                StrokeThickness = 1.6,
                Margin = new Thickness(3, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
            });
        }

        if (nibs)
        {
            for (var index = 0; index < 2; index++)
            {
                row.Children.Add(new Rectangle
                {
                    Width = 7,
                    Height = index == 0 ? 7 : 3,
                    RadiusX = 1.5,
                    RadiusY = 1.5,
                    Margin = new Thickness(3, 0, 0, 0),
                    VerticalAlignment = VerticalAlignment.Center,
                    Fill = SampleInkBrush,
                });
            }
        }

        return row;
    }

    private FrameworkElement CreateEraserButtonChoice(SettingDescriptor setting) =>
        CreateFollowingChoice(setting, CreateEraserButtonSample);

    /// <summary>
    /// A drawn choice whose pictures hold a toolbar, and are therefore stale as
    /// soon as Layout chooses another arrangement. The samples are built again
    /// into the same holder, so the row keeps its place and the list is not
    /// rebuilt.
    /// </summary>
    private FrameworkElement CreateFollowingChoice(
        SettingDescriptor setting,
        Func<string, FrameworkElement?> sampleFor,
        bool compact = false)
    {
        var holder = new ContentControl
        {
            Focusable = false,
            Content = CreateSampleChoice(setting, sampleFor, compact),
        };
        _layoutFollowers.Add(() => holder.Content = CreateSampleChoice(setting, sampleFor, compact));
        return holder;
    }

    private void RefreshLayoutFollowers()
    {
        foreach (var refresh in _layoutFollowers)
        {
            refresh();
        }
    }

    // Each option is drawn as the strokes it produces, at the same width and
    // opacity the trail itself would use, so each choice shows its result
    // instead of naming it.
    private FrameworkElement CreateLaserWeightChoice(SettingDescriptor setting) =>
        CreateSampleChoice(setting, id =>
        {
            const float LightTouch = 0.08f;
            const float FirmTouch = 0.6f;
            if (!Enum.TryParse<LaserTrailWeight>(id, out var weight))
            {
                return null;
            }

            var samples = new StackPanel();
            samples.Children.Add(CreateLaserSample(weight, LightTouch));
            samples.Children.Add(CreateLaserSample(weight, FirmTouch));
            return samples;
        });

    private Border CreateLaserSample(LaserTrailWeight weight, float pressure)
    {
        var minimumWidth = LaserSettings.MinimumTrailWidthFor(weight);
        var height = minimumWidth + ((LaserSettings.MaximumTrailWidth - minimumWidth) * pressure);
        var floor = LaserSettings.MinimumTrailOpacityFor(weight);
        var opacity = floor + ((1 - floor) * pressure);
        var brush = new SolidColorBrush(Color.FromArgb(
            (byte)(230 * opacity),
            LaserSettings.TrailRed,
            LaserSettings.TrailGreen,
            LaserSettings.TrailBlue));
        brush.Freeze();
        return new Border
        {
            Height = height,
            Width = 76,
            Margin = new Thickness(0, 4, 0, 4),
            CornerRadius = new CornerRadius(height / 2),
            Background = brush,
        };
    }

    private FrameworkElement CreateOrderedList(SettingDescriptor setting)
    {
        var host = new StackPanel();
        RebuildSnippetFormatOrder(host);
        host.Tag = setting;
        return host;
    }

    private void RebuildSnippetFormatOrder(StackPanel host)
    {
        host.Children.Clear();
        var order = _settings.SnippetFormatOrder;
        for (var index = 0; index < order.Count; index++)
        {
            var languageId = order[index];
            var row = new Grid { Margin = new Thickness(0, 0, 0, 4) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var label = new TextBlock
            {
                Style = (Style)FindResource("SettingsTitle"),
                Text = TextLanguageRegistry.Resolve(languageId).DisplayName,
                VerticalAlignment = VerticalAlignment.Center,
            };
            var from = index;
            var up = CreateOrderButton(
                "ChevronUpGeometry",
                UiStrings.Get("Settings_PreferencesWindow_MoveUp"),
                enabled: from > 0,
                () => MoveSnippetFormat(from, from - 1, host));
            var down = CreateOrderButton(
                "ChevronDownGeometry",
                UiStrings.Get("Settings_PreferencesWindow_MoveDown"),
                enabled: from < order.Count - 1,
                () => MoveSnippetFormat(from, from + 1, host));
            Grid.SetColumn(up, 1);
            Grid.SetColumn(down, 2);
            row.Children.Add(label);
            row.Children.Add(up);
            row.Children.Add(down);
            host.Children.Add(row);
        }
    }

    private Button CreateOrderButton(string geometryKey, string toolTip, bool enabled, Action move)
    {
        var button = new Button
        {
            Style = (Style)FindResource("SettingsOrderButton"),
            ToolTip = toolTip,
            IsEnabled = enabled,
            Content = new System.Windows.Shapes.Path
            {
                Width = 12,
                Height = 12,
                Stretch = System.Windows.Media.Stretch.Uniform,
                Fill = (System.Windows.Media.Brush)FindResource("ToolbarIconBrush"),
                Data = (System.Windows.Media.Geometry)FindResource(geometryKey),
            },
        };
        AutomationProperties.SetName(button, toolTip);
        button.Click += (_, _) =>
        {
            if (!_suppressChange)
            {
                move();
            }
        };
        return button;
    }

    private void MoveSnippetFormat(int from, int to, StackPanel host)
    {
        if (from < 0 || to < 0 ||
            from >= _settings.SnippetFormatOrder.Count ||
            to >= _settings.SnippetFormatOrder.Count)
        {
            return;
        }

        var item = _settings.SnippetFormatOrder[from];
        _settings.SnippetFormatOrder.RemoveAt(from);
        _settings.SnippetFormatOrder.Insert(to, item);
        _settings.SnippetFormatOrder = [.. TextLanguageIds.NormalizeOrder(_settings.SnippetFormatOrder)];
        RebuildSnippetFormatOrder(host);
        NotifyApplied();
    }

    private ToggleButton CreateSwitch(SettingDescriptor setting)
    {
        ToggleButton button = setting.Editor == SettingEditorKind.BooleanCheckbox
            ? new CheckBox { MinWidth = 44, MinHeight = 44, VerticalContentAlignment = VerticalAlignment.Center }
            : new ToggleButton { Style = (Style)FindResource("SettingsSwitch") };
        button.IsChecked = CurrentBoolean(setting) ?? false;
        AutomationProperties.SetName(button, setting.Title);
        button.Checked += (_, _) => SetBoolean(setting, true);
        button.Unchecked += (_, _) => SetBoolean(setting, false);
        return button;
    }

    private Slider CreateSlider(SettingDescriptor setting)
    {
        var value = setting.Id switch
        {
            SettingsCatalog.Ids.LaserFadeSeconds => _settings.Laser.FadeSeconds,
            SettingsCatalog.Ids.LaserHoldSeconds => _settings.Laser.HoldSeconds,
            SettingsCatalog.Ids.ImportHorizontalSpacing => _settings.Import.HorizontalSpacing,
            SettingsCatalog.Ids.ImportVerticalSpacing => _settings.Import.VerticalSpacing,
            _ => throw new ArgumentException("Unknown range setting.", nameof(setting)),
        };
        var slider = new Slider
        {
            Style = (Style)FindResource("SettingsSlider"),
            Minimum = setting.Minimum,
            Maximum = setting.Maximum,
            SmallChange = setting.SmallChange,
            LargeChange = setting.LargeChange,
            TickFrequency = setting.SmallChange,
            IsSnapToTickEnabled = true,
            Value = value,
        };
        AutomationProperties.SetName(slider, setting.Title);
        slider.ValueChanged += (_, _) => SetRange(setting, slider.Value);
        return slider;
    }

    private ComboBox CreateEnumCombo(SettingDescriptor setting)
    {
        var combo = new ComboBox
        {
            Style = (Style)FindResource("SettingsComboBox"),
        };
        AutomationProperties.SetName(combo, setting.Title);
        foreach (var choice in setting.Choices)
        {
            combo.Items.Add(choice);
        }

        combo.SelectedItem = setting.Choices.FirstOrDefault(choice =>
            choice.Id == CurrentEnumId(setting));
        combo.SelectionChanged += (_, _) =>
        {
            if (combo.SelectedItem is SettingChoice choice)
            {
                SetEnum(setting, choice.Id);
            }
        };
        return combo;
    }

    private ComboBox CreateMonitorCombo()
    {
        var combo = new ComboBox
        {
            Style = (Style)FindResource("SettingsComboBox"),
        };
        foreach (var item in BuildMonitorItems())
        {
            combo.Items.Add(item);
        }

        SelectMonitorItem(combo);
        combo.SelectionChanged += MonitorCombo_SelectionChanged;
        return combo;
    }

    private List<MonitorChoiceItem> BuildMonitorItems()
    {
        var items = new List<MonitorChoiceItem>
        {
            new()
            {
                Kind = StartupMonitorKind.WacomIfPresent,
                Title = UiStrings.Get("Settings_PreferencesWindow_WacomMonitor"),
            },
            new()
            {
                Kind = StartupMonitorKind.Primary,
                Title = UiStrings.Get("Settings_PreferencesWindow_PrimaryMonitor"),
            },
        };

        if (_monitors.Count > 0)
        {
            items.Add(new() { IsSeparator = true, Title = string.Empty });
            foreach (var monitor in _monitors)
            {
                items.Add(new()
                {
                    Kind = StartupMonitorKind.Named,
                    Name = monitor.DisplayName,
                    Title = monitor.DisplayName,
                });
            }
        }

        if (_settings.StartupMonitor == StartupMonitorKind.Named &&
            !string.IsNullOrWhiteSpace(_settings.StartupMonitorName) &&
            !_monitors.Any(monitor =>
                string.Equals(
                    monitor.DisplayName,
                    _settings.StartupMonitorName,
                    StringComparison.OrdinalIgnoreCase)))
        {
            items.Add(new()
            {
                Kind = StartupMonitorKind.Named,
                Name = _settings.StartupMonitorName,
                Title = UiStrings.Format("Settings_PreferencesWindow_MonitorDisconnected", _settings.StartupMonitorName),
                IsAvailable = false,
            });
        }

        return items;
    }

    private void SelectMonitorItem(ComboBox combo)
    {
        foreach (var choice in combo.Items.OfType<MonitorChoiceItem>())
        {
            var selected = choice.Kind == _settings.StartupMonitor &&
                           (choice.Kind != StartupMonitorKind.Named ||
                            string.Equals(
                                choice.Name,
                                _settings.StartupMonitorName,
                                StringComparison.OrdinalIgnoreCase));
            if (selected)
            {
                combo.SelectedItem = choice;
                return;
            }
        }

        combo.SelectedIndex = 0;
    }

    private void MonitorCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressChange ||
            sender is not ComboBox combo ||
            combo.SelectedItem is not MonitorChoiceItem choice ||
            !choice.IsAvailable ||
            choice.IsSeparator)
        {
            return;
        }

        _settings.StartupMonitor = choice.Kind;
        _settings.StartupMonitorName = choice.Kind == StartupMonitorKind.Named ? choice.Name : null;
        NotifyApplied();
    }

    /// <summary>
    /// What a boolean setting holds, or null for a setting that is not one. The
    /// same answer serves a switch, a checkbox, and the two drawn choices a
    /// boolean is offered as when a picture says more than a name.
    ///
    /// The four group rows answer with the feature set the mode resolves to
    /// rather than with the switches themselves, so that a row greyed under
    /// Teaching or Design says what that mode does instead of showing an
    /// arrangement that is not in force. Under Custom the two are the same
    /// thing, and nothing is written here, so Custom still comes back to the
    /// arrangement it was left in.
    /// </summary>
    private bool? CurrentBoolean(SettingDescriptor setting) =>
        setting.Id switch
        {
            SettingsCatalog.Ids.DesignTools => Modes.Resolve(_settings).DesignTools,
            SettingsCatalog.Ids.PropertyBar => Modes.Resolve(_settings).PropertyBar,
            SettingsCatalog.Ids.ExtendedSelection => Modes.Resolve(_settings).ExtendedSelection,
            SettingsCatalog.Ids.DepthAndDuplicate => Modes.Resolve(_settings).DepthAndDuplicate,
            SettingsCatalog.Ids.StartFullScreen => _settings.StartFullScreen,
            SettingsCatalog.Ids.EnableAutoFullScreen => _settings.EnableAutoFullScreen,
            SettingsCatalog.Ids.WarnWhenNoDigitizer => _settings.WarnWhenNoDigitizer,
            SettingsCatalog.Ids.RestoreLastSession => _settings.RestoreLastSession,
            SettingsCatalog.Ids.SuggestMouseMode => _settings.SuggestMouseMode,
            SettingsCatalog.Ids.ShowEraserButton => _settings.ShowEraserButton,
            SettingsCatalog.Ids.InsertOnToolbar => _settings.InsertOnToolbar,
            SettingsCatalog.Ids.InsertPalette => _settings.InsertPaletteShown,
            SettingsCatalog.Ids.CheckForUpdates => _settings.CheckForUpdates,
            SettingsCatalog.Ids.PauseLiveViewsWhenUnfocused => _settings.PauseLiveViewsWhenUnfocused,
            _ => null,
        };

    private string CurrentEnumId(SettingDescriptor setting) =>
        setting.Id switch
        {
            SettingsCatalog.Ids.UiLanguage => UiLanguageSelection.SupportedLanguages
                .FirstOrDefault(language => string.Equals(language.Name, _settings.InterfaceLanguage, StringComparison.OrdinalIgnoreCase))
                ?.Name ?? UiLanguageSelection.Automatic,
            SettingsCatalog.Ids.Mode => _settings.Mode.ToString(),
            SettingsCatalog.Ids.LaserHoldMode => _settings.Laser.HoldMode.ToString(),
            SettingsCatalog.Ids.LaserTrailWeight => _settings.Laser.TrailWeight.ToString(),
            SettingsCatalog.Ids.ToolbarPlacement => _settings.ToolbarPlacement.ToString(),
            SettingsCatalog.Ids.ToolbarLayout => _settings.CalligraphyAccess.ToString(),
            SettingsCatalog.Ids.FingerMode => _settings.FingerMode.ToString(),
            SettingsCatalog.Ids.MouseMode => _settings.MouseMode.ToString(),
            SettingsCatalog.Ids.AreaSelection => _settings.AreaSelection.ToString(),
            SettingsCatalog.Ids.ExtendSelection => _settings.ExtendSelection.ToString(),
            SettingsCatalog.Ids.PenButton => _settings.PenButtons.Barrel.ToString(),
            SettingsCatalog.Ids.Grid => _settings.Grid.ToString(),
            SettingsCatalog.Ids.AfterInsert => _settings.AfterInsert.ToString(),
            SettingsCatalog.Ids.LiveViewShortcut => _settings.LiveViewShortcut.ToString(),

            // A boolean offered as two pictures answers with the id of the
            // picture in force, so one read serves every drawn choice.
            _ => CurrentBoolean(setting) is { } flag
                ? flag ? SettingsCatalog.BooleanChoice.On : SettingsCatalog.BooleanChoice.Off
                : string.Empty,
        };

    private void SetBoolean(SettingDescriptor setting, bool value)
    {
        if (_suppressChange)
        {
            return;
        }

        if (setting.Id == SettingsCatalog.Ids.DesignTools)
        {
            _settings.DesignTools = value;
        }
        else if (setting.Id == SettingsCatalog.Ids.PropertyBar)
        {
            _settings.PropertyBar = value;
        }
        else if (setting.Id == SettingsCatalog.Ids.ExtendedSelection)
        {
            _settings.ExtendedSelection = value;
        }
        else if (setting.Id == SettingsCatalog.Ids.DepthAndDuplicate)
        {
            _settings.DepthAndDuplicate = value;
        }
        else if (setting.Id == SettingsCatalog.Ids.StartFullScreen)
        {
            _settings.StartFullScreen = value;
        }
        else if (setting.Id == SettingsCatalog.Ids.EnableAutoFullScreen)
        {
            _settings.EnableAutoFullScreen = value;
        }
        else if (setting.Id == SettingsCatalog.Ids.WarnWhenNoDigitizer)
        {
            _settings.WarnWhenNoDigitizer = value;
        }
        else if (setting.Id == SettingsCatalog.Ids.RestoreLastSession)
        {
            _settings.RestoreLastSession = value;
        }
        else if (setting.Id == SettingsCatalog.Ids.SuggestMouseMode)
        {
            _settings.SuggestMouseMode = value;
        }
        else if (setting.Id == SettingsCatalog.Ids.ShowEraserButton)
        {
            _settings.ShowEraserButton = value;
        }
        else if (setting.Id == SettingsCatalog.Ids.InsertOnToolbar)
        {
            _settings.InsertOnToolbar = value;
        }
        else if (setting.Id == SettingsCatalog.Ids.InsertPalette)
        {
            _settings.InsertPaletteShown = value;
        }
        else if (setting.Id == SettingsCatalog.Ids.PauseLiveViewsWhenUnfocused)
        {
            _settings.PauseLiveViewsWhenUnfocused = value;
        }
        else if (setting.Id == SettingsCatalog.Ids.CheckForUpdates)
        {
            _settings.CheckForUpdates = value;
        }
        else
        {
            return;
        }

        RebuildIfModeSetting(setting);
        NotifyApplied();
    }

    private void SetRange(SettingDescriptor setting, double value)
    {
        if (_suppressChange)
        {
            return;
        }

        switch (setting.Id)
        {
            case SettingsCatalog.Ids.LaserFadeSeconds:
                _settings.Laser.FadeSeconds = value;
                break;
            case SettingsCatalog.Ids.LaserHoldSeconds:
                _settings.Laser.HoldSeconds = value;
                break;
            case SettingsCatalog.Ids.ImportHorizontalSpacing:
                _settings.Import.HorizontalSpacing = value;
                break;
            case SettingsCatalog.Ids.ImportVerticalSpacing:
                _settings.Import.VerticalSpacing = value;
                break;
            default:
                return;
        }

        _settings.Laser = LaserSettings.Normalize(_settings.Laser);
        _settings.Import = ImportSettings.Normalize(_settings.Import);
        NotifyApplied();
    }

    private void SetEnum(SettingDescriptor setting, string id)
    {
        if (_suppressChange)
        {
            return;
        }

        switch (setting.Id)
        {
            case SettingsCatalog.Ids.UiLanguage:
                _settings.InterfaceLanguage = id == UiLanguageSelection.Automatic ? null : id;
                break;
            case SettingsCatalog.Ids.Mode
                when Enum.TryParse<BoardMode>(id, out var mode):
                _settings.Mode = mode;

                // Teaching and Design leave the four switches as they are, so
                // Custom comes back to the arrangement it was left in; what
                // changes here is only what the toggle on the View row returns
                // to.
                if (mode != BoardMode.Design)
                {
                    _settings.LastNonDesignMode = mode;
                }

                break;
            case SettingsCatalog.Ids.LaserHoldMode
                when Enum.TryParse<LaserHoldMode>(id, out var holdMode):
                _settings.Laser.HoldMode = holdMode;
                break;
            case SettingsCatalog.Ids.LaserTrailWeight
                when Enum.TryParse<LaserTrailWeight>(id, out var trailWeight):
                _settings.Laser.TrailWeight = trailWeight;
                break;
            case SettingsCatalog.Ids.ToolbarPlacement
                when Enum.TryParse<ToolbarPlacement>(id, out var placement):
                _settings.ToolbarPlacement = placement;
                break;
            case SettingsCatalog.Ids.ToolbarLayout
                when Enum.TryParse<CalligraphyAccess>(id, out var access):
                _settings.CalligraphyAccess = access;
                break;
            case SettingsCatalog.Ids.FingerMode
                when Enum.TryParse<FingerMode>(id, out var fingerMode):
                _settings.FingerMode = fingerMode;
                break;
            case SettingsCatalog.Ids.MouseMode
                when Enum.TryParse<MouseMode>(id, out var mouseMode):
                _settings.MouseMode = mouseMode;
                break;
            case SettingsCatalog.Ids.PenButton
                when Enum.TryParse<PenButtonAction>(id, out var penButton):
                _settings.PenButtons.Barrel = penButton;
                break;
            case SettingsCatalog.Ids.AreaSelection
                when Enum.TryParse<AreaSelection>(id, out var areaSelection):
                _settings.AreaSelection = areaSelection;
                break;
            case SettingsCatalog.Ids.ExtendSelection
                when Enum.TryParse<ExtendSelection>(id, out var extendSelection):
                _settings.ExtendSelection = extendSelection;
                break;
            case SettingsCatalog.Ids.AfterInsert
                when Enum.TryParse<AfterInsert>(id, out var afterInsert):
                _settings.AfterInsert = afterInsert;
                break;
            case SettingsCatalog.Ids.LiveViewShortcut
                when Enum.TryParse<LiveViewShortcut>(id, out var liveViewShortcut):
                _settings.LiveViewShortcut = liveViewShortcut;
                break;
            case SettingsCatalog.Ids.Grid
                when Enum.TryParse<GridStyle>(id, out var grid):
                _settings.Grid = grid;

                // What the View row's toggle brings back, so choosing Dots here
                // and switching the grid off leaves it Dots rather than Lines.
                if (grid != GridStyle.Off)
                {
                    _settings.LastGridStyle = grid;
                }

                break;

            // A boolean offered as two pictures arrives here with the id of the
            // picture that was pressed, and is written as the boolean it is.
            default:
                if (CurrentBoolean(setting) is not null)
                {
                    SetBoolean(setting, id == SettingsCatalog.BooleanChoice.On);
                }

                return;
        }

        // The Eraser and the Insert button are drawn into whichever toolbar
        // Layout has just chosen, so their pictures are stale the moment that
        // choice changes.
        if (setting.Id == SettingsCatalog.Ids.ToolbarLayout)
        {
            RefreshLayoutFollowers();
        }

        RebuildIfModeSetting(setting);
        NotifyApplied();
    }

    /// <summary>
    /// The Mode rows say which other rows are there at all and which of the
    /// four switches can be used, so the list is built again behind them. It
    /// waits for the handler to finish, because the control that raised the
    /// change is one of the ones about to be replaced.
    /// </summary>
    private void RebuildIfModeSetting(SettingDescriptor setting)
    {
        if (setting.Category != SettingsCatalog.Mode)
        {
            return;
        }

        Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(Rebuild));
    }

    private void NotifyApplied()
    {
        if (!_suppressChange)
        {
            _applied();
        }
    }

    private static int DistinctCategoryCount(IReadOnlyList<SettingDescriptor> settings)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var setting in settings)
        {
            seen.Add(setting.Category);
        }

        return seen.Count;
    }

    private static string FormatRangeValue(SettingDescriptor setting, double value)
    {
        var rounded = Math.Round(value, 2, MidpointRounding.AwayFromZero);
        var text = rounded.ToString(rounded == Math.Truncate(rounded) ? "0" : "0.##", CultureInfo.CurrentCulture);
        return UiStrings.Format("Pattern_ValueUnit", text, setting.Unit);
    }

    private sealed class MonitorChoiceItem
    {
        public StartupMonitorKind Kind { get; init; }

        public string? Name { get; init; }

        public required string Title { get; init; }

        public bool IsSeparator { get; init; }

        public bool IsAvailable { get; init; } = true;
    }
}
