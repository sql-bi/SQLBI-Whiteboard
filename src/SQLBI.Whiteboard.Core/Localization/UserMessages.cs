namespace SQLBI.Whiteboard.Localization;

/// <summary>
/// Exception messages stay in English, so a report from any interface language can be
/// read and searched. An error a person is meant to act on also carries the same
/// sentence in the interface language, which is what the dialog shows.
/// </summary>
public static class UserMessages
{
    private const string DataKey = "SQLBI.Whiteboard.UserMessage";

    /// <summary>Attaches the interface-language text of resource <paramref name="key"/>.</summary>
    public static T WithUserMessage<T>(this T exception, string key, params object?[] values)
        where T : Exception
    {
        exception.Data[DataKey] = UiStrings.Format(key, values);
        return exception;
    }

    /// <summary>The text to show a person: the attached translation, or the English message.</summary>
    public static string UserMessage(this Exception exception) =>
        exception.Data[DataKey] as string ?? exception.Message;
}
