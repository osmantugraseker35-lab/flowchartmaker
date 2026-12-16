using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using SD = System.Drawing;

namespace Akis {
class App : Application {
    public override void Initialize() {
        Styles.Add(new Avalonia.Themes.Fluent.FluentTheme());
        RequestedThemeVariant = Avalonia.Styling.ThemeVariant.Light;
    }
    public override void OnFrameworkInitializationCompleted() {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            desktop.MainWindow = new MainWindow(desktop.Args?.FirstOrDefault());
        base.OnFrameworkInitializationCompleted();
    }
}

static class Program {
    [STAThread]
    public static void Main(string[] args) {
        if (args.Length > 0 && (args[0] == "--surum" || args[0] == "--version")) { Console.WriteLine("flowchartmakerots 3.3.0 (Linux)"); return; }
        AppBuilder.Configure<App>().UsePlatformDetect().WithInterFont().LogToTrace().StartWithClassicDesktopLifetime(args);
    }
}

class MainWindow : Window {
    static readonly Color Dark = Color.FromRgb(28, 49, 51), Mint = Color.FromRgb(177, 238, 207), Ink = Color.FromRgb(29, 40, 55);
    readonly ChartCanvas board = new ChartCanvas();
    readonly TextBlock hint = new TextBlock { Foreground = new SolidColorBrush(Color.FromRgb(220, 235, 230)), Margin = new Thickness(12, 5), TextTrimming = TextTrimming.CharacterEllipsis };
    readonly StackPanel toolbar = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, Margin = new Thickness(8, 6) };
    readonly Stack<byte[]> undo = new Stack<byte[]>();
    Button connectButton;
    bool connecting;
    string currentFile;

    // run panel
    Border runPanel;
    TextBlock runStatus, runOutput, runVariables, runLog, inputPrompt;
    TextBox inputField;
    Button playButton, stepButton, sendButton;
    StackPanel inputRow;
    Engine engine;
    bool automatic, failed;
    readonly DispatcherTimer clock = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
    DateTime delayUntil;
    readonly List<string> outputs = new List<string>();

