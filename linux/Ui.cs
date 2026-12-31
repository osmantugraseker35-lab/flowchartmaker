using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Styling;
using Avalonia.Threading;

namespace Akis;

// Small building blocks for the Linux windows: captions, buttons, a dialog shell and message boxes.
static class Ui {
    public static readonly Color Dark = Color.FromRgb(28, 49, 51), Light = Color.FromRgb(239, 242, 252), Mint = Color.FromRgb(133, 239, 208), Slate = Color.FromRgb(52, 78, 78);
    // One brush for each light colour; switching the theme repaints whatever uses it.
    static readonly Dictionary<(Color, bool), SolidColorBrush> brushes = new();
    static SolidColorBrush Brush(Color light, bool text) {
        if (!brushes.TryGetValue((light, text), out var b)) brushes[(light, text)] = b = new SolidColorBrush(Themed(light, text));
        return b;
    }
    static Color Themed(Color light, bool text) {
        var c = System.Drawing.Color.FromArgb(light.A, light.R, light.G, light.B);
        return Shapes.C(text ? ThemeColors.Fore(c) : ThemeColors.Back(c));
    }
    public static SolidColorBrush Back(Color light) => Brush(light, false);
    public static SolidColorBrush Fore(Color light) => Brush(light, true);
    public static void Recolor() {
        if (Application.Current != null) Application.Current.RequestedThemeVariant = ThemeColors.Dark ? ThemeVariant.Dark : ThemeVariant.Light;
        foreach (var ((light, text), b) in brushes) b.Color = Themed(light, text);
    }
    public static void StartTheme() {
        ThemeColors.Load(Application.Current?.PlatformSettings?.GetColorValues().ThemeVariant == PlatformThemeVariant.Dark);
        ThemeColors.Changed += Recolor; Recolor();
    }
    public static readonly IBrush InkBrush = Fore(Shapes.C(Style.Ink)), MutedBrush = Fore(Shapes.C(Style.Muted)), ErrorBrush = Fore(Color.FromRgb(178, 34, 34));

    public static TextBlock Caption(string text, double size = 13, bool bold = true, IBrush brush = null) =>
        new() { Text = text, FontSize = size, FontWeight = bold ? FontWeight.Bold : FontWeight.Normal, Foreground = brush ?? MutedBrush, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 3) };
    public static Button Btn(string text, Action click, Color? bg = null, Color? fg = null, string tip = null) {
        var b = new Button { Content = text, Background = Back(bg ?? Light), Foreground = Fore(fg ?? Shapes.C(Style.Ink)), Padding = new Thickness(12, 6), Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center, Cursor = new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.Hand) };
        if (tip != null) ToolTip.SetTip(b, tip);
        if (click != null) b.Click += (_, _) => click();
        return b;
    }
    public static TextBox Field(string text, bool multiline = false, double height = 0) {
        var t = new TextBox { Text = text ?? "", FontSize = 14, AcceptsReturn = multiline, TextWrapping = multiline ? TextWrapping.Wrap : TextWrapping.NoWrap };
        if (height > 0) t.Height = height;
        return t;
    }
    // The file pickers of the window or the phone screen the owner is shown in.
    public static Avalonia.Platform.Storage.IStorageProvider Storage(object owner) =>
        TopLevel.GetTopLevel(owner is Dlg d ? d.Body : owner as Visual)?.StorageProvider;
    public static string Same(string s) => (s ?? "").Replace("\r\n", "\n");

    // A fixed-width dialog: a scrolling body and a right-aligned button row.
    public static Dlg Dialog(string title, Control body, StackPanel buttons, double width = 470) {
        var shell = new DockPanel { Margin = new Thickness(16) };
        buttons.Orientation = Orientation.Horizontal; buttons.HorizontalAlignment = HorizontalAlignment.Right; buttons.Margin = new Thickness(0, 12, 0, 0);
        DockPanel.SetDock(buttons, Dock.Bottom); shell.Children.Add(buttons);
        shell.Children.Add(new ScrollViewer { Content = body, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled });
        return new Dlg(title, shell, width);
    }

    public static async Task Message(object owner, string text, string title = "flowchartmakerots") {
        var ok = Btn("Tamam", null, Mint, Dark);
        var w = Dialog(title, new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, FontSize = 14, Foreground = InkBrush }, new StackPanel { Children = { ok } }, 420);
        ok.Click += (_, _) => w.Close();
        ok.IsDefault = true;
        await w.ShowDialog(owner);
    }
    // Returns true (Evet), false (Hayır) or null (Vazgeç).
    public static async Task<bool?> Ask(object owner, string text, string title = "flowchartmakerots") {
        bool? result = null;
        var yes = Btn("Evet", null, Mint, Dark); var no = Btn("Hayır", null); var cancel = Btn("Vazgeç", null);
        var w = Dialog(title, new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, FontSize = 14, Foreground = InkBrush }, new StackPanel { Children = { yes, no, cancel } }, 420);
        yes.Click += (_, _) => { result = true; w.Close(); }; no.Click += (_, _) => { result = false; w.Close(); }; cancel.Click += (_, _) => w.Close();
        yes.IsDefault = true; cancel.IsCancel = true;
        await w.ShowDialog(owner);
        return result;
    }
}

