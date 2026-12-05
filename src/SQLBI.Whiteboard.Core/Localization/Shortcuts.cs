namespace SQLBI.Whiteboard.Localization;

/// <summary>
/// Keyboard shortcuts as a person reads them. Code writes a gesture in English,
/// "Ctrl+Shift+F12"; the key names are resources because keyboards print them in the
/// local language (German keyboards say Strg and Entf), while letters, digits, and
/// function keys stay as they are.
/// </summary>
public static class Shortcuts
{
    private static readonly Dictionary<string, string> KeyResources = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Ctrl"] = "Key_Ctrl",
        ["Shift"] = "Key_Shift",
        ["Alt"] = "Key_Alt",
        ["Delete"] = "Key_Delete",
        ["Esc"] = "Key_Esc",
    };

    public static string Display(string gesture) =>
        string.IsNullOrEmpty(gesture)
            ? gesture
            : string.Join("+", gesture.Split('+').Select(key =>
                KeyResources.TryGetValue(key, out var resource) ? UiStrings.Get(resource) : key));

    /// <summary>A tooltip that names its command and then its shortcut: "Open (Ctrl+O)".</summary>
    public static string Tooltip(string text, string gesture) =>
        UiStrings.Format("Shortcut_Tooltip", text, Display(gesture));
}
