using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using SQLBI.Whiteboard.Core.Model;
using SQLBI.Whiteboard.Core.Settings;
using SQLBI.Whiteboard.Localization;

namespace SQLBI.Whiteboard;

/// <summary>
/// The three switches the font row turns on and off for a label.
/// </summary>
public enum LabelFontStyle
{
    Bold,
    Italic,
    Underline,
}

/// <summary>
/// What the overflow menu offers for the selection as a whole, whatever it is
/// made of. These are the commands the keyboard and the View row already carry,
/// gathered where the selection is.
/// </summary>
public enum SelectionCommand
{
    Delete,
    Copy,
    Duplicate,
    BringToFront,
    BringForward,
    SendBackward,
    SendToBack,
}

/// <summary>
/// What the selected objects have in common, offered above the selection and
/// applied to all of them at once. A row is shown only when every selected
/// object satisfies its test, so the bar never offers a change that would mean
/// something different to one of the things it would change.
/// </summary>
public partial class PropertyBar : UserControl
{
    private readonly List<PropertyBarRow> _rows = [];

    /// <summary>
    /// The overflow's button and the menu it opens, built once and kept,
    /// because the selection changes only which of its items can be used.
    /// </summary>
    private readonly Button _overflowButton = new();

    private readonly Popup _overflowPopup = new();

    private readonly Dictionary<SelectionCommand, Button> _overflowItems = [];

    /// <summary>
    /// Set while the font row is brought up to the selection, so that putting a
    /// combo box where the selection already is does not read as a choice.
    /// </summary>
    private bool _updatingFontRow;

    public PropertyBar()
    {
        InitializeComponent();
        AddRow(HasPrimaryColor, BuildColorRow());
        AddRow(HasThickness, BuildThicknessRow());
        AddRow(HasFill, BuildFillRow());
        AddRow(IsConnector, BuildLineKindRow());
        AddRow(IsConnector, BuildAnchorRow(), needsDesignTools: true);
        AddRow(HasText, BuildFontRow());
        AddRow(IsShape, BuildShapeTextRow());
        AddRow(CanTurn, BuildRotateRow(), needsDesignTools: true);
        BuildOverflow();

        // The bar is hidden outright while a gesture is under way, which the
        // menu has no way of noticing on its own.
        IsVisibleChanged += (_, _) =>
        {
            if (!IsVisible)
            {
                _overflowPopup.IsOpen = false;
            }
        };
    }

    /// <summary>
    /// Which of the design-era controls the mode offers. The bar is not shown
    /// at all when its own group is off; what this decides is the rows that
    /// belong to another group - the quarter turns, the Anchors, the button
    /// that opens a shape's text - and the menu items that do.
    /// </summary>
    public FeatureSet Features { get; set; } = Modes.All;

    /// <summary>
    /// What the six pen colors mean for each kind of object: a stroke's ink, a
    /// label's text, and - as they arrive - a shape's outline and a connector's
    /// line. Each of these tests is one line, so a new kind of object joins a
    /// row rather than rewriting it.
    /// </summary>
    private static bool HasPrimaryColor(BoardObject item) =>
        item is InkStrokeObject or FreeTextBoardObject or ShapeBoardObject or ConnectorBoardObject;

    private static bool HasThickness(BoardObject item) =>
        item is InkStrokeObject or ShapeBoardObject or ConnectorBoardObject;

    private static bool HasFill(BoardObject item) => item is ShapeBoardObject;

    private static bool IsConnector(BoardObject item) => item is ConnectorBoardObject;

    private static bool IsShape(BoardObject item) => item is ShapeBoardObject;

    /// <summary>
    /// What is written in a font: a label, and a shape, which carries its own
    /// text inside it. A shape's words are colored from a row of its own,
    /// because the color swatches above already mean its outline.
    /// </summary>
    private static bool HasText(BoardObject item) => item is FreeTextBoardObject or ShapeBoardObject;

    /// <summary>
    /// What the two quarter turns apply to. A shape and a label are turned the
    /// same way - about their own centre, in steps - so they share the row.
    /// </summary>
    private static bool CanTurn(BoardObject item) => item is FreeTextBoardObject or ShapeBoardObject;

