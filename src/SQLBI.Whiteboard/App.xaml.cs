using System.Globalization;
using System.IO;
using System.Windows;
using SQLBI.Whiteboard.Core.Settings;
using SQLBI.Whiteboard.LiveView;

namespace SQLBI.Whiteboard;

public partial class App : Application
{
    private readonly AppSettings _settings;

    internal static CultureInfo DocumentTextCulture { get; private set; } = CultureInfo.CurrentUICulture;

    public App() : this(AppSettingsStore.Load(), CultureInfo.CurrentUICulture)
    {
    }

    internal App(AppSettings settings, CultureInfo systemUiCulture)
    {
        _settings = settings;
        DocumentTextCulture = systemUiCulture;
        var culture = UiLanguageSelection.ResolveCulture(
            UiLanguageSelection.EffectivePreference(settings.InterfaceLanguage), systemUiCulture);

        // Generated WPF entry points load the application dictionaries before OnStartup.
        CultureInfo.CurrentUICulture = culture;
        CultureInfo.DefaultThreadCurrentUICulture = culture;
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        WinRtThreading.EnsureDispatcherQueue();
        var window = new MainWindow(FindBoardPath(e.Args), _settings);
        MainWindow = window;
        window.Show();
    }

    /// <summary>
    /// Returns the first existing file passed on the command line, as supplied by the
    /// shell when a <c>.wboard</c> or <c>.wimport</c> file is opened from Explorer.
    /// </summary>
    private static string? FindBoardPath(string[] args)
    {
        foreach (var arg in args)
        {
            if (arg.StartsWith('-') || arg.StartsWith('/'))
            {
                continue;
            }

            if (File.Exists(arg))
            {
                return Path.GetFullPath(arg);
            }
        }

        return null;
    }
}
