using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using SQLBI.Whiteboard.Core.Model;
using SQLBI.Whiteboard.Core.Settings;
using SQLBI.Whiteboard.Localization;

namespace SQLBI.Whiteboard;

public enum SessionCommand
{
    New,
    Open,
    Save,
    SaveAs,
    Import,
    Export,
    Close,
    Undo,
    Redo,
    Copy,
    Paste,
    ClearStrokes,
    FullScreen,
    CanvasOnly,
    ToggleGrid,
    ToggleDesignMode,
    BringToFront,
    SendToBack,
    BringForward,
    SendBackward,
    AddLiveView,
    AddFrame,
    ToggleFrames,
    FreezeLiveView,
    DisconnectLiveView,
    ReconnectLiveView,
    Preferences,
    About,
    InsertText,
    ToggleInsertPalette,
}

public partial class SessionChrome : UserControl
{
    private ToggleButton? _openTab;

    public SessionChrome()
    {
        InitializeComponent();
        SetEditEnabled(canUndo: false, canRedo: false);
        SetClearStrokesEnabled(hasStrokes: false);
        SetLiveViewCommands(selected: false, hasTarget: false, frozen: false);
        SetZOrderEnabled(canBringToFront: false, canSendToBack: false);
    }

    public event Action<SessionCommand>? CommandRequested;

    /// <summary>
    /// A shape picked from the Insert row. It carries its kind rather than
    /// joining <see cref="SessionCommand"/> eight times over, and the toolbar
    /// flyout raises the same choice through the window.
    /// </summary>
    public event Action<ShapeKind>? ShapeRequested;

    /// <summary>
    /// A connector picked from the Insert row, carrying its kind for the same
    /// reason a shape does.
    /// </summary>
    public event Action<ConnectorKind>? ConnectorRequested;

    public event Action? ViewOpened;

    public event Action<string>? UpdateDownloadRequested;

    public event Action<string>? UpdateDismissed;

    public bool IsUpdateNoticeVisible => UpdateNotice.Visibility == Visibility.Visible;

    private string? _offeredUpdateVersion;

    public bool IsCommandRowOpen => CommandHost.Visibility == Visibility.Visible;

    public void Collapse()
    {
        CommandHost.Visibility = Visibility.Collapsed;
        ClearTabChecks();
        _openTab = null;
    }

    public void CollapseIfTransient()
    {
        if (!IsStickyTab(_openTab))
        {
            Collapse();
        }
    }

    public void SetEditEnabled(bool canUndo, bool canRedo)
    {
        if (UndoButton is null)
        {
            return;
        }

        UndoButton.IsEnabled = canUndo;
        RedoButton.IsEnabled = canRedo;
    }

    public void SetClearStrokesEnabled(bool hasStrokes)
    {
        if (ClearStrokesButton is null)
        {
            return;
        }

        ClearStrokesButton.IsEnabled = hasStrokes;
    }

    /// <summary>
    /// The four depth commands need two flags, because a selection can be brought
    /// to the front exactly when it has something above it to pass, and sent to
    /// the back when it has something below it.
    /// </summary>
    public void SetZOrderEnabled(bool canBringToFront, bool canSendToBack)
    {
        if (BringToFrontButton is null)
        {
            return;
        }

        BringToFrontButton.IsEnabled = canBringToFront;
        SendToBackButton.IsEnabled = canSendToBack;
        BringForwardButton.IsEnabled = canBringToFront;
        SendBackwardButton.IsEnabled = canSendToBack;
    }

    /// <summary>
    /// The Grid button carries its own state rather than only issuing a command,
    /// so the row says whether the grid is on without anyone having to open
    /// Preferences to find out.
    /// </summary>
    public void SetGridChecked(bool on)
    {
        if (GridButton is null)
        {
            return;
        }

        GridButton.Background = on
            ? (Brush)FindResource("ToolbarSelectedBrush")
            : Brushes.Transparent;
        GridButton.Foreground = on
            ? (Brush)FindResource("ToolbarAccentBrush")
            : (Brush)FindResource("ToolbarIconBrush");
        GridButton.ToolTip = on
            ? UiStrings.Get("Code_SessionChrome_HideTheGridBehindTheBoard")
            : UiStrings.Get("Code_SessionChrome_ShowAFaintGridBehindThe");
    }

