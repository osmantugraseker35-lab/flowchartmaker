using System;
using Android.App;
using Android.Content.PM;
using Android.Runtime;
using Avalonia;
using Avalonia.Android;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;

namespace Akis;

// The Android version: the same editor and runner as on Linux, with dialogs drawn over the screen.
public class App : Avalonia.Application {
    public override void Initialize() {
        Styles.Add(new FluentTheme());
        RequestedThemeVariant = ThemeVariant.Light;
    }
    public override void OnFrameworkInitializationCompleted() {
        LangAva.Init();
        if (ApplicationLifetime is IActivityApplicationLifetime activity) activity.MainViewFactory = () => new Shell();
        else if (ApplicationLifetime is ISingleViewApplicationLifetime single) single.MainView = new Shell();
        base.OnFrameworkInitializationCompleted();
    }
}

// The app's screen: the editor, and above it the layer the dialogs and the runner are shown in.
class Shell : Grid {
    public Shell() {
        Dlg.Layer = this;
        ToolTip.SetServiceEnabled(this, false); // no mouse to hover with: a tip would stay on the screen after a tap
        Children.Add(new Editor());
        bool hooked = false;
        Loaded += (_, _) => {
            var top = TopLevel.GetTopLevel(this);
            if (top == null || hooked) return;
            hooked = true;
            top.BackRequested += (_, e) => { if (Dlg.CloseTop()) e.Handled = true; };
            var pane = top.InputPane;
            if (pane != null) pane.StateChanged += (_, _) => Dlg.Keyboard(pane.OccludedRect.Height);
        };
    }
}

[Application]
public class AndroidApp : AvaloniaAndroidApplication<App> {
    protected AndroidApp(IntPtr javaReference, JniHandleOwnership transfer) : base(javaReference, transfer) { }
    protected override AppBuilder CustomizeAppBuilder(AppBuilder builder) => base.CustomizeAppBuilder(builder).WithInterFont();
}

[Activity(Label = "flowchartmakerots", Theme = "@style/FlowTheme", Icon = "@drawable/icon", MainLauncher = true,
    ScreenOrientation = ScreenOrientation.SensorLandscape,
    ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.UiMode | ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize | ConfigChanges.Density)]
public class MainActivity : AvaloniaMainActivity { }
