using System.Windows.Markup;

namespace SQLBI.Whiteboard.Localization;

[MarkupExtensionReturnType(typeof(string))]
public sealed class TextExtension(string key) : MarkupExtension
{
    /// <summary>A gesture such as Ctrl+O, added to the text as a tooltip shortcut.</summary>
    public string? Shortcut { get; set; }

    public override object ProvideValue(IServiceProvider serviceProvider) =>
        string.IsNullOrEmpty(Shortcut) ? UiStrings.Get(key) : Shortcuts.Tooltip(UiStrings.Get(key), Shortcut);
}
