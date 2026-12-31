using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;

namespace Akis;

// Runs a chart step by step or on a timer, asks for input, shows the output, the variables and the trace: the Windows runner, on Linux.
class RunView : DockPanel {
    // closes what the runner is shown in: its window, or its layer on a phone
    public Action Closer;
    void Close() => Closer?.Invoke();
    bool started;
    readonly BoardView canvas = new() { ReadOnly = true };
    readonly Chart model;
    readonly DispatcherTimer clock = new() { Interval = TimeSpan.FromMilliseconds(780) };
    readonly NumericUpDown speed = new() { Minimum = 1, Maximum = 10000, Value = 780, Increment = 50, Width = 130, FormatString = "0" };
    readonly TextBlock status, output, variables, heading;
    readonly TextBox input = new() { Name = "runInput", Width = 130, FontSize = 17 }, trace;
    readonly Button play, step, send;
    readonly StackPanel inputs;
    Engine engine;
    bool automatic, demo, failed, waiting, closed;
    public Box Fault;
    readonly Stopwatch elapsed = new();
    int windowStep = -1, breakpointStep = -1;
    bool IsDelay => engine != null && !engine.Finished && engine.Current.Kind == Shape.Delay;

    static TextBlock Text(double size, bool bold) => new() { FontSize = size, FontWeight = bold ? FontWeight.Bold : FontWeight.Normal, Foreground = Ui.InkBrush, TextWrapping = TextWrapping.Wrap };

    public const string Title = "flowchartmakerots  ·  Şemayı çalıştır";
    public RunView(Chart chart, bool auto, bool demonstration, bool standalone = false) {
        model = chart; automatic = auto; demo = demonstration;
        Background = Ui.Back(Colors.White);
        play = Ui.Btn("Duraklat", Toggle, Color.FromRgb(177, 238, 207), Ui.Dark);
        step = Ui.Btn("Sonraki adım", () => { automatic = false; if (IsDelay) { waiting = true; RefreshPanel(); } else Advance(null); }, Ui.Slate, Colors.White);
        var bar = new StackPanel { Orientation = Orientation.Horizontal, Background = new SolidColorBrush(Ui.Dark), Height = 54 };
        bar.Children.Add(new Border { Width = 12 });
        bar.Children.Add(play); bar.Children.Add(step);
        bar.Children.Add(Ui.Btn("Baştan başlat", () => { demo = false; Start(true); }, Ui.Slate, Colors.White));
        bar.Children.Add(Ui.Btn(standalone ? "Çıkış" : "Düzenleyiciye dön", Close, Ui.Slate, Colors.White));
        if (!Dlg.Phone) bar.Children.Add(new TextBlock { Text = "Adım (ms)", Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0) });
        speed.VerticalAlignment = VerticalAlignment.Center; bar.Children.Add(speed);
        var theme = Ui.Btn(ThemeColors.ButtonText, ThemeColors.Toggle, Ui.Slate, Colors.White); theme.Margin = new Thickness(10, 0, 0, 0); bar.Children.Add(theme);
        Action recolor = () => { theme.Content = ThemeColors.ButtonText; canvas.InvalidateVisual(); };
        AttachedToVisualTree += (_, _) => { ThemeColors.Changed += recolor; recolor(); };
        DetachedFromVisualTree += (_, _) => ThemeColors.Changed -= recolor;
        speed.ValueChanged += (_, _) => { if (!failed && engine != null && !IsDelay) clock.Interval = TimeSpan.FromMilliseconds((double)(speed.Value ?? 780)); };