    /// <summary>
    /// Show frames is saved with the board, not in Preferences. The button shows its
    /// state the same way the Grid button does.
    /// </summary>
    public void SetFramesChecked(bool on)
    {
        if (ShowFramesButton is null)
        {
            return;
        }

        ShowFramesButton.Background = on
            ? (Brush)FindResource("ToolbarSelectedBrush")
            : Brushes.Transparent;
        ShowFramesButton.Foreground = on
            ? (Brush)FindResource("ToolbarAccentBrush")
            : (Brush)FindResource("ToolbarIconBrush");
        ShowFramesButton.ToolTip = on
            ? UiStrings.Get("Code_SessionChrome_HideTheFramesAndTheirTitles")
            : UiStrings.Get("Code_SessionChrome_ShowTheFramesAndTheirTitles");
    }

    /// <summary>
    /// The Design toggle says which way it goes: into the design tools from
    /// anywhere else, and back to wherever it came from while it is in them.
    /// </summary>
    public void SetDesignChecked(bool on, string returnsTo)
    {
        if (DesignModeButton is null)
        {
            return;
        }

        DesignModeButton.Background = on
            ? (Brush)FindResource("ToolbarSelectedBrush")
            : Brushes.Transparent;
        DesignModeButton.Foreground = on
            ? (Brush)FindResource("ToolbarAccentBrush")
            : (Brush)FindResource("ToolbarIconBrush");
        DesignModeButton.ToolTip = on
            ? UiStrings.Format("Code_SessionChrome_PutTheDesignToolsAwayAnd", returnsTo)
            : UiStrings.Get("Code_SessionChrome_TurnOnTheDesignTools");
    }

    /// <summary>
    /// What the mode leaves in the strip: the Insert tab goes with its tools,
    /// and the two one-step depth commands go with theirs. When the Insert tab
    /// is hidden while it is open, the strip closes.
    /// </summary>
    public void SetFeatures(FeatureSet features)
    {
        ArgumentNullException.ThrowIfNull(features);
        if (InsertTab is null)
        {
            return;
        }

        InsertTab.Visibility = features.DesignTools ? Visibility.Visible : Visibility.Collapsed;
        BringForwardButton.Visibility =
            features.DepthAndDuplicate ? Visibility.Visible : Visibility.Collapsed;
        SendBackwardButton.Visibility =
            features.DepthAndDuplicate ? Visibility.Visible : Visibility.Collapsed;
        if (!features.DesignTools && ReferenceEquals(_openTab, InsertTab))
        {
            Collapse();
        }
    }

    /// <summary>
    /// The pin reads as on while the Insert palette is on the board, as the
    /// Grid button does for the grid, because nothing else in the row shows
    /// what state something is already in.
    /// </summary>
    public void SetInsertPaletteChecked(bool on)
    {
        if (InsertPaletteButton is null)
        {
            return;
        }

        InsertPaletteButton.Background = on
            ? (Brush)FindResource("ToolbarSelectedBrush")
            : Brushes.Transparent;
        InsertPaletteButton.Foreground = on
            ? (Brush)FindResource("ToolbarAccentBrush")
            : (Brush)FindResource("ToolbarIconBrush");
        InsertPaletteButton.ToolTip = on
            ? UiStrings.Get("Code_SessionChrome_PutTheseToolsBackOnThis")
            : UiStrings.Get("Code_SessionChrome_KeepTheseToolsOnAPalette");
    }

    public void SetLiveViewCommands(bool selected, bool hasTarget, bool frozen)
    {
        if (FreezeLiveViewButton is null)
        {
            return;
        }

        FreezeLiveViewButton.IsEnabled = selected && hasTarget;
        DisconnectLiveViewButton.IsEnabled = selected && hasTarget;
        ReconnectLiveViewButton.IsEnabled = selected;
        var resume = hasTarget && frozen;
        FreezeLiveViewLabel.Text = resume ? UiStrings.Get("Code_SessionChrome_Resume") : UiStrings.Get("Code_SessionChrome_Freeze");
        FreezeLiveViewButton.ToolTip = resume
            ? UiStrings.Get("Code_SessionChrome_ResumeTheSelectedLiveview")
            : UiStrings.Get("Code_SessionChrome_FreezeTheSelectedLiveview");
        FreezeLiveViewIcon.Data = resume
            ? (Geometry)FindResource("PlayGeometry")
            : (Geometry)FindResource("PauseGeometry");
        FreezeLiveViewIcon.Fill = resume
            ? (Brush)FindResource("LiveViewResumeBrush")
            : (Brush)FindResource("ToolbarIconBrush");
    }

    public bool TryHandleAltKey(Key key)
    {
        var tab = key switch
        {
            Key.F => FileTab,
            Key.E => EditTab,
            Key.V => ViewTab,
            Key.I => InsertTab,
            Key.H => HelpTab,
            _ => null,
        };
        if (tab is null || tab.Visibility != Visibility.Visible)
        {
            return false;
        }

        OpenTab(tab);
        return true;
    }