// A dialog: its own window on the desktop; on a phone, where there are no windows, a layer over the app.
class Dlg {
    // set on Android: the panel the layers are put in
    public static Panel Layer;
    static readonly List<Dlg> open = new();
    public readonly Control Body;
    readonly string title;
    readonly double width, height;
    Window window;
    Control layer;
    TaskCompletionSource<bool> done;
    public event EventHandler Opened, Closed;

    // height 0: as tall as the content, not resizable; otherwise a resizable window (full screen on a phone)
    public Dlg(string title, Control body, double width, double height = 0) { this.title = title; Body = body; this.width = width; this.height = height; }

    public static bool Phone => Layer != null;
    // the height the phone's keyboard covers: the layers stop above it
    static double keyboard;
    public static void Keyboard(double height) {
        keyboard = Math.Max(0, height);
        foreach (var d in open) d.Fit();
        // the field being typed in stays in sight above the keyboard
        if (keyboard > 0 && Layer != null) Dispatcher.UIThread.Post(() => (TopLevel.GetTopLevel(Layer)?.FocusManager?.GetFocusedElement() as Control)?.BringIntoView(), DispatcherPriority.Background);
    }
    TextBlock head;
    Thickness bodyMargin;
    // with the keyboard up there is little room: no title, thinner edges
    void Fit() {
        if (layer == null) return;
        layer.Margin = new Thickness(0, 0, 0, keyboard);
        if (head != null) head.IsVisible = keyboard == 0;
        Body.Margin = keyboard > 0 && height == 0 ? new Thickness(10, 6, 10, 6) : bodyMargin;
    }
    // The window a dialog opened from this owner belongs to: a dialog, a window or a control in one.
    static Window OwnerWindow(object owner) => owner switch {
        Dlg d => d.window ?? OwnerWindow(d.Body), Window w => w, Visual v => TopLevel.GetTopLevel(v) as Window, _ => null };

    public Task ShowDialog(object owner) {
        if (!Phone) {
            window = new Window { Title = title, Width = width, Background = Ui.Back(Colors.White), Content = Body, ShowInTaskbar = false, WindowStartupLocation = WindowStartupLocation.CenterOwner };
            if (height > 0) { window.Height = height; window.MinWidth = Math.Min(width, 730); window.MinHeight = Math.Min(height, 520); }
            else { window.SizeToContent = SizeToContent.Height; window.MaxHeight = 760; window.CanResize = false; }
            window.Opened += (s, e) => Opened?.Invoke(this, e);
            window.Closed += (s, e) => Closed?.Invoke(this, e);
            var parent = OwnerWindow(owner);
            return parent != null ? window.ShowDialog(parent) : ShowAlone();
        }
        done = new TaskCompletionSource<bool>();
        bool full = height > 0;
        Control content = Body;
        if (!full) {
            head = new TextBlock { Text = title, FontSize = 17, FontWeight = FontWeight.Bold, Foreground = Ui.InkBrush, Margin = new Thickness(16, 14, 16, 0), TextWrapping = TextWrapping.Wrap };
            var card = new DockPanel();
            DockPanel.SetDock(head, Dock.Top); card.Children.Add(head); card.Children.Add(Body);
            content = new Border { Background = Ui.Back(Colors.White), CornerRadius = new CornerRadius(10), Child = card, MaxWidth = width, Margin = new Thickness(10),
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                BoxShadow = new BoxShadows(new BoxShadow { Blur = 18, Color = Color.FromArgb(90, 0, 0, 0) }) };
        }
        layer = new Border { Background = full ? Ui.Back(Colors.White) : new SolidColorBrush(Color.FromArgb(110, 0, 0, 0)), Child = content, Margin = new Thickness(0, 0, 0, keyboard) };
        bodyMargin = Body.Margin;
        Layer.Children.Add(layer);
        open.Add(this); Fit();
        Dispatcher.UIThread.Post(() => Opened?.Invoke(this, EventArgs.Empty), DispatcherPriority.Loaded);
        return done.Task;
    }
    Task ShowAlone() { var t = new TaskCompletionSource<bool>(); window.Closed += (_, _) => t.TrySetResult(true); window.Show(); return t.Task; }

    public void Close() {
        if (window != null) { window.Close(); return; }
        if (layer == null) return;
        Layer.Children.Remove(layer); layer = null; open.Remove(this); Body.Margin = bodyMargin;
        Closed?.Invoke(this, EventArgs.Empty);
        done?.TrySetResult(true);
    }
    // The phone's back button: the dialog on top is closed as with Vazgeç. False when none is open.
    public static bool CloseTop() { if (open.Count == 0) return false; open[^1].Close(); return true; }
}

// A small picture of a shape for the palette.
class Glyph : Control {
    readonly Shape kind;
    public Glyph(Shape k) { kind = k; Width = 34; Height = 24; }
    public override void Render(DrawingContext g) {
        var r = new Rect(2, 3, 30, 18);
        if (kind == Shape.Connector) r = new Rect(8, 2, 20, 20);
        if (kind == Shape.Decision) r = new Rect(2, 1, 30, 22);
        var pen = new Pen(new SolidColorBrush(Shapes.C(ThemeColors.Line(Style.Line[(int)kind], ThemeColors.Dark))), 1.4);
        g.DrawGeometry(new SolidColorBrush(Shapes.C(ThemeColors.Fill(Style.Fill[(int)kind], ThemeColors.Dark))), pen, Shapes.Outline(kind, r));
        Shapes.Detail(g, pen, kind, r);
    }
}
