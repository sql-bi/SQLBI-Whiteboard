using System.Globalization;
using SQLBI.Whiteboard.Core.Settings;
using SQLBI.Whiteboard.Localization;

namespace SQLBI.Whiteboard;

internal enum SettingEditorKind
{
    EnumChoice,
    BooleanSwitch,
    BooleanCheckbox,
    DoubleRange,
    MonitorChoice,
    OrderedList,

    /// <summary>
    /// The laser trail weights, drawn side by side as the strokes they produce.
    /// Naming the options tells you nothing about what they look like, and this
    /// is a setting about how something looks.
    /// </summary>
    LaserWeightChoice,

    /// <summary>
    /// What the pen's barrel button does, drawn as what it draws: a laser trail
    /// or a wobble ruled straight.
    /// </summary>
    PenButtonChoice,

    /// <summary>
    /// Where the toolbar sits, drawn as a board with the toolbar in it. A corner
    /// is a place, and a picture of the place beats the name of it.
    /// </summary>
    ToolbarPlacementChoice,

    /// <summary>
    /// How the ink flyout is arranged, drawn as a miniature of the flyout.
    /// </summary>
    ToolbarLayoutChoice,

    /// <summary>
    /// Whether the Eraser is on the toolbar, drawn as the toolbar with and
    /// without it. It is a boolean, but a switch says nothing about where the
    /// button would appear, and that is the part worth seeing - so the two
    /// pictures follow whatever <see cref="ToolbarLayoutChoice"/> has chosen.
    /// </summary>
    EraserButtonChoice,

    /// <summary>
    /// A choice drawn rather than named, where the picture is not one of the
    /// five above. Every one of them asks what the board will look like or what
    /// a gesture will take, and a name for that is a promise the reader has to
    /// imagine; the row's <see cref="SettingDescriptor.Id"/> is what picks the
    /// pictures, so a new one of these is a factory rather than another member
    /// here. A boolean joins them by carrying the two
    /// <see cref="SettingsCatalog.BooleanChoice"/> ids as its choices.
    /// </summary>
    DrawnChoice,
}

internal sealed class SettingChoice
{
    public required string Id { get; init; }

    /// <summary>The resource with the title. Null when <see cref="Text"/> is set.</summary>
    public string? TitleKey { get; init; }

    /// <summary>A title that is the same in every interface language, such as a language's own name.</summary>
    public string? Text { get; init; }

    public string Title => TitleFor(CultureInfo.CurrentUICulture);

    public string TitleFor(CultureInfo culture) =>
        Text ?? UiStrings.Get(TitleKey ?? throw new InvalidOperationException($"Choice {Id} has no title."), culture);

    public bool IsSeparator { get; init; }

    public bool IsAvailable { get; init; } = true;
}

internal sealed class SettingDescriptor
{
    public required string Id { get; init; }

    public required string Category { get; init; }

    public required string TitleKey { get; init; }

    public string Title => UiStrings.Get(TitleKey);

    /// <summary>
    /// The one line that is always on the row, under the title. It has to say
    /// what the setting is for in a single line at the dialog's width, because
    /// nothing else about the setting is visible until someone asks for it.
    /// </summary>
    public required string SummaryKey { get; init; }

    public string Summary => UiStrings.Get(SummaryKey);

    /// <summary>
    /// The reasoning, the defaults, and the consequences - everything that will
    /// not fit on one line, shown only when the row is expanded. Empty for a
    /// setting whose summary is the whole story, and such a row has no
    /// disclosure at all.
    /// </summary>
    public string? DescriptionKey { get; init; }

    public string Description => DescriptionKey is { } key ? UiStrings.Get(key) : string.Empty;

    public required string KeywordsKey { get; init; }

    public required SettingEditorKind Editor { get; init; }

    public IReadOnlyList<SettingChoice> Choices { get; init; } = [];

    public double Minimum { get; init; }

    public double Maximum { get; init; }

    public double SmallChange { get; init; } = 1;

    public double LargeChange { get; init; } = 10;

    public string? UnitKey { get; init; }

    public string Unit => UnitKey is { } key ? UiStrings.Get(key) : string.Empty;

    public bool HideInStore { get; init; }