    static string ConfigDir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "flowchartmakerots");
    static string AutoFile => Path.Combine(ConfigDir, "son-sema.akis");

    public MainWindow(string file) {
        Title = "flowchartmakerots";
        Width = 1180; Height = 780; MinWidth = 700; MinHeight = 480;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        try { using (var s = typeof(MainWindow).Assembly.GetManifestResourceStream("flowchartmakerots.png")) Icon = new WindowIcon(s); } catch { }

        Tool("+ Şekil", null, true).Flyout = ShapeMenu(null);
        connectButton = Tool("Bağla", ToggleConnect);
        Tool("Düzenle", () => _ = EditSelected());
        Tool("Sil", DeleteSelected);
        Tool("Geri al", Undo);
        Tool("▶ Çalıştır", () => StartRun(true), true);
        Tool("Adım adım", () => StartRun(false));
        var fileButton = Tool("Dosya", null); fileButton.Flyout = FileMenu();
        Tool("−", () => board.Zoom(1 / 1.2)); Tool("+", () => board.Zoom(1.2)); Tool("Sığdır", board.Fit);

        var top = new Border { Background = new SolidColorBrush(Dark), Child = new ScrollViewer { Content = toolbar, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto, VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled } };
        var bottom = new Border { Background = new SolidColorBrush(Dark), Child = hint };
        runPanel = BuildRunPanel(); runPanel.IsVisible = false;
        var dock = new DockPanel();
        DockPanel.SetDock(top, Dock.Top); DockPanel.SetDock(bottom, Dock.Bottom); DockPanel.SetDock(runPanel, Dock.Right);
        dock.Children.Add(top); dock.Children.Add(bottom); dock.Children.Add(runPanel); dock.Children.Add(board);
        Content = dock;

        board.BoxClicked = BoxClicked;
        board.BoxOpened = b => { if (!Running) { Select(b); _ = EditBox(b); } };
        board.EdgeClicked = e => { if (Running) return; board.SelectedBox = null; board.SelectedEdge = e; board.InvalidateVisual(); Hint(); };
        board.EdgeOpened = e => { if (!Running) { board.SelectedEdge = e; _ = EditEdge(e); } };
        board.EmptyClicked = p => { if (connecting) { connecting = false; board.ConnectFrom = null; UpdateConnect(); } board.SelectedBox = null; board.SelectedEdge = null; board.InvalidateVisual(); Hint(); };
        board.MenuAt = ContextMenuAt;
        board.BeforeMove = Snapshot;
        board.Moved = Save;
        clock.Tick += (_, _) => { clock.Stop(); if (automatic) Advance(null); };
        KeyDown += OnKey;
        Closing += (_, _) => Save();

        Chart start = null;
        try { if (!string.IsNullOrEmpty(file) && File.Exists(file)) { start = Formats.Load(file); currentFile = Path.GetFullPath(file); } }
        catch (Exception ex) { Dispatcher.UIThread.Post(() => _ = Dialogs.Message(this, "Dosya açılamadı", ex.Message)); }
        try { if (start == null && File.Exists(AutoFile)) start = Chart.Open(AutoFile); } catch { }
        Load(start ?? Chart.Example(), false);
    }

    Button Tool(string text, Action click, bool strong = false) {
        var b = new Button { Content = text, Foreground = new SolidColorBrush(strong ? Dark : Colors.White), Background = new SolidColorBrush(strong ? Mint : Color.FromRgb(52, 78, 78)),
            Padding = new Thickness(12, 6), CornerRadius = new CornerRadius(7), FontWeight = FontWeight.SemiBold };
        if (click != null) b.Click += (_, _) => click();
        toolbar.Children.Add(b);
        return b;
    }

    // ---- keyboard -------------------------------------------------------------------------------
    void OnKey(object sender, KeyEventArgs e) {
        if (e.Source is TextBox || e.Source is AutoCompleteBox) return;
        bool ctrl = e.KeyModifiers.HasFlag(KeyModifiers.Control);
        if (e.Key == Key.F5) { StartRun(true); e.Handled = true; }
        else if (e.Key == Key.F10 && Running) { automatic = false; Advance(null); e.Handled = true; }
        else if (e.Key == Key.Escape) { if (Running) StopRun(); else { connecting = false; board.ConnectFrom = null; UpdateConnect(); board.SelectedBox = null; board.SelectedEdge = null; board.InvalidateVisual(); Hint(); } e.Handled = true; }
        else if (Running) return;
        else if (e.Key == Key.Delete) { DeleteSelected(); e.Handled = true; }
        else if (e.Key == Key.Enter || e.Key == Key.F2) { _ = EditSelected(); e.Handled = true; }
        else if (ctrl && e.Key == Key.Z) { Undo(); e.Handled = true; }
        else if (ctrl && e.Key == Key.S) { _ = SaveFile(e.KeyModifiers.HasFlag(KeyModifiers.Shift) ? null : currentFile, ".akis"); e.Handled = true; }
        else if (ctrl && e.Key == Key.O) { _ = OpenFile(); e.Handled = true; }
        else if (ctrl && e.Key == Key.N) { _ = NewChart(); e.Handled = true; }
        else if (ctrl && (e.Key == Key.OemPlus || e.Key == Key.Add)) { board.Zoom(1.2); e.Handled = true; }
        else if (ctrl && (e.Key == Key.OemMinus || e.Key == Key.Subtract)) { board.Zoom(1 / 1.2); e.Handled = true; }
        else if (ctrl && e.Key == Key.D0) { board.Fit(); e.Handled = true; }
        else if (e.Key == Key.L && !ctrl) { ToggleConnect(); e.Handled = true; }
    }

    // ---- chart state ----------------------------------------------------------------------------
    void Load(Chart chart, bool snapshot) {
        if (snapshot) Snapshot();
        StopRun();
        board.Doc = chart; board.SelectedBox = null; board.SelectedEdge = null; board.ConnectFrom = null;
        connecting = false; UpdateConnect();
        board.Fit(); Hint(); Save(); UpdateTitle();
    }
    void UpdateTitle() => Title = (currentFile != null ? Path.GetFileName(currentFile) + " · " : "") + "flowchartmakerots";
    void Snapshot() { try { undo.Push(board.Doc.ToBytes()); if (undo.Count > 80) { var keep = undo.Take(60).Reverse().ToList(); undo.Clear(); foreach (var k in keep) undo.Push(k); } } catch { } }
    void Modify(Action change) { Snapshot(); change(); board.InvalidateVisual(); Save(); Hint(); }
    void Undo() {
        if (Running) return;
        if (undo.Count == 0) { hint.Text = "Geri alınacak bir şey yok."; return; }
        using (var m = new MemoryStream(undo.Pop())) board.Doc = Chart.Read(m);
        board.SelectedBox = null; board.SelectedEdge = null; board.InvalidateVisual(); Save(); Hint();
    }
    void Save() { try { Directory.CreateDirectory(ConfigDir); board.Doc.Save(AutoFile); } catch { } }
    void Select(Box b) { board.SelectedBox = b; board.SelectedEdge = null; board.InvalidateVisual(); Hint(); }

    void Hint() {
        if (Running) return;
        hint.Text = connecting ? (board.ConnectFrom == null ? "Ok nereden başlasın? Bir şekle tıkla. (Esc: vazgeç)" : "Ok nereye gitsin? Hedef şekle tıkla. (Esc: vazgeç)")
            : board.SelectedBox != null ? "Seçili: " + Engine.Name(board.SelectedBox) + " · sürükleyerek taşı, çift tıklayarak düzenle, Delete ile sil, L ile bağla"
            : board.SelectedEdge != null ? "Ok seçili · çift tıklayarak etiketini değiştir, Delete ile sil"
            : "Şekle tıklayarak seç, çift tıklayarak düzenle. Sağ tık: şekil ekle. Tekerlek: yakınlaştır. F5: çalıştır.";
    }

    void BoxClicked(Box b) {
        if (Running) return;
        if (!connecting) { Select(b); return; }
        if (board.ConnectFrom == null) { board.ConnectFrom = b; board.InvalidateVisual(); Hint(); return; }
        var from = board.ConnectFrom; board.ConnectFrom = null;
        if (from == b || board.Doc.Edges.Any(e => e.From == from.Id && e.To == b.Id)) { hint.Text = from == b ? "Farklı bir hedef şekil seç." : "Bu iki şekil zaten bağlı."; board.InvalidateVisual(); connecting = false; UpdateConnect(); return; }
        string label = Engine.IsBranch(from.Kind) ? (board.Doc.Out(from).Any(e => e.Label == "Evet") ? "Hayır" : "Evet") : "";
        Modify(() => board.Doc.Link(from, b, label));
        connecting = false; UpdateConnect(); Select(b);
    }
    void ToggleConnect() {
        if (Running) return;
        connecting = !connecting; board.ConnectFrom = connecting ? board.SelectedBox : null;
        UpdateConnect(); board.InvalidateVisual(); Hint();
    }
    void UpdateConnect() { if (connectButton != null) connectButton.Content = connecting ? "Bağlama ✕" : "Bağla"; }

    static readonly (string name, Shape kind)[] Kinds = {
        ("Başlangıç", Shape.Start), ("Bitiş", Shape.End), ("İşlem", Shape.Process), ("Karar", Shape.Decision),
        ("Elle giriş (girdi al)", Shape.ManualInput), ("Ekran çıktısı", Shape.Display), ("Girdi / Çıktı", Shape.Data),
        ("Döngü", Shape.Loop), ("Hazırlık", Shape.Preparation), ("Fonksiyon", Shape.Function), ("Pencere", Shape.Window),
        ("Gecikme", Shape.Delay), ("Alt süreç", Shape.Subprocess), ("Bağlayıcı", Shape.Connector), ("Not", Shape.Note) };

    MenuFlyout ShapeMenu(SD.PointF? at) {
        var m = new MenuFlyout();
        foreach (var k in Kinds) { var item = new MenuItem { Header = k.name }; var kind = k.kind; item.Click += (_, _) => AddShape(kind, at); m.Items.Add(item); }
        return m;
    }

    void ContextMenuAt(SD.PointF p, Box box, Edge edge) {
        if (Running) return;
        var menu = new ContextMenu();
        MenuItem Item(string s, Action a) { var i = new MenuItem { Header = s }; i.Click += (_, _) => a(); menu.Items.Add(i); return i; }
        if (box != null) {
            Select(box);
            Item("Düzenle…", () => _ = EditBox(box));
            Item("Buradan ok çiz", () => { connecting = true; board.ConnectFrom = box; UpdateConnect(); board.InvalidateVisual(); Hint(); });
            Item("Çalıştırırken burada dur", () => Modify(() => box.Breakpoint = !box.Breakpoint));
            Item("Sil", DeleteSelected);
        } else if (edge != null) {
            board.SelectedBox = null; board.SelectedEdge = edge; board.InvalidateVisual();
            Item("Etiketi düzenle…", () => _ = EditEdge(edge));
            Item("Sil", DeleteSelected);
        } else {
            var add = new MenuItem { Header = "Buraya şekil ekle" };
            foreach (var k in Kinds) { var i = new MenuItem { Header = k.name }; var kind = k.kind; i.Click += (_, _) => AddShape(kind, p); add.Items.Add(i); }
            menu.Items.Add(add);
            Item("Otomatik düzenle", () => { Modify(() => Akis.Arrange.Auto(board.Doc)); board.Fit(); });
            Item("Ekrana sığdır", board.Fit);
        }
        menu.Open(board);
    }

    // A new shape goes under the selected one and is joined to it, so a chart is built top to bottom quickly.
    void AddShape(Shape kind, SD.PointF? at) {
        if (Running) return;
        var parent = at == null ? board.SelectedBox : null;
        SD.PointF p = at ?? board.Center();
        if (parent != null) {
            var r = parent.Bounds();
            p = new SD.PointF(parent.X, r.Bottom + 50 + Style.Size(kind).Height / 2);
            if (Engine.IsBranch(parent.Kind) && board.Doc.Out(parent).Any()) p = new SD.PointF(r.Right + 60 + Style.Size(kind).Width / 2, parent.Y);
            else if (board.Doc.Out(parent).Any()) parent = null;
        }
        Box created = null;
        Modify(() => {
            created = kind == Shape.Start ? board.Doc.Add(kind, p.X, p.Y, "Başla") : kind == Shape.End ? board.Doc.Add(kind, p.X, p.Y, "Bitir") : board.Doc.Add(kind, p.X, p.Y);
            if (kind == Shape.ManualInput || kind == Shape.Data) created.Label = created.Rule = "sayi";
            if (kind == Shape.Function) { created.ActionId = "0"; created.Settings = LessonExamples.Arguments[0]; created.Rule = "sonuc"; created.Label = "Fonksiyon"; }
            if (kind == Shape.Window) { created.Rule = "sonuc"; created.Settings = "Bir sayı gir."; created.Label = "Pencere"; }
            if (kind == Shape.Note) created.Label = "Not";
            if (parent != null && kind != Shape.Start && kind != Shape.Note)
                board.Doc.Link(parent, created, Engine.IsBranch(parent.Kind) ? (board.Doc.Out(parent).Any(e => e.Label == "Evet") ? "Hayır" : "Evet") : "");
        });
        Select(created); board.KeepVisible(created);
    }

    Task EditSelected() {
        if (Running) return Task.CompletedTask;
        if (board.SelectedBox != null) return EditBox(board.SelectedBox);
        if (board.SelectedEdge != null) return EditEdge(board.SelectedEdge);
        hint.Text = "Önce bir şekle ya da oka tıkla.";
        return Task.CompletedTask;
    }
    Task EditBox(Box b) => Dialogs.EditBox(this, board.Doc, b, Modify, () => { board.SelectedBox = b; DeleteSelected(); });
    Task EditEdge(Edge e) => Dialogs.EditEdge(this, board.Doc, e, Modify, () => { board.SelectedEdge = e; board.SelectedBox = null; DeleteSelected(); });

    void DeleteSelected() {
        if (Running) return;
        if (board.SelectedBox != null) { var b = board.SelectedBox; Modify(() => { board.Doc.Boxes.Remove(b); board.Doc.Edges.RemoveAll(e => e.From == b.Id || e.To == b.Id); }); board.SelectedBox = null; }
        else if (board.SelectedEdge != null) { var e = board.SelectedEdge; Modify(() => board.Doc.Edges.Remove(e)); board.SelectedEdge = null; }
        else { hint.Text = "Silmek için önce bir şekle ya da oka tıkla."; return; }
        board.InvalidateVisual(); Hint();
    }

    // ---- files ----------------------------------------------------------------------------------
    MenuFlyout FileMenu() {
        var m = new MenuFlyout();
        void Item(string s, Action a) { var i = new MenuItem { Header = s }; i.Click += (_, _) => a(); m.Items.Add(i); }
        Item("Yeni şema (Ctrl+N)", () => _ = NewChart());
        Item("Örnek şema (çift / tek)", () => { currentFile = null; Load(Chart.Example(), true); });
        Item("Aç… (Ctrl+O)", () => _ = OpenFile());
        Item("Kaydet (Ctrl+S)", () => _ = SaveFile(currentFile, ".akis"));
        Item("Farklı kaydet… (.akis)", () => _ = SaveFile(null, ".akis"));
        Item("Flowgorithm olarak kaydet (.fprg)", () => _ = SaveFile(null, ".fprg"));
        Item("draw.io olarak kaydet (.drawio)", () => _ = SaveFile(null, ".drawio"));
        Item("JSON olarak kaydet (.json)", () => _ = SaveFile(null, ".json"));
        Item("PNG resmi olarak kaydet", () => _ = SavePng());
        Item("Sorunları denetle", () => _ = Problems());
        Item("Otomatik düzenle", () => { Modify(() => Akis.Arrange.Auto(board.Doc)); board.Fit(); });
        Item("Hakkında", () => _ = Dialogs.Message(this, "flowchartmakerots", "Türkçe akış şeması düzenleyicisi, Linux sürümü 3.3.0.\n\nŞemalar Windows ve Android sürümleriyle aynı motorla çalışır; .akis, .fprg (Flowgorithm), .drawio ve .json dosyaları sürümler arasında taşınabilir.\n\ngithub.com/osmantugraseker35-lab/flowchartmaker"));
        return m;
    }

    async Task NewChart() {
        if (!await Dialogs.Confirm(this, "Açık şema silinsin mi? (Geri al ile geri getirebilirsin.)")) return;
        var c = new Chart(); var a = c.Add(Shape.Start, 0, 0, "Başla"); var z = c.Add(Shape.End, 0, 160, "Bitir"); c.Link(a, z, "");
        currentFile = null; Load(c, true);
    }

    async Task OpenFile() {
        if (Running) StopRun();
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions {
            Title = "Şema aç", AllowMultiple = false,
            FileTypeFilter = new[] { new FilePickerFileType("Akış şemaları") { Patterns = new[] { "*.akis", "*.fprg", "*.drawio", "*.json", "*.xml" } }, FilePickerFileTypes.All } });
        var path = files.FirstOrDefault()?.TryGetLocalPath();
        if (path == null) return;
        try { var c = Formats.Load(path); currentFile = Formats.IsNative(path) ? path : null; Load(c, true); hint.Text = Path.GetFileName(path) + " açıldı."; }
        catch (Exception ex) { await Dialogs.Message(this, "Dosya açılamadı", ex.Message); }
    }

    async Task SaveFile(string path, string ext) {
        if (path == null) {
            string name = currentFile != null ? Path.GetFileNameWithoutExtension(currentFile) : "sema";
            var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions {
                Title = "Kaydet", SuggestedFileName = name + ext, DefaultExtension = ext.TrimStart('.'), ShowOverwritePrompt = true,
                FileTypeChoices = new[] { new FilePickerFileType(ext.TrimStart('.').ToUpperInvariant() + " dosyası") { Patterns = new[] { "*" + ext } } } });
            path = file?.TryGetLocalPath();
            if (path == null) return;
            if (!path.EndsWith(ext, StringComparison.OrdinalIgnoreCase)) path += ext;
        }
        try {
            Formats.Save(board.Doc, path);
            if (ext == ".akis") { currentFile = path; UpdateTitle(); }
            hint.Text = Path.GetFileName(path) + " kaydedildi.";
        } catch (Exception ex) { await Dialogs.Message(this, "Kaydedilemedi", ex.Message); }
    }

    async Task SavePng() {
        var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions { Title = "PNG olarak kaydet", SuggestedFileName = (currentFile != null ? Path.GetFileNameWithoutExtension(currentFile) : "sema") + ".png", DefaultExtension = "png", ShowOverwritePrompt = true });
        var path = file?.TryGetLocalPath(); if (path == null) return;
        try {
            var r = board.Doc.Bounds(); r.Inflate(30, 30);
            var view = new ChartCanvas { Doc = board.Doc, ReadOnly = true, Width = r.Width * 2, Height = r.Height * 2 };
            view.Measure(new Size(view.Width, view.Height)); view.Arrange(new Rect(0, 0, view.Width, view.Height));
            view.Fit2x(r);
            using (var bmp = new Avalonia.Media.Imaging.RenderTargetBitmap(new PixelSize((int)view.Width, (int)view.Height))) { bmp.Render(view); bmp.Save(path); }
            hint.Text = Path.GetFileName(path) + " kaydedildi.";
        } catch (Exception ex) { await Dialogs.Message(this, "Kaydedilemedi", ex.Message); }
    }

    async Task Problems() {
        var list = Engine.Problems(board.Doc);
        if (list.Count == 0) { await Dialogs.Message(this, "Sorunları denetle", "Sorun bulunamadı. Şema çalışmaya hazır."); return; }
        var first = list.FirstOrDefault(i => i.Box != null)?.Box;
        if (first != null) { Select(first); board.KeepVisible(first); }
        await Dialogs.Message(this, "Sorunları denetle", string.Join("\n", list.Select(i => (i.Warning ? "Uyarı · " : "Hata · ") + (i.Box != null ? Engine.Name(i.Box) + ": " : "") + i.Text)));
    }

    // ---- running --------------------------------------------------------------------------------
    bool Running => runPanel.IsVisible;
    static TextBlock PanelText(double size, bool bold, Color color) => new TextBlock { FontSize = size, FontWeight = bold ? FontWeight.SemiBold : FontWeight.Normal, Foreground = new SolidColorBrush(color), TextWrapping = TextWrapping.Wrap };

    Border BuildRunPanel() {
        var p = new StackPanel { Spacing = 4, Margin = new Thickness(14, 10) };
        var bar = new WrapPanel();
        Button B(string s, Action a) { var b = Dialogs.Btn(s, a); b.Margin = new Thickness(0, 0, 6, 6); b.MinWidth = 0; bar.Children.Add(b); return b; }
        playButton = B("Duraklat", TogglePlay);
        stepButton = B("Adım (F10)", () => { automatic = false; Advance(null); });
        B("Baştan", () => StartRun(automatic));
        B("Kapat (Esc)", StopRun);
        p.Children.Add(bar);
        runStatus = PanelText(16, true, Ink); p.Children.Add(runStatus);
        inputPrompt = PanelText(13, false, Color.FromRgb(83, 98, 113));
        inputField = new TextBox();
        inputField.KeyDown += (_, e) => { if (e.Key == Key.Enter) { Submit(); e.Handled = true; } };
        sendButton = Dialogs.Btn("Onayla", Submit, true);
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 6 };
        row.Children.Add(inputField); Grid.SetColumn(sendButton, 1); row.Children.Add(sendButton);
        inputRow = new StackPanel { Spacing = 4, Children = { inputPrompt, row } };
        p.Children.Add(inputRow);
        p.Children.Add(Dialogs.Caption("EKRAN ÇIKTISI"));
        runOutput = PanelText(17, true, Color.FromRgb(18, 107, 99)); p.Children.Add(runOutput);
        p.Children.Add(Dialogs.Caption("DEĞİŞKENLER"));
        runVariables = PanelText(13.5, false, Ink); p.Children.Add(runVariables);
        p.Children.Add(Dialogs.Caption("ÇALIŞMA GÜNLÜĞÜ"));
        runLog = PanelText(12, false, Color.FromRgb(83, 98, 113)); p.Children.Add(runLog);
        return new Border { Width = 330, Background = Brushes.White, BorderBrush = new SolidColorBrush(Color.FromRgb(220, 226, 223)), BorderThickness = new Thickness(1, 0, 0, 0),
            Child = new ScrollViewer { Content = p } };
    }

    void StartRun(bool auto) {
        connecting = false; board.ConnectFrom = null; UpdateConnect();
        board.SelectedBox = null; board.SelectedEdge = null;
        clock.Stop();
        runPanel.IsVisible = true; board.ReadOnly = true; toolbar.IsEnabled = false;
        failed = false; automatic = auto; outputs.Clear(); runLog.Text = ""; delayUntil = DateTime.MinValue;
        board.Fault = null; board.Active = null; playButton.IsEnabled = stepButton.IsEnabled = true;
        hint.Text = "Çalışıyor · F10: sonraki adım · Esc: düzenleyiciye dön";
        try {
            var issue = Engine.Problems(board.Doc).FirstOrDefault(i => !i.Warning);
            if (issue != null) { Fail(new FormatException((issue.Box != null ? Engine.Name(issue.Box) + ": " : "") + issue.Text), issue.Box); return; }
            engine = new Engine(board.Doc);
            Refresh();
        } catch (Exception ex) { engine = null; Fail(ex); }
    }

    void StopRun() {
        clock.Stop(); engine = null; automatic = false;
        if (runPanel == null) return;
        runPanel.IsVisible = false; board.ReadOnly = false; toolbar.IsEnabled = true;
        board.Active = null; board.Fault = null; board.InvalidateVisual(); Hint();
    }

    void TogglePlay() { if (engine == null || failed || engine.Finished) return; automatic = !automatic; Refresh(); }
    bool IsDelay => engine != null && !engine.Finished && engine.Current.Kind == Shape.Delay;

    void Schedule() {
        clock.Stop();
        if (!automatic || engine == null || failed || engine.Finished || engine.Input) return;
        var wait = TimeSpan.FromMilliseconds(450);
        if (IsDelay) {
            if (delayUntil == DateTime.MinValue) delayUntil = DateTime.Now.AddSeconds((double)engine.Current.DelaySeconds);
            wait = delayUntil - DateTime.Now; if (wait < TimeSpan.FromMilliseconds(1)) wait = TimeSpan.FromMilliseconds(1);
        }
        clock.Interval = wait; clock.Start();
    }

    void Advance(string value) {
        if (engine == null || failed || engine.Finished) return;
        if (engine.Input && value == null) { Refresh(); inputField.Focus(); return; }
        var node = engine.Current;
        try {
            string line = engine.Step(value);
            delayUntil = DateTime.MinValue;
            runLog.Text = engine.Steps + ". " + line.Replace('\n', ' ') + "\n" + runLog.Text;
            if (node.Kind == Shape.Display || (node.Kind == Shape.Data && node.DataOutput) || node.ActionId == "message" || node.ActionId == "customMessage") outputs.Add(engine.LatestOutput);
            if (value != null) inputField.Text = "";
            Refresh();
        } catch (Exception ex) {
            if (value != null && engine.Current == node && ex is FormatException) { InputError(ex.Message); return; }
            Fail(ex, node);
        }
    }

    void Submit() {
        if (engine == null || failed || engine.Finished || !engine.Input) return;
        string v = engine.Current.Kind == Shape.Window && engine.Current.ActionId == "click" ? "1" : inputField.Text ?? "";
        if (engine.ReadsBoolean) { if (!Engine.ReadBoolean(v, out _)) { InputError("true ya da false gir."); return; } }
        else if (!Engine.ReadsText(engine.Current) && !Engine.ReadNumber(v, out _)) { InputError("Geçerli bir sayı gir."); return; }
        Advance(v);
    }
    void InputError(string s) { inputPrompt.Text = s; inputPrompt.Foreground = new SolidColorBrush(Color.FromRgb(198, 52, 52)); inputField.SelectAll(); inputField.Focus(); }

    void Fail(Exception ex, Box at = null) {
        failed = true; automatic = false; clock.Stop();
        board.Fault = at ?? engine?.Current; board.Active = null; board.InvalidateVisual();
        if (board.Fault != null) board.KeepVisible(board.Fault);
        runStatus.Foreground = new SolidColorBrush(Color.FromRgb(198, 52, 52));
        runStatus.Text = "Hata" + (board.Fault != null ? " · " + Engine.Name(board.Fault) : "");
        runLog.Text = "HATA: " + ex.Message + "\n" + runLog.Text;
        inputRow.IsVisible = false; playButton.IsEnabled = stepButton.IsEnabled = false;
        runOutput.Text = outputs.Count == 0 ? "—" : string.Join("\n", outputs.Skip(Math.Max(0, outputs.Count - 8)));
        _ = Dialogs.Message(this, "Çalışma durdu", ex.Message);
    }

    void Refresh() {
        if (engine == null) return;
        bool running = !engine.Finished, ask = running && engine.Input;
        if (automatic && running && engine.Current.Breakpoint && engine.Steps > 0 && !ask) automatic = false;
        board.Active = running ? engine.Current : null;
        if (running) board.KeepVisible(engine.Current);
        board.InvalidateVisual();
        runStatus.Foreground = new SolidColorBrush(Ink);
        runStatus.Text = running ? "Adım " + (engine.Steps + 1) + " · " + (engine.Current.Label ?? "").Replace('\n', ' ')
            : "Tamamlandı · " + engine.Steps + " adım" + (engine.Current.Kind == Shape.End || engine.Current.Kind == Shape.Terminal ? "" : " · Bitiş'e ulaşmadı");
        if (IsDelay) runStatus.Text += " · " + engine.Current.DelaySeconds + " sn bekleniyor";
        playButton.Content = automatic ? "Duraklat" : "Otomatik";
        playButton.IsEnabled = running; stepButton.IsEnabled = running && !ask;
        runOutput.Text = outputs.Count == 0 ? "—" : string.Join("\n", outputs.Skip(Math.Max(0, outputs.Count - 8)));
        var vars = engine.Variables.Select(v => v.Key + " = " + engine.Show(v.Key, v.Value)).Concat(engine.TextValues.Select(v => v.Key + " = \"" + v.Value + "\"")).ToList();
        runVariables.Text = vars.Count == 0 ? "—" : string.Join("\n", vars);
        inputRow.IsVisible = ask;
        if (ask) {
            var b = engine.Current;
            bool text = Engine.ReadsText(b), click = b.Kind == Shape.Window && b.ActionId == "click";
            string target = string.IsNullOrWhiteSpace(b.Rule) ? (text ? "metin" : "sayi") : b.Rule.Trim();
            inputPrompt.Foreground = new SolidColorBrush(Color.FromRgb(83, 98, 113));
            inputPrompt.Text = b.Kind == Shape.Window ? (string.IsNullOrWhiteSpace(b.Settings) ? "Devam etmek için değer gir." : b.Settings)
                : engine.ReadsBoolean ? target + " için true ya da false gir" : text ? target + " için metin gir" : b.ActionId == "integer" ? target + " için tam sayı gir" : target + " için sayı gir";
            inputField.IsVisible = !click; sendButton.Content = click ? "Devam et" : "Onayla";
            if (!click) Dispatcher.UIThread.Post(() => inputField.Focus(), DispatcherPriority.Input);
        }
        Schedule();
    }
}
}
