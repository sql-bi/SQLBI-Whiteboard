using System.Windows.Markup;

namespace SQLBI.Whiteboard.Localization;

[MarkupExtensionReturnType(typeof(string))]
public sealed class TextExtension(string key) : MarkupExtension
{
    public override object ProvideValue(IServiceProvider serviceProvider) => UiStrings.Get(key);
}
