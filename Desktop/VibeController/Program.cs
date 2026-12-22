using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;

namespace Vibe;

sealed class Program : Application
{
    [STAThread]
    public static void Main(string[] args)
    {
        using var instance = new Mutex(true, "VibeController.Desktop." + Environment.UserName, out var first);
        if (!first) return;
        AppBuilder.Configure<Program>().UsePlatformDetect().WithInterFont()
            .StartWithClassicDesktopLifetime(args);
    }

    public override void Initialize()
    {
        Styles.Add(new FluentTheme());
        RequestedThemeVariant = ThemeVariant.Dark;
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            desktop.MainWindow = new MainWindow();
        base.OnFrameworkInitializationCompleted();
    }
}
