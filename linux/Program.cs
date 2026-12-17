using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Themes.Fluent;

namespace Akis;

static class Program {
    public static AppBuilder Build() => AppBuilder.Configure<Application>()
        .UsePlatformDetect()
        .WithInterFont()
        .AfterSetup(b => b.Instance?.Styles.Add(new FluentTheme()));

    [STAThread]
    static int Main(string[] args) {
        var lifetime = new ClassicDesktopStyleApplicationLifetime { Args = args, ShutdownMode = ShutdownMode.OnMainWindowClose };
        Build().SetupWithLifetime(lifetime);
        LangAva.Init();
        if (Application.Current != null) Application.Current.RequestedThemeVariant = Avalonia.Styling.ThemeVariant.Light;
        lifetime.MainWindow = new MainWindow(args.Length == 1 ? args[0] : null);
        return lifetime.Start(args);
    }
}