    /// <summary>
    /// Whether the row is in the list at all. A setting that only governs a
    /// feature group that is off has nothing to say, so it leaves rather than
    /// sitting there greyed: Teaching's Preferences are 1.5.2's plus Mode,
    /// Board, and the Selection rows its own group keeps.
    /// </summary>
    public Func<AppSettings, bool>? VisibleWhen { get; init; }

    /// <summary>
    /// Whether the row's editor can be used. Unlike <see cref="VisibleWhen"/>
    /// the row stays, showing the value it holds: the four group switches are
    /// what Custom is made of, and reading them is how Custom is chosen at all.
    /// </summary>
    public Func<AppSettings, bool>? EnabledWhen { get; init; }
}

internal static class SettingsCatalog
{
    public static class Ids
    {
        public const string UiLanguage = "general.uiLanguage";
        public const string Mode = "mode.mode";
        public const string DesignTools = "mode.designTools";
        public const string PropertyBar = "mode.propertyBar";
        public const string ExtendedSelection = "mode.extendedSelection";
        public const string DepthAndDuplicate = "mode.depthAndDuplicate";
        public const string StartupMonitor = "startup.monitor";
        public const string StartFullScreen = "startup.fullscreen";
        public const string EnableAutoFullScreen = "startup.autoFullScreen";
        public const string ImportHorizontalSpacing = "import.horizontalSpacing";
        public const string ImportVerticalSpacing = "import.verticalSpacing";
        public const string PauseLiveViewsWhenUnfocused = "liveView.pauseWhenUnfocused";
        public const string LiveViewShortcut = "liveView.shortcut";
        public const string LaserHoldSeconds = "laser.holdSeconds";
        public const string LaserFadeSeconds = "laser.fadeSeconds";
        public const string LaserHoldMode = "laser.holdMode";

        public const string LaserTrailWeight = "laser.trailWeight";
        public const string ToolbarPlacement = "toolbar.placement";
        public const string ToolbarLayout = "toolbar.layout";
        public const string ShowEraserButton = "toolbar.eraserButton";
        public const string InsertOnToolbar = "toolbar.insert";
        public const string InsertPalette = "toolbar.insertPalette";
        public const string AfterInsert = "toolbar.afterInsert";
        public const string WarnWhenNoDigitizer = "startup.noDigitizerNotice";
        public const string RestoreLastSession = "startup.restoreLastSession";
        public const string FingerMode = "input.fingerMode";
        public const string MouseMode = "input.mouseMode";
        public const string SuggestMouseMode = "input.mouseModeOffer";
        public const string PenButton = "input.penButton";
        public const string SnippetFormatOrder = "input.snippetFormatOrder";
        public const string AreaSelection = "selection.area";
        public const string ExtendSelection = "selection.extend";
        public const string Grid = "board.grid";
        public const string CheckForUpdates = "updates.check";
    }

    /// <summary>
    /// The two states of a boolean that is offered as a pair of drawn choices
    /// rather than as a switch. Such a row needs choice ids where a switched
    /// boolean needs none, and they are the same two for every one of them, so
    /// that one read and one write serve them all.
    /// </summary>
    public static class BooleanChoice
    {
        public const string Off = "Off";
        public const string On = "On";
    }

    /// <summary>
    /// The choices of a drawn boolean, which are the same wherever they appear.
    /// </summary>
    private static readonly SettingChoice[] OffOn =
    [
        new() { Id = BooleanChoice.Off, TitleKey = "Settings_Boolean_Off" },
        new() { Id = BooleanChoice.On, TitleKey = "Settings_Boolean_On" },
    ];

    public const string General = nameof(General);
    public const string Mode = nameof(Mode);
    public const string Startup = nameof(Startup);
    public const string Input = nameof(Input);
    public const string Selection = nameof(Selection);
    public const string Board = nameof(Board);
    public const string Import = nameof(Import);
    public const string LiveView = nameof(LiveView);
    public const string Laser = nameof(Laser);
    public const string Toolbar = nameof(Toolbar);
    public const string Updates = nameof(Updates);

    public static IReadOnlyList<string> Categories { get; } =
        [General, Mode, Startup, Input, Selection, Board, Import, LiveView, Laser, Toolbar, Updates];

    private static string CategoryKey(string category) => $"Settings_Category_{category}";