    /// <summary>
    /// A pen color chosen for everything selected.
    /// </summary>
    public event Action<uint>? ColorChosen;

    /// <summary>
    /// A pen thickness chosen for everything selected.
    /// </summary>
    public event Action<double>? ThicknessChosen;

    /// <summary>
    /// A fill chosen for every selected shape. Null is None.
    /// </summary>
    public event Action<uint?>? FillChosen;

    /// <summary>
    /// A kind chosen for every selected connector.
    /// </summary>
    public event Action<ConnectorKind>? ConnectorKindChosen;

    /// <summary>
    /// Whether every selected connector chooses its own sides: true for Auto,
    /// false for Fixed.
    /// </summary>
    public event Action<bool>? AnchorModeChosen;

    /// <summary>
    /// A font, a size, a style, or a quarter turn chosen for every selected
    /// label.
    /// </summary>
    public event Action<string>? FontChosen;

    public event Action<double>? FontSizeChosen;

    public event Action<LabelFontStyle, bool>? FontStyleChosen;

    /// <summary>
    /// A color for the text of every selected shape. A shape's outline is what
    /// the color row above means, so its words are colored here instead.
    /// </summary>
    public event Action<uint>? TextColorChosen;

    /// <summary>
    /// The Text button: type inside the one selected shape, which F2 and simply
    /// typing also do.
    /// </summary>
    public event Action? TextEditRequested;

    /// <summary>
    /// A step of the rotation, in degrees: -45 or 45, for every selected label
    /// and shape.
    /// </summary>
    public event Action<double>? RotationStepped;

    /// <summary>
    /// Something the overflow menu asks of the selection as a whole.
    /// </summary>
    public event Action<SelectionCommand>? CommandChosen;

    /// <summary>
    /// Which way the selection can still be moved through the board's depth.
    /// The four commands need two flags, because what can go to the front can
    /// go one step forward, and what can go to the back can go one step back.
    /// </summary>
    public void SetZOrderEnabled(bool canMoveForward, bool canMoveBackward)
    {
        _overflowItems[SelectionCommand.BringToFront].IsEnabled = canMoveForward;
        _overflowItems[SelectionCommand.BringForward].IsEnabled = canMoveForward;
        _overflowItems[SelectionCommand.SendBackward].IsEnabled = canMoveBackward;
        _overflowItems[SelectionCommand.SendToBack].IsEnabled = canMoveBackward;
    }

    /// <summary>
    /// Fills the bar for this selection and says whether there is a bar to show.
    /// A selection with nothing in common still gets a bar, because Delete,
    /// Copy, Duplicate, and the four depths apply to a picture, a frame, or a
    /// mixture as much as to a stroke, so the overflow alone is reason enough
    /// for the bar to appear.
    /// </summary>
    public bool Update(IReadOnlyList<BoardObject> selection)
    {
        ArgumentNullException.ThrowIfNull(selection);

        // The menu was opened for the previous selection, so it closes whenever
        // the selection changes.
        _overflowPopup.IsOpen = false;
        var shown = false;
        foreach (var row in _rows)
        {
            var applies = selection.Count > 0 &&
                          (!row.NeedsDesignTools || Features.DesignTools) &&
                          selection.All(row.AppliesTo);
            row.Content.Visibility = applies ? Visibility.Visible : Visibility.Collapsed;
            if (!applies)
            {
                continue;
            }

            row.Refresh(selection);
            row.Content.Margin = new Thickness(0, shown ? 4 : 0, 0, 0);
            shown = true;
        }

        Visibility depth = Features.DepthAndDuplicate
            ? Visibility.Visible
            : Visibility.Collapsed;
        _overflowItems[SelectionCommand.Duplicate].Visibility = depth;
        _overflowItems[SelectionCommand.BringForward].Visibility = depth;
        _overflowItems[SelectionCommand.SendBackward].Visibility = depth;
        _overflowButton.Margin = new Thickness(shown ? 4 : 0, 0, 0, 0);
        OverflowHost.Visibility = selection.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        return selection.Count > 0;
    }

    /// <summary>
    /// A pen tap raised as a click. The board's ink surface owns the stylus, so
    /// a control floating over it cannot rely on the promotion to mouse events
    /// a real mouse gets. The tool palette handles pen taps the same way.
    /// </summary>
    private void PropertyBar_PreviewStylusDown(object sender, StylusDownEventArgs e) =>
        PromoteStylusTap(this, e);