        heading = Text(13, true); heading.Text = "GÜNCEL ADIM";
        status = Text(17, true); status.Tag = LangAva.Raw;
        send = Ui.Btn("Onayla", Submit, Ui.Slate, Colors.White);
        input.Margin = new Thickness(0, 0, 7, 0);
        inputs = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6), Children = { input, send } };
        input.KeyDown += (_, e) => { if (e.Key == Key.Enter) { e.Handled = true; Submit(); } };
        output = Text(19, true); output.Tag = LangAva.Raw; output.Foreground = Ui.Fore(Shapes.C(Style.Accent));
        variables = Text(14, false); variables.Tag = LangAva.Raw;
        trace = new TextBox { IsReadOnly = true, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, FontSize = 13, Background = Ui.Back(Color.FromRgb(246, 248, 246)), MinHeight = 140 };
        var side = new DockPanel { Width = 290, Margin = new Thickness(13, 12) };
        var top = new StackPanel { Children = { heading, status, inputs, Ui.Caption("EKRAN ÇIKTISI", 13, true, Ui.InkBrush), output, Ui.Caption("DEĞİŞKENLER", 13, true, Ui.InkBrush), variables, Ui.Caption("ÇALIŞMA GÜNLÜĞÜ", 13, true, Ui.InkBrush) } };
        Control panel = side;
        if (Dlg.Phone) {
            // a phone's keyboard leaves little height: the panel scrolls, so the input field stays reachable
            trace.MinHeight = 0; trace.Height = 150;
            panel = new ScrollViewer { Content = new StackPanel { Width = 290, Margin = side.Margin, Children = { top, trace } } };
            input.GotFocus += (_, _) => Dispatcher.UIThread.Post(() => inputs.BringIntoView(), DispatcherPriority.Background);
        } else { DockPanel.SetDock(top, Dock.Top); side.Children.Add(top); side.Children.Add(trace); }
        DockPanel.SetDock(bar, Dock.Top); DockPanel.SetDock(panel, Dock.Right);
        Children.Add(bar); Children.Add(panel); Children.Add(canvas);
        Loaded += (_, _) => { if (started) return; started = true; Start(automatic); };
        Unloaded += (_, _) => { closed = true; clock.Stop(); };
        clock.Tick += (_, _) => {
            clock.Stop();
            if (IsDelay && elapsed.Elapsed.TotalSeconds < (double)engine.Current.DelaySeconds) { DelayStatus(); clock.Start(); return; }
            if (demo && engine.Input) Advance(engine.ReadsBoolean ? "true" : "8"); else Advance(null);
        };
    }
    void DelayStatus() { double remaining = Math.Max(0, (double)engine.Current.DelaySeconds - elapsed.Elapsed.TotalSeconds); status.Text = Lang.T((elapsed.IsRunning ? "Bekleniyor" : "Bekleme") + " · " + Math.Ceiling(remaining * 10) / 10 + " sn"); }
    void Log(string line) { trace.Text += line + "\n"; trace.CaretIndex = trace.Text.Length; }

    void Start(bool auto) {
        windowStep = breakpointStep = -1;
        clock.Stop(); elapsed.Reset(); waiting = false; automatic = auto; failed = false; trace.Text = ""; input.Text = "";
        engine = null; canvas.Active = null; canvas.Traversed = null; canvas.Fault = null; Fault = null; status.Foreground = Ui.InkBrush;
        play.IsEnabled = step.IsEnabled = true; canvas.Reset(model);
        try { engine = new Engine(model); if (demo) Log(Lang.T("Örnek girdi: 8")); RefreshPanel(); }
        catch (Exception ex) { Fail(ex); }
    }
    void Toggle() {
        if (failed || engine == null || engine.Finished) return;
        if (IsDelay) { bool resume = !elapsed.IsRunning; elapsed.Stop(); waiting = false; automatic = resume; } else automatic = !automatic;
        RefreshPanel();
    }
    void Submit() {
        if (engine == null || engine.Finished || !engine.Input) return;
        string text = input.Text ?? "";
        if (engine.ReadsBoolean) { if (!Engine.ReadBoolean(text, out _)) { status.Text = Lang.T("true ya da false gir."); input.SelectAll(); input.Focus(); return; } Advance(text); return; }
        if (!Engine.ReadsText(engine.Current) && !Engine.ReadsAuto(engine.Current) && (!Engine.ReadNumber(text, out double n) || (engine.Current.ActionId == "integer" && !Engine.ExactIntegerInput(text, n)))) {
            status.Text = Lang.T(engine.Current.ActionId == "integer" ? Engine.IntegerInputHint : "Geçerli bir sayı gir."); input.SelectAll(); input.Focus(); return;
        }
        Advance(text);
    }
    void Advance(string value) {
        if (failed || engine == null || engine.Finished) return;
        if (engine.Input && value == null) { RefreshPanel(); return; }
        try { string line = engine.Step(value); elapsed.Reset(); waiting = false; Log(engine.Steps + ". " + Lang.T(line)); input.Text = ""; RefreshPanel(); }
        catch (Exception ex) { Fail(ex); }
    }
    void Fail(Exception ex) {
        clock.Stop(); failed = true; play.IsEnabled = step.IsEnabled = false; inputs.IsVisible = false;
        Fault = engine?.Current; canvas.Fault = Fault;
        status.Foreground = Ui.Fore(Color.FromRgb(198, 52, 52));
        status.Text = Lang.T("Hata · ") + Engine.Name(Fault);
        Log(Lang.T("HATA: ") + Lang.T(ex.Message));
        canvas.InvalidateVisual();
    }
    void RefreshPanel() {
        if (closed) return;
        clock.Stop(); bool running = !engine.Finished, ask = running && engine.Input;
        if (automatic && running && engine.Current.Breakpoint && breakpointStep != engine.Steps) { breakpointStep = engine.Steps; automatic = false; }
        canvas.Active = engine.Current; canvas.Traversed = engine.Last; canvas.KeepVisible(engine.Current); canvas.InvalidateVisual();
        inputs.IsVisible = ask;
        heading.Text = running ? "GÜNCEL ADIM · " + (engine.Steps + 1) : "GÜNCEL ADIM";
        play.Content = automatic ? "Duraklat" : "Devam et"; play.IsEnabled = running; step.IsEnabled = running && !ask;
        output.Text = engine.LatestOutput.Length == 0 ? "—" : engine.LatestOutput;
        variables.Text = engine.Variables.Count + engine.TextValues.Count == 0 ? "—" : string.Join("   ·   ", engine.Variables.Select(v => v.Key + " = " + engine.Show(v.Key, v.Value)).Concat(engine.TextValues.Select(v => v.Key + " = \"" + v.Value + "\"")));
        status.Text = running ? engine.Current.Label : Lang.T("Tamamlandı · " + engine.Steps + " adım" + (engine.Current.Kind == Shape.End || engine.Current.Kind == Shape.Terminal ? "" : " · Bitiş'e ulaşmadı"));
        if (ask && engine.Current.Kind == Shape.Window && windowStep != engine.Steps && (automatic || breakpointStep != engine.Steps)) {
            windowStep = engine.Steps; _ = AskWindow(); return;
        }
        if (ask) { input.Focus(); if (demo) { input.Text = engine.ReadsBoolean ? "true" : "8"; input.SelectAll(); } }
        if (IsDelay) {
            if (automatic || waiting) { elapsed.Start(); step.IsEnabled = false; clock.Interval = TimeSpan.FromMilliseconds(40); clock.Start(); }
            play.Content = elapsed.IsRunning ? "Duraklat" : "Devam et"; DelayStatus(); return;
        }
        clock.Interval = TimeSpan.FromMilliseconds((double)(speed.Value ?? 780));
        if (automatic && running && (!ask || demo)) clock.Start();
    }

    // The Window shape: a small window with its message, its picture and a field (or only a button).
    async Task AskWindow() {
        var box = engine.Current;
        string answer = null;
        try {
            var body = new StackPanel();
            body.Children.Add(Ui.Caption(string.IsNullOrWhiteSpace(box.Settings) ? "Devam etmek için değer gir." : box.Settings, 14, false, Ui.InkBrush));
            var field = Ui.Field("");
            if (box.ActionId == "click") { field.Text = "1"; field.IsVisible = false; }
            if (!string.IsNullOrEmpty(box.Picture)) {
                var bmp = new Avalonia.Media.Imaging.Bitmap(new MemoryStream(Convert.FromBase64String(box.Picture)));
                body.Children.Add(new Image { Source = bmp, Height = 205, Stretch = Stretch.Uniform, Margin = new Thickness(0, 6) });
            }
            body.Children.Add(field);
            var go = Ui.Btn("Devam et", null, Ui.Mint, Ui.Dark); var cancel = Ui.Btn("Vazgeç", null);
            go.IsDefault = true; cancel.IsCancel = true;
            var w = Ui.Dialog(string.IsNullOrWhiteSpace(box.Label) ? "Veri girişi" : box.Label.Replace('\n', ' '), body, new StackPanel { Children = { cancel, go } }, 495);
            go.Click += async (_, _) => {
                if (!Engine.ReadsText(box) && !Engine.ReadNumber(field.Text, out _)) { await Ui.Message(w, Lang.T("Geçerli bir sayı gir.")); field.Focus(); return; }
                answer = field.Text; w.Close();
            };
            cancel.Click += (_, _) => w.Close();
            w.Opened += (_, _) => { if (!Dlg.Phone) field.Focus(); };
            await w.ShowDialog(this);
        } catch (Exception ex) { Fail(ex); return; }
        if (answer == null) { Close(); return; }
        input.Text = answer; Submit();
    }
}

// The runner in a window of its own (Linux).
class RunWindow : Window {
    public readonly RunView View;
    public Box Fault => View.Fault;
    public RunWindow(Chart chart, bool auto, bool demonstration, bool standalone = false) {
        View = new RunView(chart, auto, demonstration, standalone) { Closer = Close };
        Title = RunView.Title; Width = 1010; Height = 670; MinWidth = 730; MinHeight = 520;
        WindowStartupLocation = WindowStartupLocation.CenterOwner; Background = Ui.Back(Colors.White); Content = View;
    }
}