    public static string CategoryTitle(string category) => UiStrings.Get(CategoryKey(category));

    /// <summary>
    /// Whether a group switch can be used: only while the mode is Custom, which
    /// is the one mode made of them.
    /// </summary>
    private static bool IsCustom(AppSettings settings) =>
        settings.Mode == BoardMode.Custom;

    /// <summary>
    /// A setting that only says how a feature group behaves goes with the group
    /// it belongs to, rather than offering a choice about something that is not
    /// there.
    /// </summary>
    private static bool HasDesignTools(AppSettings settings) =>
        Modes.Resolve(settings).DesignTools;

    private static bool HasExtendedSelection(AppSettings settings) =>
        Modes.Resolve(settings).ExtendedSelection;

    public static IReadOnlyList<SettingDescriptor> All { get; } =
    [
        new()
        {
            Id = Ids.UiLanguage,
            Category = General,
            TitleKey = "Settings_UiLanguage_Title",
            SummaryKey = "Settings_UiLanguage_Summary",
            KeywordsKey = "Settings_UiLanguage_Keywords",
            Editor = SettingEditorKind.EnumChoice,
            Choices =
            [
                .. UiLanguageSelection.SupportedLanguages
                    .Select(language => new SettingChoice
                    {
                        Id = language.Name,
                        Text = UiLanguageSelection.DisplayName(language),
                    })
                    .OrderBy(choice => choice.Text, StringComparer.InvariantCultureIgnoreCase),
                new() { Id = UiLanguageSelection.Automatic, TitleKey = "Settings_UiLanguage_Choice_Automatic" },
            ],
        },
        new()
        {
            Id = Ids.Mode,
            Category = Mode,
            TitleKey = "Settings_Mode_Title",
            SummaryKey = "Settings_Mode_Summary",
            DescriptionKey = "Settings_Mode_Description",
            KeywordsKey = "Settings_Mode_Keywords",
            Editor = SettingEditorKind.EnumChoice,
            Choices =
            [
                new() { Id = nameof(BoardMode.Teaching), TitleKey = "Settings_Mode_Choice_Teaching" },
                new() { Id = nameof(BoardMode.Design), TitleKey = "Settings_Mode_Choice_Design" },
                new() { Id = nameof(BoardMode.Custom), TitleKey = "Settings_Mode_Choice_Custom" },
            ],
        },
        new()
        {
            Id = Ids.DesignTools,
            Category = Mode,
            TitleKey = "Settings_DesignTools_Title",
            SummaryKey = "Settings_DesignTools_Summary",
            KeywordsKey = "Settings_DesignTools_Keywords",
            Editor = SettingEditorKind.DrawnChoice,
            Choices = OffOn,
            EnabledWhen = IsCustom,
        },
        new()
        {
            Id = Ids.PropertyBar,
            Category = Mode,
            TitleKey = "Settings_PropertyBar_Title",
            SummaryKey = "Settings_PropertyBar_Summary",
            KeywordsKey = "Settings_PropertyBar_Keywords",
            Editor = SettingEditorKind.DrawnChoice,
            Choices = OffOn,
            EnabledWhen = IsCustom,
        },
        new()
        {
            Id = Ids.ExtendedSelection,
            Category = Mode,
            TitleKey = "Settings_ExtendedSelection_Title",
            SummaryKey = "Settings_ExtendedSelection_Summary",
            KeywordsKey = "Settings_ExtendedSelection_Keywords",
            Editor = SettingEditorKind.DrawnChoice,
            Choices = OffOn,
            EnabledWhen = IsCustom,
        },
        new()
        {
            Id = Ids.DepthAndDuplicate,
            Category = Mode,
            TitleKey = "Settings_DepthAndDuplicate_Title",
            SummaryKey = "Settings_DepthAndDuplicate_Summary",
            KeywordsKey = "Settings_DepthAndDuplicate_Keywords",
            Editor = SettingEditorKind.DrawnChoice,
            Choices = OffOn,
            EnabledWhen = IsCustom,
        },
        new()
        {
            Id = Ids.StartupMonitor,
            Category = Startup,
            TitleKey = "Settings_StartupMonitor_Title",
            SummaryKey = "Settings_StartupMonitor_Summary",
            KeywordsKey = "Settings_StartupMonitor_Keywords",
            Editor = SettingEditorKind.MonitorChoice,
        },
        new()
        {
            Id = Ids.StartFullScreen,
            Category = Startup,
            TitleKey = "Settings_StartFullScreen_Title",
            SummaryKey = "Settings_StartFullScreen_Summary",
            DescriptionKey = "Settings_StartFullScreen_Description",
            KeywordsKey = "Settings_StartFullScreen_Keywords",
            Editor = SettingEditorKind.BooleanSwitch,
        },
        new()
        {
            Id = Ids.EnableAutoFullScreen,
            Category = Startup,
            TitleKey = "Settings_EnableAutoFullScreen_Title",
            SummaryKey = "Settings_EnableAutoFullScreen_Summary",
            DescriptionKey = "Settings_EnableAutoFullScreen_Description",
            KeywordsKey = "Settings_EnableAutoFullScreen_Keywords",
            Editor = SettingEditorKind.BooleanSwitch,
        },
        new()
        {
            Id = Ids.RestoreLastSession,
            Category = Startup,
            TitleKey = "Settings_RestoreLastSession_Title",
            SummaryKey = "Settings_RestoreLastSession_Summary",
            DescriptionKey = "Settings_RestoreLastSession_Description",
            KeywordsKey = "Settings_RestoreLastSession_Keywords",
            Editor = SettingEditorKind.BooleanSwitch,
        },
        new()
        {
            Id = Ids.WarnWhenNoDigitizer,
            Category = Startup,
            TitleKey = "Settings_WarnWhenNoDigitizer_Title",
            SummaryKey = "Settings_WarnWhenNoDigitizer_Summary",
            DescriptionKey = "Settings_WarnWhenNoDigitizer_Description",
            KeywordsKey = "Settings_WarnWhenNoDigitizer_Keywords",
            Editor = SettingEditorKind.BooleanSwitch,
        },
        new()
        {
            Id = Ids.FingerMode,
            Category = Input,
            TitleKey = "Settings_FingerMode_Title",
            SummaryKey = "Settings_FingerMode_Summary",
            DescriptionKey = "Settings_FingerMode_Description",
            KeywordsKey = "Settings_FingerMode_Keywords",
            Editor = SettingEditorKind.EnumChoice,
            Choices =
            [
                new() { Id = nameof(Core.Settings.FingerMode.WhenNoPen), TitleKey = "Settings_FingerMode_Choice_WhenNoPen" },
                new() { Id = nameof(Core.Settings.FingerMode.Off), TitleKey = "Settings_FingerMode_Choice_Off" },
                new() { Id = nameof(Core.Settings.FingerMode.On), TitleKey = "Settings_FingerMode_Choice_On" },
            ],
        },
        new()
        {
            Id = Ids.MouseMode,
            Category = Input,
            TitleKey = "Settings_MouseMode_Title",
            SummaryKey = "Settings_MouseMode_Summary",
            DescriptionKey = "Settings_MouseMode_Description",
            KeywordsKey = "Settings_MouseMode_Keywords",
            Editor = SettingEditorKind.EnumChoice,
            Choices =
            [
                new() { Id = nameof(Core.Settings.MouseMode.WhenNoDigitizer), TitleKey = "Settings_MouseMode_Choice_WhenNoDigitizer" },
                new() { Id = nameof(Core.Settings.MouseMode.Off), TitleKey = "Settings_MouseMode_Choice_Off" },
                new() { Id = nameof(Core.Settings.MouseMode.On), TitleKey = "Settings_MouseMode_Choice_On" },
            ],
        },
        new()
        {
            Id = Ids.SuggestMouseMode,
            Category = Input,
            TitleKey = "Settings_SuggestMouseMode_Title",
            SummaryKey = "Settings_SuggestMouseMode_Summary",
            DescriptionKey = "Settings_SuggestMouseMode_Description",
            KeywordsKey = "Settings_SuggestMouseMode_Keywords",
            Editor = SettingEditorKind.BooleanSwitch,
        },
        new()
        {
            Id = Ids.PenButton,
            Category = Input,
            TitleKey = "Settings_PenButton_Title",
            SummaryKey = "Settings_PenButton_Summary",
            DescriptionKey = "Settings_PenButton_Description",
            KeywordsKey = "Settings_PenButton_Keywords",
            Editor = SettingEditorKind.PenButtonChoice,
            Choices =
            [
                new() { Id = nameof(PenButtonAction.Laser), TitleKey = "Settings_PenButton_Choice_Laser" },
                new() { Id = nameof(PenButtonAction.StraightLine), TitleKey = "Settings_PenButton_Choice_StraightLine" },
            ],
        },
        new()
        {
            Id = Ids.SnippetFormatOrder,
            Category = Input,
            TitleKey = "Settings_SnippetFormatOrder_Title",
            SummaryKey = "Settings_SnippetFormatOrder_Summary",
            DescriptionKey = "Settings_SnippetFormatOrder_Description",
            KeywordsKey = "Settings_SnippetFormatOrder_Keywords",
            Editor = SettingEditorKind.OrderedList,
        },
        new()
        {
            Id = Ids.AreaSelection,
            Category = Selection,
            TitleKey = "Settings_AreaSelection_Title",
            SummaryKey = "Settings_AreaSelection_Summary",
            DescriptionKey = "Settings_AreaSelection_Description",
            KeywordsKey = "Settings_AreaSelection_Keywords",
            Editor = SettingEditorKind.DrawnChoice,
            Choices =
            [
                new() { Id = nameof(Core.Model.AreaSelection.PartlyInside), TitleKey = "Settings_AreaSelection_Choice_PartlyInside" },
                new() { Id = nameof(Core.Model.AreaSelection.FullyInside), TitleKey = "Settings_AreaSelection_Choice_FullyInside" },
            ],
            VisibleWhen = HasExtendedSelection,
        },
        new()
        {
            Id = Ids.ExtendSelection,
            Category = Selection,
            TitleKey = "Settings_ExtendSelection_Title",
            SummaryKey = "Settings_ExtendSelection_Summary",
            DescriptionKey = "Settings_ExtendSelection_Description",
            KeywordsKey = "Settings_ExtendSelection_Keywords",
            Editor = SettingEditorKind.DrawnChoice,
            Choices =
            [
                new() { Id = nameof(Core.Model.ExtendSelection.Ignore), TitleKey = "Settings_ExtendSelection_Choice_Ignore" },
                new() { Id = nameof(Core.Model.ExtendSelection.Single), TitleKey = "Settings_ExtendSelection_Choice_Single" },
                new() { Id = nameof(Core.Model.ExtendSelection.Recursive), TitleKey = "Settings_ExtendSelection_Choice_Recursive" },
            ],
            VisibleWhen = HasExtendedSelection,
        },
        new()
        {
            Id = Ids.Grid,
            Category = Board,
            TitleKey = "Settings_Grid_Title",
            SummaryKey = "Settings_Grid_Summary",
            DescriptionKey = "Settings_Grid_Description",
            KeywordsKey = "Settings_Grid_Keywords",
            Editor = SettingEditorKind.DrawnChoice,
            Choices =
            [
                new() { Id = nameof(GridStyle.Off), TitleKey = "Settings_Grid_Choice_Off" },
                new() { Id = nameof(GridStyle.Lines), TitleKey = "Settings_Grid_Choice_Lines" },
                new() { Id = nameof(GridStyle.Dots), TitleKey = "Settings_Grid_Choice_Dots" },
            ],
        },
        new()
        {
            Id = Ids.ImportHorizontalSpacing,
            Category = Import,
            TitleKey = "Settings_ImportHorizontalSpacing_Title",
            SummaryKey = "Settings_ImportHorizontalSpacing_Summary",
            DescriptionKey = "Settings_ImportHorizontalSpacing_Description",
            KeywordsKey = "Settings_ImportHorizontalSpacing_Keywords",
            Editor = SettingEditorKind.DoubleRange,
            Minimum = ImportSettings.MinimumSpacing,
            Maximum = ImportSettings.MaximumSpacing,
            UnitKey = "Settings_ImportHorizontalSpacing_Unit",
        },
        new()
        {
            Id = Ids.ImportVerticalSpacing,
            Category = Import,
            TitleKey = "Settings_ImportVerticalSpacing_Title",
            SummaryKey = "Settings_ImportVerticalSpacing_Summary",
            DescriptionKey = "Settings_ImportVerticalSpacing_Description",
            KeywordsKey = "Settings_ImportVerticalSpacing_Keywords",
            Editor = SettingEditorKind.DoubleRange,
            Minimum = ImportSettings.MinimumSpacing,
            Maximum = ImportSettings.MaximumSpacing,
            UnitKey = "Settings_ImportVerticalSpacing_Unit",
        },
        new()
        {
            Id = Ids.PauseLiveViewsWhenUnfocused,
            Category = LiveView,
            TitleKey = "Settings_PauseLiveViewsWhenUnfocused_Title",
            SummaryKey = "Settings_PauseLiveViewsWhenUnfocused_Summary",
            DescriptionKey = "Settings_PauseLiveViewsWhenUnfocused_Description",
            KeywordsKey = "Settings_PauseLiveViewsWhenUnfocused_Keywords",
            Editor = SettingEditorKind.BooleanCheckbox,
        },
        new()
        {
            Id = Ids.LiveViewShortcut,
            Category = LiveView,
            TitleKey = "Settings_LiveViewShortcut_Title",
            SummaryKey = "Settings_LiveViewShortcut_Summary",
            DescriptionKey = "Settings_LiveViewShortcut_Description",
            KeywordsKey = "Settings_LiveViewShortcut_Keywords",
            Editor = SettingEditorKind.EnumChoice,
            Choices =
            [
                new() { Id = nameof(Core.Settings.LiveViewShortcut.ControlAltShiftW), TitleKey = "Settings_LiveViewShortcut_Choice_ControlAltShiftW" },
                new() { Id = nameof(Core.Settings.LiveViewShortcut.ControlAltPeriod), TitleKey = "Settings_LiveViewShortcut_Choice_ControlAltPeriod" },
                new() { Id = nameof(Core.Settings.LiveViewShortcut.ControlAltJ), TitleKey = "Settings_LiveViewShortcut_Choice_ControlAltJ" },
            ],
        },
        new()
        {
            Id = Ids.LaserHoldSeconds,
            Category = Laser,
            TitleKey = "Settings_LaserHoldSeconds_Title",
            SummaryKey = "Settings_LaserHoldSeconds_Summary",
            KeywordsKey = "Settings_LaserHoldSeconds_Keywords",
            Editor = SettingEditorKind.DoubleRange,
            Minimum = LaserSettings.MinimumHoldSeconds,
            Maximum = LaserSettings.MaximumHoldSeconds,
            SmallChange = 0.25,
            LargeChange = 1,
            UnitKey = "Settings_LaserHoldSeconds_Unit",
        },
        new()
        {
            Id = Ids.LaserFadeSeconds,
            Category = Laser,
            TitleKey = "Settings_LaserFadeSeconds_Title",
            SummaryKey = "Settings_LaserFadeSeconds_Summary",
            KeywordsKey = "Settings_LaserFadeSeconds_Keywords",
            Editor = SettingEditorKind.DoubleRange,
            Minimum = LaserSettings.MinimumFadeSeconds,
            Maximum = LaserSettings.MaximumFadeSeconds,
            SmallChange = 0.05,
            LargeChange = 0.5,
            UnitKey = "Settings_LaserFadeSeconds_Unit",
        },
        new()
        {
            Id = Ids.LaserHoldMode,
            Category = Laser,
            TitleKey = "Settings_LaserHoldMode_Title",
            SummaryKey = "Settings_LaserHoldMode_Summary",
            DescriptionKey = "Settings_LaserHoldMode_Description",
            KeywordsKey = "Settings_LaserHoldMode_Keywords",
            Editor = SettingEditorKind.DrawnChoice,
            Choices =
            [
                new() { Id = nameof(LaserHoldMode.Shared), TitleKey = "Settings_LaserHoldMode_Choice_Shared" },
                new() { Id = nameof(LaserHoldMode.PerStroke), TitleKey = "Settings_LaserHoldMode_Choice_PerStroke" },
            ],
        },
        new()
        {
            Id = Ids.LaserTrailWeight,
            Category = Laser,
            TitleKey = "Settings_LaserTrailWeight_Title",
            SummaryKey = "Settings_LaserTrailWeight_Summary",
            DescriptionKey = "Settings_LaserTrailWeight_Description",
            KeywordsKey = "Settings_LaserTrailWeight_Keywords",
            Editor = SettingEditorKind.LaserWeightChoice,
            Choices =
            [
                new() { Id = nameof(LaserTrailWeight.Light), TitleKey = "Settings_LaserTrailWeight_Choice_Light" },
                new() { Id = nameof(LaserTrailWeight.Medium), TitleKey = "Settings_LaserTrailWeight_Choice_Medium" },
                new() { Id = nameof(LaserTrailWeight.Bold), TitleKey = "Settings_LaserTrailWeight_Choice_Bold" },
            ],
        },
        new()
        {
            Id = Ids.ToolbarPlacement,
            Category = Toolbar,
            TitleKey = "Settings_ToolbarPlacement_Title",
            SummaryKey = "Settings_ToolbarPlacement_Summary",
            DescriptionKey = "Settings_ToolbarPlacement_Description",
            KeywordsKey = "Settings_ToolbarPlacement_Keywords",
            Editor = SettingEditorKind.ToolbarPlacementChoice,
            Choices =
            [
                new() { Id = nameof(ToolbarPlacement.TopRight), TitleKey = "Settings_ToolbarPlacement_Choice_TopRight" },
                new() { Id = nameof(ToolbarPlacement.TopLeft), TitleKey = "Settings_ToolbarPlacement_Choice_TopLeft" },
                new() { Id = nameof(ToolbarPlacement.BottomRight), TitleKey = "Settings_ToolbarPlacement_Choice_BottomRight" },
                new() { Id = nameof(ToolbarPlacement.BottomLeft), TitleKey = "Settings_ToolbarPlacement_Choice_BottomLeft" },
                new() { Id = nameof(ToolbarPlacement.BottomCenter), TitleKey = "Settings_ToolbarPlacement_Choice_BottomCenter" },
            ],
        },
        new()
        {
            Id = Ids.ToolbarLayout,
            Category = Toolbar,
            TitleKey = "Settings_ToolbarLayout_Title",
            SummaryKey = "Settings_ToolbarLayout_Summary",
            DescriptionKey = "Settings_ToolbarLayout_Description",
            KeywordsKey = "Settings_ToolbarLayout_Keywords",
            Editor = SettingEditorKind.ToolbarLayoutChoice,
            Choices =
            [
                new() { Id = nameof(CalligraphyAccess.DualPalette), TitleKey = "Settings_ToolbarLayout_Choice_DualPalette" },
                new() { Id = nameof(CalligraphyAccess.Chevron), TitleKey = "Settings_ToolbarLayout_Choice_Chevron" },
                new() { Id = nameof(CalligraphyAccess.SizeRow), TitleKey = "Settings_ToolbarLayout_Choice_SizeRow" },
            ],
        },
        new()
        {
            Id = Ids.ShowEraserButton,
            Category = Toolbar,
            TitleKey = "Settings_ShowEraserButton_Title",
            SummaryKey = "Settings_ShowEraserButton_Summary",
            DescriptionKey = "Settings_ShowEraserButton_Description",
            KeywordsKey = "Settings_ShowEraserButton_Keywords",
            Editor = SettingEditorKind.EraserButtonChoice,
            Choices =
            [
                new() { Id = BooleanChoice.Off, TitleKey = "Settings_ShowEraserButton_Choice_Off" },
                new() { Id = BooleanChoice.On, TitleKey = "Settings_ShowEraserButton_Choice_On" },
            ],
        },
        new()
        {
            Id = Ids.InsertOnToolbar,
            Category = Toolbar,
            TitleKey = "Settings_InsertOnToolbar_Title",
            SummaryKey = "Settings_InsertOnToolbar_Summary",
            DescriptionKey = "Settings_InsertOnToolbar_Description",
            KeywordsKey = "Settings_InsertOnToolbar_Keywords",
            Editor = SettingEditorKind.DrawnChoice,
            Choices = OffOn,
            VisibleWhen = HasDesignTools,
        },
        new()
        {
            Id = Ids.InsertPalette,
            Category = Toolbar,
            TitleKey = "Settings_InsertPalette_Title",
            SummaryKey = "Settings_InsertPalette_Summary",
            DescriptionKey = "Settings_InsertPalette_Description",
            KeywordsKey = "Settings_InsertPalette_Keywords",
            Editor = SettingEditorKind.DrawnChoice,
            Choices = OffOn,
            VisibleWhen = HasDesignTools,
        },
        new()
        {
            Id = Ids.AfterInsert,
            Category = Toolbar,
            TitleKey = "Settings_AfterInsert_Title",
            SummaryKey = "Settings_AfterInsert_Summary",
            DescriptionKey = "Settings_AfterInsert_Description",
            KeywordsKey = "Settings_AfterInsert_Keywords",
            Editor = SettingEditorKind.DrawnChoice,
            Choices =
            [
                new() { Id = nameof(Core.Settings.AfterInsert.KeepTool), TitleKey = "Settings_AfterInsert_Choice_KeepTool" },
                new() { Id = nameof(Core.Settings.AfterInsert.ReturnToSelect), TitleKey = "Settings_AfterInsert_Choice_ReturnToSelect" },
            ],
            VisibleWhen = HasDesignTools,
        },
        new()
        {
            Id = Ids.CheckForUpdates,
            Category = Updates,
            TitleKey = "Settings_CheckForUpdates_Title",
            SummaryKey = "Settings_CheckForUpdates_Summary",
            DescriptionKey = "Settings_CheckForUpdates_Description",
            KeywordsKey = "Settings_CheckForUpdates_Keywords",
            Editor = SettingEditorKind.BooleanSwitch,
            HideInStore = true,
        },
    ];