    private void Tab_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not ToggleButton tab)
        {
            return;
        }

        if (ReferenceEquals(_openTab, tab) && IsCommandRowOpen)
        {
            Collapse();
            return;
        }

        OpenTab(tab);
    }

    private void OpenTab(ToggleButton tab)
    {
        FileRow.Visibility = Visibility.Collapsed;
        EditRow.Visibility = Visibility.Collapsed;
        ViewRow.Visibility = Visibility.Collapsed;
        InsertRow.Visibility = Visibility.Collapsed;
        HelpRow.Visibility = Visibility.Collapsed;
        if (ReferenceEquals(tab, FileTab))
        {
            FileRow.Visibility = Visibility.Visible;
        }
        else if (ReferenceEquals(tab, EditTab))
        {
            EditRow.Visibility = Visibility.Visible;
        }
        else if (ReferenceEquals(tab, ViewTab))
        {
            ViewRow.Visibility = Visibility.Visible;
        }
        else if (ReferenceEquals(tab, InsertTab))
        {
            InsertRow.Visibility = Visibility.Visible;
        }
        else
        {
            HelpRow.Visibility = Visibility.Visible;
        }

        ClearTabChecks();
        tab.IsChecked = true;
        _openTab = tab;
        CommandHost.Visibility = Visibility.Visible;
        if (ReferenceEquals(tab, ViewTab))
        {
            ViewOpened?.Invoke();
        }

        Dispatcher.BeginInvoke(FocusFirstCommand, DispatcherPriority.Input);
    }

    private void Command_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string name } ||
            !Enum.TryParse<SessionCommand>(name, out var command))
        {
            return;
        }

        if (!IsStickyTab(_openTab))
        {
            Collapse();
        }

        CommandRequested?.Invoke(command);
    }

    private void Shape_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string name } ||
            !Enum.TryParse<ShapeKind>(name, out var kind))
        {
            return;
        }

        if (!IsStickyTab(_openTab))
        {
            Collapse();
        }

        ShapeRequested?.Invoke(kind);
    }

    private void Connector_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string name } ||
            !Enum.TryParse<ConnectorKind>(name, out var kind))
        {
            return;
        }

        if (!IsStickyTab(_openTab))
        {
            Collapse();
        }

        ConnectorRequested?.Invoke(kind);
    }

    // Insert closes on the first press on the canvas, like File and View: the
    // row sits over the top of the board, and drawing the shape it was opened
    // for is the moment it is most in the way. One tap, or Alt+I, brings it
    // back.
    private bool IsStickyTab(ToggleButton? tab) =>
        ReferenceEquals(tab, EditTab) ||
        ReferenceEquals(tab, HelpTab);

    private void ClearTabChecks()
    {
        FileTab.IsChecked = false;
        EditTab.IsChecked = false;
        ViewTab.IsChecked = false;
        InsertTab.IsChecked = false;
        HelpTab.IsChecked = false;
    }

    public bool TryHandleCommandKey(Key key)
    {
        if (!IsCommandRowOpen)
        {
            return false;
        }

        if (key is Key.Left or Key.Right or Key.Home or Key.End)
        {
            MoveCommandFocus(key);
            return true;
        }

        if (TryInvokeAccessKey(key))
        {
            return true;
        }

        return false;
    }

    private void FocusFirstCommand()
    {
        var first = VisibleCommands().FirstOrDefault(
            button => button.IsEnabled && button.Visibility == Visibility.Visible);
        first?.Focus();
    }

    private void MoveCommandFocus(Key key)
    {
        var buttons = VisibleCommands()
            .Where(button => button.IsEnabled && button.Visibility == Visibility.Visible)
            .ToArray();
        if (buttons.Length == 0)
        {
            return;
        }

        var current = Array.FindIndex(buttons, button => button.IsKeyboardFocusWithin);
        var next = key switch
        {
            Key.Home => 0,
            Key.End => buttons.Length - 1,
            Key.Left => current <= 0 ? buttons.Length - 1 : current - 1,
            _ => current < 0 || current == buttons.Length - 1 ? 0 : current + 1,
        };
        buttons[next].Focus();
    }

    private bool TryInvokeAccessKey(Key key)
    {
        var letter = key.ToString();
        if (letter.Length != 1)
        {
            return false;
        }

        var command = AccessCommandFor(letter[0]);
        if (command is null)
        {
            return false;
        }

        var button = VisibleCommands().FirstOrDefault(item =>
            item.IsEnabled &&
            item.Visibility == Visibility.Visible &&
            item.Tag is string name &&
            name == command.Value.ToString());
        if (button is null)
        {
            return false;
        }

        button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        return true;
    }

    private SessionCommand? AccessCommandFor(char letter) =>
        char.ToUpperInvariant(letter) switch
        {
            'N' when FileRow.Visibility == Visibility.Visible => SessionCommand.New,
            'O' when FileRow.Visibility == Visibility.Visible => SessionCommand.Open,
            'S' when FileRow.Visibility == Visibility.Visible => SessionCommand.Save,
            'A' when FileRow.Visibility == Visibility.Visible => SessionCommand.SaveAs,
            'I' when FileRow.Visibility == Visibility.Visible => SessionCommand.Import,
            'E' when FileRow.Visibility == Visibility.Visible => SessionCommand.Export,
            'Z' when EditRow.Visibility == Visibility.Visible => SessionCommand.Undo,
            'Y' when EditRow.Visibility == Visibility.Visible => SessionCommand.Redo,
            'C' when EditRow.Visibility == Visibility.Visible => SessionCommand.Copy,
            'V' when EditRow.Visibility == Visibility.Visible => SessionCommand.Paste,
            'S' when EditRow.Visibility == Visibility.Visible => SessionCommand.ClearStrokes,
            'F' when ViewRow.Visibility == Visibility.Visible => SessionCommand.FullScreen,
            'C' when ViewRow.Visibility == Visibility.Visible => SessionCommand.CanvasOnly,
            'G' when ViewRow.Visibility == Visibility.Visible => SessionCommand.ToggleGrid,

            // D is Disconnect LiveView, and W and K are the two depth commands,
            // so the Design toggle takes the next letter of its own name.
            'E' when ViewRow.Visibility == Visibility.Visible => SessionCommand.ToggleDesignMode,
            'B' when ViewRow.Visibility == Visibility.Visible => SessionCommand.BringToFront,
            'S' when ViewRow.Visibility == Visibility.Visible => SessionCommand.SendToBack,
            'W' when ViewRow.Visibility == Visibility.Visible => SessionCommand.BringForward,
            'K' when ViewRow.Visibility == Visibility.Visible => SessionCommand.SendBackward,
            'L' when ViewRow.Visibility == Visibility.Visible => SessionCommand.AddLiveView,
            'A' when ViewRow.Visibility == Visibility.Visible => SessionCommand.AddFrame,
            'H' when ViewRow.Visibility == Visibility.Visible => SessionCommand.ToggleFrames,
            'Z' when ViewRow.Visibility == Visibility.Visible => SessionCommand.FreezeLiveView,
            'D' when ViewRow.Visibility == Visibility.Visible => SessionCommand.DisconnectLiveView,
            'R' when ViewRow.Visibility == Visibility.Visible => SessionCommand.ReconnectLiveView,
            'T' when InsertRow.Visibility == Visibility.Visible => SessionCommand.InsertText,
            'P' when InsertRow.Visibility == Visibility.Visible => SessionCommand.ToggleInsertPalette,
            'P' when HelpRow.Visibility == Visibility.Visible => SessionCommand.Preferences,
            'A' when HelpRow.Visibility == Visibility.Visible => SessionCommand.About,
            _ => null,
        };

    public void ShowUpdateNotice(string version)
    {
        _offeredUpdateVersion = version;
        UpdateNoticeText.Text = UiStrings.Format("Updates_Available", version);
        UpdateNotice.Visibility = Visibility.Visible;
    }

    public void HideUpdateNotice()
    {
        _offeredUpdateVersion = null;
        UpdateNotice.Visibility = Visibility.Collapsed;
    }

    private void UpdateDownloadButton_Click(object sender, RoutedEventArgs e)
    {
        if (_offeredUpdateVersion is { } version)
        {
            UpdateDownloadRequested?.Invoke(version);
        }
    }

    private void UpdateDismissButton_Click(object sender, RoutedEventArgs e)
    {
        var version = _offeredUpdateVersion;
        HideUpdateNotice();
        if (version is not null)
        {
            UpdateDismissed?.Invoke(version);
        }
    }

    private IEnumerable<Button> VisibleCommands()
    {
        var row = FileRow.Visibility == Visibility.Visible ? FileRow
            : EditRow.Visibility == Visibility.Visible ? EditRow
            : ViewRow.Visibility == Visibility.Visible ? ViewRow
            : InsertRow.Visibility == Visibility.Visible ? InsertRow
            : HelpRow.Visibility == Visibility.Visible ? HelpRow
            : null;
        return row?.Children.OfType<Button>() ?? [];
    }

    private void UserControl_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && IsCommandRowOpen)
        {
            Collapse();
            e.Handled = true;
            return;
        }

        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Alt))
        {
            return;
        }

        if (TryHandleCommandKey(e.Key))
        {
            e.Handled = true;
        }
    }
}