    /// <summary>
    /// The same promotion for anything the bar owns. The menu is a popup, and a
    /// popup is a window of its own, so the handler on the bar never sees a tap
    /// in it.
    /// </summary>
    private static void PromoteStylusTap(FrameworkElement root, StylusDownEventArgs e)
    {
        if (root.InputHitTest(e.GetPosition(root)) is not { } hit)
        {
            return;
        }

        // A combo box is asked for first: its own head is a ToggleButton, and
        // promoting that would check the head rather than open the list.
        for (DependencyObject? node = hit as DependencyObject;
             node is not null;
             node = node is Visual visual ? VisualTreeHelper.GetParent(visual) : null)
        {
            if (node is ComboBox combo)
            {
                combo.IsDropDownOpen = true;
                e.Handled = true;
                return;
            }
        }

        for (DependencyObject? node = hit as DependencyObject;
             node is not null;
             node = node is Visual visual ? VisualTreeHelper.GetParent(visual) : null)
        {
            if (node is ButtonBase { IsEnabled: true } button)
            {
                // A promoted click is the whole gesture, since handling it here
                // is what stops the stylus reaching the mouse path at all: a
                // toggle has to be turned over here too, or a row that reads
                // its own state would read the state it had before the tap.
                if (button is ToggleButton toggle)
                {
                    toggle.IsChecked = toggle.IsChecked != true;
                }

                button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                e.Handled = true;
                return;
            }
        }
    }

    private void AddRow(
        Func<BoardObject, bool> appliesTo,
        PropertyBarRow row,
        bool needsDesignTools = false)
    {
        row.AppliesTo = appliesTo;
        row.NeedsDesignTools = needsDesignTools;
        _rows.Add(row);
        RowHost.Children.Add(row.Content);
    }

    /// <summary>
    /// The … at the end of the bar and its menu. A popup rather than a
    /// <see cref="ContextMenu"/>, because the bar floats over the ink surface,
    /// which owns the stylus, so what opens here has to be made of buttons whose
    /// taps can be promoted the way the bar's own buttons are, which menu items
    /// cannot.
    /// </summary>
    private void BuildOverflow()
    {
        _overflowButton.Style = (Style)FindResource("PropertyBarButton");
        _overflowButton.ToolTip = UiStrings.Get("Code_PropertyBar_More");
        _overflowButton.Content = new System.Windows.Shapes.Path
        {
            Width = 18,
            Height = 18,
            Stretch = Stretch.Uniform,
            Fill = (Brush)FindResource("ToolbarIconBrush"),
            Data = (Geometry)FindResource("MoreHorizontalGeometry"),
        };
        _overflowButton.Click += (_, _) => _overflowPopup.IsOpen = !_overflowPopup.IsOpen;
        OverflowHost.Children.Add(_overflowButton);

        var items = new StackPanel();
        foreach ((SelectionCommand command, string name, string shortcut) in OverflowItems)
        {
            Button item = OverflowItem(command, name, Shortcuts.Display(shortcut));
            _overflowItems.Add(command, item);
            items.Children.Add(item);
        }

        var frame = new Border
        {
            Padding = new Thickness(4),
            CornerRadius = new CornerRadius(10),
            BorderBrush = (Brush)FindResource("ToolbarBorderBrush"),
            BorderThickness = new Thickness(1),
            Background = (Brush)FindResource("ToolbarBackgroundBrush"),
            Effect = new System.Windows.Media.Effects.DropShadowEffect
            {
                BlurRadius = 14,
                ShadowDepth = 1,
                Direction = 270,
                Opacity = 0.16,
                Color = Colors.Black,
            },

            // Room for the shadow, which a transparent popup would otherwise cut.
            Margin = new Thickness(6),
            Child = items,
        };
        Stylus.SetIsPressAndHoldEnabled(frame, false);
        frame.PreviewStylusDown += (_, e) => PromoteStylusTap(frame, e);

        _overflowPopup.Child = frame;
        _overflowPopup.PlacementTarget = _overflowButton;
        _overflowPopup.Placement = PlacementMode.Bottom;
        _overflowPopup.AllowsTransparency = true;
        _overflowPopup.StaysOpen = false;
        _overflowPopup.PopupAnimation = PopupAnimation.Fade;
        OverflowHost.Children.Add(_overflowPopup);
    }