    public static IReadOnlyList<SettingDescriptor> Filter(
        string? query,
        string? category,
        AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        IEnumerable<SettingDescriptor> items = All
            .Where(setting => setting.VisibleWhen is null || setting.VisibleWhen(settings));
        if (StorePackage.IsStoreInstall)
        {
            items = items.Where(setting => !setting.HideInStore);
        }

        if (!string.IsNullOrWhiteSpace(category))
        {
            items = items.Where(setting => setting.Category == category);
        }

        if (!string.IsNullOrWhiteSpace(query))
        {
            items = items.Where(setting => Matches(setting, query));
        }

        return items.ToArray();
    }

    public static IReadOnlyList<string> CategoriesFor(IReadOnlyList<SettingDescriptor> items) =>
        Categories.Where(category => items.Any(item => item.Category == category)).ToArray();

    public static bool Matches(SettingDescriptor setting, string query)
    {
        ArgumentNullException.ThrowIfNull(setting);
        if (string.IsNullOrWhiteSpace(query))
        {
            return true;
        }

        var term = query.Trim();
        return UiLanguageSelection.SupportedLanguages.Any(language =>
            MatchesCulture(setting, term, language));
    }

    private static bool MatchesCulture(SettingDescriptor setting, string term, CultureInfo culture) =>
        Contains(UiStrings.Get(setting.TitleKey, culture), term) ||
        Contains(UiStrings.Get(setting.SummaryKey, culture), term) ||
        (setting.DescriptionKey is { } description && Contains(UiStrings.Get(description, culture), term)) ||
        Contains(UiStrings.Get(CategoryKey(setting.Category), culture), term) ||
        Contains(UiStrings.Get(setting.KeywordsKey, culture), term) ||
        setting.Choices.Any(choice => Contains(choice.TitleFor(culture), term));

    /// <summary>
    /// Whether a search found this setting only in the prose behind its
    /// disclosure. Such a row marks its chevron, because a hit with nothing
    /// marked on it reads as a fault in the search.
    /// </summary>
    public static bool MatchesDescriptionOnly(SettingDescriptor setting, string? query)
    {
        ArgumentNullException.ThrowIfNull(setting);
        if (string.IsNullOrWhiteSpace(query))
        {
            return false;
        }

        var term = query.Trim();
        return Contains(setting.Description, term) &&
               !Contains(setting.Title, term) &&
               !Contains(setting.Summary, term);
    }

    private static bool Contains(string value, string term) =>
        MatchIndex(value, term) >= 0;

    public static int MatchIndex(string value, string term, int startIndex = 0) =>
        FoldYo(value).IndexOf(FoldYo(term), startIndex, StringComparison.OrdinalIgnoreCase);

    private static string FoldYo(string value) => value.Replace('ё', 'е').Replace('Ё', 'Е');
}