    private Button OverflowItem(SelectionCommand command, string name, string shortcut)
    {
        var content = new DockPanel { LastChildFill = false };
        var hint = new TextBlock
        {
            Text = shortcut,
            FontFamily = new FontFamily("Segoe UI"),
            FontSize = 12,
            Margin = new Thickness(24, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Foreground = (Brush)FindResource("ToolbarHintBrush"),
        };
        DockPanel.SetDock(hint, Dock.Right);
        content.Children.Add(hint);
        content.Children.Add(new TextBlock
        {
            Text = name,
            FontFamily = new FontFamily("Segoe UI"),
            FontSize = 13,
            VerticalAlignment = VerticalAlignment.Center,
        });

        var item = new Button
        {
            Style = (Style)FindResource("PropertyBarMenuItem"),
            Content = content,
        };
        item.Click += (_, _) =>
        {
            _overflowPopup.IsOpen = false;
            CommandChosen?.Invoke(command);
        };
        return item;
    }

    /// <summary>
    /// The menu, in its order: what the selection is, then where it sits. Each
    /// item says the key that does the same thing, where there is one.
    /// </summary>
    private static IReadOnlyList<(SelectionCommand Command, string Name, string Shortcut)> OverflowItems { get; } =
    [
        (SelectionCommand.Delete, UiStrings.Get("Code_PropertyBar_Delete"), "Delete"),
        (SelectionCommand.Copy, UiStrings.Get("Code_PropertyBar_Copy"), "Ctrl+C"),
        (SelectionCommand.Duplicate, UiStrings.Get("Code_PropertyBar_Duplicate"), "Ctrl+D"),
        (SelectionCommand.BringToFront, UiStrings.Get("Code_PropertyBar_BringToFront"), string.Empty),
        (SelectionCommand.BringForward, UiStrings.Get("Code_PropertyBar_BringForward"), string.Empty),
        (SelectionCommand.SendBackward, UiStrings.Get("Code_PropertyBar_SendBackward"), string.Empty),
        (SelectionCommand.SendToBack, UiStrings.Get("Code_PropertyBar_SendToBack"), string.Empty),
    ];

    private PropertyBarRow BuildColorRow()
    {
        var host = new StackPanel { Orientation = Orientation.Horizontal };
        foreach (var swatch in InkPalettes.Pen)
        {
            var button = new ToggleButton
            {
                Style = (Style)FindResource("ColorSwatchButton"),
                Background = ToFrozenBrush(swatch.Argb),
                ToolTip = swatch.DisplayName,
                Tag = swatch.Argb,
            };
            button.Click += (_, _) => ColorChosen?.Invoke(swatch.Argb);
            host.Children.Add(button);
        }

        return new PropertyBarRow
        {
            Content = host,
            Refresh = selection =>
            {
                foreach (var button in host.Children.OfType<ToggleButton>())
                {
                    button.IsChecked = button.Tag is uint argb && Shared(selection, argb);
                }
            },
        };
    }

    private PropertyBarRow BuildThicknessRow()
    {
        var host = new StackPanel { Orientation = Orientation.Horizontal };
        foreach (var thickness in InkPalettes.PenThicknesses)
        {
            var preview = new StrokePreview
            {
                Width = 40,
                Height = 26,
                Zoom = 1,
            };
            var button = new ToggleButton
            {
                Style = (Style)FindResource("SizeChipButton"),
                Width = 48,
                Height = 34,
                Content = preview,
                Tag = thickness,
                ToolTip = UiStrings.Format("Code_MainWindow_Size00", thickness),
            };
            button.Click += (_, _) => ThicknessChosen?.Invoke(thickness);
            host.Children.Add(button);
        }

        return new PropertyBarRow
        {
            Content = host,
            Refresh = selection =>
            {
                // The preview is drawn in the kind the selection already is, so
                // a highlighter set shows highlighter nibs rather than pen ones.
                PenStyle sample = selection.OfType<InkStrokeObject>().FirstOrDefault()?.Style ??
                                  InkPalettes.DefaultPen;
                foreach (var button in host.Children.OfType<ToggleButton>())
                {
                    if (button.Tag is not double thickness)
                    {
                        continue;
                    }

                    button.IsChecked = selection.All(item => ThicknessOf(item) == thickness);
                    if (button.Content is StrokePreview preview)
                    {
                        preview.PenStyle = sample with { Thickness = thickness };
                    }
                }
            },
        };
    }

    /// <summary>
    /// Font, size, bold, italic, and underline. Every change is one step for
    /// everything selected that is written in a font, and what is shown is what
    /// they already share - a mixed selection shows an empty box rather than the
    /// first one's answer.
    /// </summary>
    private PropertyBarRow BuildFontRow()
    {
        var host = new StackPanel { Orientation = Orientation.Horizontal };
        var fonts = new ComboBox
        {
            Style = (Style)FindResource("LanguageComboBox"),
            ItemsSource = LabelStyles.Fonts,
            ItemTemplate = FontItemTemplate(),
            Width = 148,
            Height = 26,
            Margin = new Thickness(1, 0, 4, 0),
            VerticalAlignment = VerticalAlignment.Center,
            FontFamily = new FontFamily("Segoe UI"),
            FontSize = 13,
            ToolTip = UiStrings.Get("Code_PropertyBar_Font"),
        };
        fonts.SelectionChanged += (_, _) =>
        {
            if (!_updatingFontRow && fonts.SelectedItem is string font)
            {
                FontChosen?.Invoke(font);
            }
        };
        host.Children.Add(fonts);

        var sizes = new ComboBox
        {
            Style = (Style)FindResource("LanguageComboBox"),
            ItemsSource = LabelStyles.FontSizes,
            ItemTemplate = SizeItemTemplate(),
            Width = 64,
            Height = 26,
            Margin = new Thickness(0, 0, 4, 0),
            VerticalAlignment = VerticalAlignment.Center,
            FontFamily = new FontFamily("Segoe UI"),
            FontSize = 13,
            ToolTip = UiStrings.Get("Code_PropertyBar_Size"),
        };
        sizes.SelectionChanged += (_, _) =>
        {
            if (!_updatingFontRow && sizes.SelectedItem is double size)
            {
                FontSizeChosen?.Invoke(size);
            }
        };
        host.Children.Add(sizes);

        ToggleButton bold = StyleToggle(UiStrings.Get("Code_PropertyBar_B"), UiStrings.Get("Code_PropertyBar_Bold"), FontWeights.Bold, FontStyles.Normal, false);
        ToggleButton italic = StyleToggle(UiStrings.Get("Code_PropertyBar_I"), UiStrings.Get("Code_PropertyBar_Italic"), FontWeights.Normal, FontStyles.Italic, false);
        ToggleButton underline = StyleToggle(UiStrings.Get("Code_PropertyBar_U"), UiStrings.Get("Code_PropertyBar_Underline"), FontWeights.Normal, FontStyles.Normal, true);
        bold.Click += (_, _) => FontStyleChosen?.Invoke(LabelFontStyle.Bold, bold.IsChecked == true);
        italic.Click += (_, _) => FontStyleChosen?.Invoke(LabelFontStyle.Italic, italic.IsChecked == true);
        underline.Click += (_, _) =>
            FontStyleChosen?.Invoke(LabelFontStyle.Underline, underline.IsChecked == true);
        host.Children.Add(bold);
        host.Children.Add(italic);
        host.Children.Add(underline);

        return new PropertyBarRow
        {
            Content = host,
            Refresh = selection =>
            {
                TextStyle[] styles = selection.Select(TextStyleOf).OfType<TextStyle>().ToArray();
                _updatingFontRow = true;
                fonts.SelectedItem = Common(styles, style => style.FontFamily);
                sizes.SelectedItem = Common(styles, style => style.FontSize);
                bold.IsChecked = styles.All(style => style.Bold);
                italic.IsChecked = styles.All(style => style.Italic);
                underline.IsChecked = styles.All(style => style.Underline);
                _updatingFontRow = false;
            },
        };
    }

    /// <summary>
    /// The six pen colors for a shape's own words, and the button that opens
    /// the editor on them. The swatches stand beside the font row rather than
    /// replacing the color row above, which sets the shape's outline. The
    /// button acts on one shape, because there is one editor and it is placed
    /// over one shape's text box.
    /// </summary>
    private PropertyBarRow BuildShapeTextRow()
    {
        var host = new StackPanel { Orientation = Orientation.Horizontal };
        host.Children.Add(new TextBlock
        {
            Text = UiStrings.Get("Code_PropertyBar_A"),
            FontFamily = new FontFamily("Georgia"),
            FontSize = 15,
            FontWeight = FontWeights.Bold,
            Margin = new Thickness(4, 0, 6, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Foreground = (Brush)FindResource("ToolbarIconBrush"),
        });

        foreach (var swatch in InkPalettes.Pen)
        {
            var button = new ToggleButton
            {
                Style = (Style)FindResource("ColorSwatchButton"),
                Background = ToFrozenBrush(swatch.Argb),
                ToolTip = UiStrings.Format("PropertyBar_TextColor", swatch.DisplayName),
                Tag = swatch.Argb,
            };
            button.Click += (_, _) => TextColorChosen?.Invoke(swatch.Argb);
            host.Children.Add(button);
        }

        var edit = new Button
        {
            Style = (Style)FindResource("PropertyBarButton"),
            Width = 52,
            Margin = new Thickness(6, 0, 0, 0),
            ToolTip = Shortcuts.Tooltip(UiStrings.Get("Code_PropertyBar_TypeInTheShapeF2"), "F2"),
            Content = new TextBlock
            {
                Text = UiStrings.Get("Code_ImportDocument_Text"),
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = 13,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            },
        };
        edit.Click += (_, _) => TextEditRequested?.Invoke();
        host.Children.Add(edit);

        return new PropertyBarRow
        {
            Content = host,
            Refresh = selection =>
            {
                edit.Visibility = selection.Count == 1 && Features.DesignTools
                    ? Visibility.Visible
                    : Visibility.Collapsed;
                foreach (var button in host.Children.OfType<ToggleButton>())
                {
                    button.IsChecked = button.Tag is uint argb &&
                                       selection.All(item =>
                                           item is ShapeBoardObject shape && shape.TextArgb == argb);
                }
            },
        };
    }

    /// <summary>
    /// How an object's text is written, for the row that shows what the
    /// selection has in common. A shape and a label have the same five
    /// properties.
    /// </summary>
    private readonly record struct TextStyle(
        string FontFamily,
        double FontSize,
        bool Bold,
        bool Italic,
        bool Underline);

    private static TextStyle? TextStyleOf(BoardObject item) => item switch
    {
        FreeTextBoardObject label =>
            new TextStyle(label.FontFamily, label.FontSize, label.Bold, label.Italic, label.Underline),
        ShapeBoardObject shape =>
            new TextStyle(shape.FontFamily, shape.FontSize, shape.Bold, shape.Italic, shape.Underline),
        _ => null,
    };

    /// <summary>
    /// The two quarter turns, for whatever is turned about its own centre: a
    /// row of their own rather than the tail of the font row, since a shape has
    /// an angle without having a font.
    /// </summary>
    private PropertyBarRow BuildRotateRow()
    {
        var host = new StackPanel { Orientation = Orientation.Horizontal };
        host.Children.Add(RotateButton("↶", UiStrings.Get("Code_PropertyBar_Turn45Anticlockwise"), -45));
        host.Children.Add(RotateButton("↷", UiStrings.Get("Code_PropertyBar_Turn45Clockwise"), 45));
        return new PropertyBarRow
        {
            Content = host,
            Refresh = static _ => { },
        };
    }

    private ToggleButton StyleToggle(
        string glyph,
        string name,
        FontWeight weight,
        FontStyle style,
        bool underline) =>
        new()
        {
            Style = (Style)FindResource("SizeChipButton"),
            Width = 34,
            Height = 30,
            ToolTip = name,
            Content = new TextBlock
            {
                Text = glyph,
                FontFamily = new FontFamily("Georgia"),
                FontSize = 15,
                FontWeight = weight,
                FontStyle = style,
                TextDecorations = underline ? TextDecorations.Underline : null,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            },
        };

    private Button RotateButton(string glyph, string name, double degrees)
    {
        var button = new Button
        {
            Style = (Style)FindResource("PropertyBarButton"),
            ToolTip = name,
            Content = new TextBlock
            {
                Text = glyph,
                FontFamily = new FontFamily("Segoe UI Symbol"),
                FontSize = 16,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            },
        };
        button.Click += (_, _) => RotationStepped?.Invoke(degrees);
        return button;
    }

    /// <summary>
    /// Each font's name written in that font, so the list shows what it looks like.
    /// The row's own template is needed because the shared combo box style
    /// shows a language's display name.
    /// </summary>
    private static DataTemplate FontItemTemplate()
    {
        var text = new FrameworkElementFactory(typeof(TextBlock));
        text.SetBinding(TextBlock.TextProperty, new Binding());
        text.SetBinding(TextBlock.FontFamilyProperty, new Binding());
        var template = new DataTemplate { VisualTree = text };
        template.Seal();
        return template;
    }

    private static DataTemplate SizeItemTemplate()
    {
        var text = new FrameworkElementFactory(typeof(TextBlock));
        text.SetBinding(TextBlock.TextProperty, new Binding { StringFormat = "{0:0}" });
        var template = new DataTemplate { VisualTree = text };
        template.Seal();
        return template;
    }

    /// <summary>
    /// The value every selected item shares, or null when they differ.
    /// </summary>
    private static object? Common<TItem, T>(IReadOnlyList<TItem> items, Func<TItem, T> property)
        where T : notnull
    {
        if (items.Count == 0)
        {
            return null;
        }

        T first = property(items[0]);
        return items.All(item => property(item).Equals(first)) ? first : null;
    }

    /// <summary>
    /// None first, then the six pen colors as tints. A shape's fill is there to
    /// group what is inside it rather than to hide it, so None is the choice a
    /// shape starts with and the one that is always reachable.
    /// </summary>
    private PropertyBarRow BuildFillRow()
    {
        var host = new StackPanel { Orientation = Orientation.Horizontal };
        foreach (uint? fill in ShapeSettings.Fills)
        {
            var button = new ToggleButton
            {
                Style = (Style)FindResource("ColorSwatchButton"),
                Background = fill is { } argb ? ToFrozenBrush(argb) : Brushes.Transparent,
                ToolTip = fill is null
                    ? UiStrings.Get("Code_PropertyBar_NoFill")
                    : UiStrings.Format("Code_PropertyBar_0Fill",
                        InkPalettes.Pen.First(swatch => ShapeSettings.Tint(swatch.Argb) == fill).DisplayName),
                Tag = fill,
            };
            button.Click += (_, _) => FillChosen?.Invoke(fill);
            host.Children.Add(button);
        }

        return new PropertyBarRow
        {
            Content = host,
            Refresh = selection =>
            {
                foreach (var button in host.Children.OfType<ToggleButton>())
                {
                    var fill = button.Tag as uint?;
                    button.IsChecked = selection.All(item =>
                        item is ShapeBoardObject shape && shape.FillArgb == fill);
                }
            },
        };
    }

    /// <summary>
    /// Line, arrow, curved arrow: the three a connector can be, offered as the
    /// pictures of themselves the Insert row offers.
    /// </summary>
    private PropertyBarRow BuildLineKindRow()
    {
        var host = new StackPanel { Orientation = Orientation.Horizontal };
        foreach ((ConnectorKind kind, string name) in ConnectorKinds)
        {
            var button = new ToggleButton
            {
                Style = (Style)FindResource("SizeChipButton"),
                Width = 44,
                Height = 30,
                ToolTip = name,
                Tag = kind,
                Content = new System.Windows.Shapes.Path
                {
                    Width = 20,
                    Height = 20,
                    Stretch = Stretch.Uniform,
                    Fill = (Brush)FindResource("ToolbarIconBrush"),
                    Data = (Geometry)FindResource(ConnectorGeometryKey(kind)),
                },
            };
            button.Click += (_, _) => ConnectorKindChosen?.Invoke(kind);
            host.Children.Add(button);
        }

        return new PropertyBarRow
        {
            Content = host,
            Refresh = selection =>
            {
                foreach (var button in host.Children.OfType<ToggleButton>())
                {
                    button.IsChecked = button.Tag is ConnectorKind kind &&
                                       selection.All(item =>
                                           item is ConnectorBoardObject connector && connector.Kind == kind);
                }
            },
        };
    }

    /// <summary>
    /// Fixed or Auto: whether a bound end stays on the point it was dropped on,
    /// or moves to the side facing the other end as the shapes are rearranged.
    /// Its own row under the kinds, because it applies to the ends rather than
    /// to the line.
    /// </summary>
    private PropertyBarRow BuildAnchorRow()
    {
        var host = new StackPanel { Orientation = Orientation.Horizontal };
        foreach ((bool auto, string name, string tip) in AnchorModes)
        {
            var button = new ToggleButton
            {
                Style = (Style)FindResource("SizeChipButton"),
                Width = 54,
                Height = 30,
                ToolTip = tip,
                Tag = auto,
                Content = new TextBlock
                {
                    Text = name,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                },
            };
            button.Click += (_, _) => AnchorModeChosen?.Invoke(auto);
            host.Children.Add(button);
        }

        return new PropertyBarRow
        {
            Content = host,
            Refresh = selection =>
            {
                foreach (var button in host.Children.OfType<ToggleButton>())
                {
                    button.IsChecked = button.Tag is bool auto &&
                                       selection.All(item =>
                                           item is ConnectorBoardObject connector && connector.AutoRoute == auto);
                }
            },
        };
    }

    private static IReadOnlyList<(bool Auto, string Name, string Tip)> AnchorModes { get; } =
    [
        (false, UiStrings.Get("Code_PropertyBar_Fixed"), UiStrings.Get("Code_PropertyBar_KeepEachEndWhereItWas")),
        (true, UiStrings.Get("Code_PowerPointImportWindow_Auto"), UiStrings.Get("Code_PropertyBar_MoveEachEndToTheSide")),
    ];

    /// <summary>
    /// The three connectors, in the order the Insert row offers them, with the
    /// names that row uses.
    /// </summary>
    public static IReadOnlyList<(ConnectorKind Kind, string Name)> ConnectorKinds { get; } =
    [
        (ConnectorKind.Line, UiStrings.Get("Code_PropertyBar_Line")),
        (ConnectorKind.Arrow, UiStrings.Get("Code_PropertyBar_Arrow")),
        (ConnectorKind.CurvedArrow, UiStrings.Get("Code_PropertyBar_CurvedArrow")),
    ];

    public static string ConnectorGeometryKey(ConnectorKind kind) => kind switch
    {
        ConnectorKind.Line => "LineConnectorGeometry",
        ConnectorKind.CurvedArrow => "CurvedArrowConnectorGeometry",
        _ => "ArrowConnectorGeometry",
    };

    private static bool Shared(IReadOnlyList<BoardObject> selection, uint argb) =>
        selection.All(item => ColorOf(item) == argb);

    private static uint? ColorOf(BoardObject item) => item switch
    {
        InkStrokeObject stroke => stroke.Style.Argb,
        FreeTextBoardObject label => label.Argb,
        ShapeBoardObject shape => shape.OutlineArgb,
        ConnectorBoardObject connector => connector.Argb,
        _ => null,
    };

    private static double? ThicknessOf(BoardObject item) => item switch
    {
        InkStrokeObject stroke => stroke.Style.Thickness,
        ShapeBoardObject shape => shape.Thickness,
        ConnectorBoardObject connector => connector.Thickness,
        _ => null,
    };

    private static SolidColorBrush ToFrozenBrush(uint argb)
    {
        var brush = new SolidColorBrush(Color.FromArgb(
            (byte)(argb >> 24),
            (byte)(argb >> 16),
            (byte)(argb >> 8),
            (byte)argb));
        brush.Freeze();
        return brush;
    }

    private sealed class PropertyBarRow
    {
        public Func<BoardObject, bool> AppliesTo { get; set; } = static _ => false;

        /// <summary>
        /// Whether the row is one of the design tools rather than one of the
        /// bar's own: the quarter turns and the Anchors go with the handles
        /// they belong beside.
        /// </summary>
        public bool NeedsDesignTools { get; set; }

        public required Panel Content { get; init; }

        public required Action<IReadOnlyList<BoardObject>> Refresh { get; init; }
    }
}
