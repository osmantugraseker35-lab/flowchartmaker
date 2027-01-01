using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;

namespace Akis;

// The editor of the Linux and Android versions: palette, toolbar, canvas, file menu and the runner.
// On Linux it fills the main window; on Android it is the app's screen.
class Editor : DockPanel {
    public event Action<string> TitleChanged;
    public string WindowTitle { get; private set; } = "flowchartmakerots";
    public Action Exit;
    public bool Dirty => dirty;
    IStorageFile stored; // on Android: the opened or saved file, which has no path of its own
    public readonly BoardView Board = new();
    string file, untitled = "Adsız şema";
    bool dirty;
    Chart clip;
    readonly TextBlock title, zoom, guide, counts;
    readonly Button undoButton, redoButton, connect, erase;

    static readonly Shape[] Palette = { Shape.Start, Shape.End, Shape.Process, Shape.Decision, Shape.Data, Shape.ManualInput, Shape.Display, Shape.Document, Shape.Database, Shape.Preparation, Shape.Subprocess, Shape.Delay, Shape.Connector, Shape.ManualWork, Shape.OffPage, Shape.Note, Shape.Loop, Shape.Function, Shape.Window };

    static MenuItem Item(string header, Action click, string gesture = null) {
        var m = new MenuItem { Header = header };
        if (gesture != null) m.InputGesture = KeyGesture.Parse(gesture);
        m.Click += (_, _) => click(); return m;
    }

    public Editor(string initial = null) {
        Background = Ui.Back(Colors.White);

        // top bar
        bool phone = Dlg.Phone; // a phone screen is small: lower bars, one name per shape
        var top = new DockPanel { Background = new SolidColorBrush(Ui.Dark), Height = phone ? 50 : 68 };
        var brand = new StackPanel { Margin = phone ? new Thickness(12, 4, 0, 0) : new Thickness(17, 8, 0, 0), Children = {
            new TextBlock { Text = "flowchartmakerots", FontSize = phone ? 17 : 21, FontWeight = FontWeight.Bold, Foreground = Brushes.White },
            new TextBlock { Text = "Made by Osman Tuğra Şeker", FontSize = 12, Foreground = new SolidColorBrush(Color.FromRgb(205, 224, 220)) } } };
        var fileMenu = new MenuFlyout();
        fileMenu.Items.Add(Item("Yeni şema", () => _ = NewChart(), "Ctrl+N"));
        fileMenu.Items.Add(Item("Şema aç / içe aktar…", () => _ = OpenDialog(), "Ctrl+O"));
        fileMenu.Items.Add(Item("Kaydet", () => _ = Save(false), "Ctrl+S"));
        fileMenu.Items.Add(Item("Farklı kaydet…", () => _ = Save(true)));
        fileMenu.Items.Add(new Separator());
        fileMenu.Items.Add(Item("Test senaryoları…", () => _ = TestDialog()));
        fileMenu.Items.Add(new Separator());
        fileMenu.Items.Add(Item("PNG olarak aktar…", () => _ = ExportPng()));
        fileMenu.Items.Add(Item("JSON olarak aktar…", () => _ = ExportFormat("JSON dosyası", "json", "JSON")));
        fileMenu.Items.Add(Item("draw.io olarak aktar…", () => _ = ExportFormat("draw.io çizimi", "drawio", "draw.io")));
        fileMenu.Items.Add(Item("Flowgorithm (.fprg) olarak aktar…", () => _ = ExportFormat("Flowgorithm dosyası", "fprg", "Flowgorithm")));
        fileMenu.Items.Add(Item("Python (.kdv) olarak aktar…", () => _ = ExportFormat("Python dosyası", "kdv", "Python")));
        if (!Dlg.Phone) { fileMenu.Items.Add(new Separator()); fileMenu.Items.Add(Item("Çıkış", () => Exit?.Invoke())); }
        var fileButton = Ui.Btn("Dosya ▾", null, Ui.Dark, Colors.White, "Dosya işlemleri"); fileButton.Flyout = fileMenu;
        // interface language: Türkçe or English, kept for the next start
        var languages = new MenuFlyout();
        var turkish = Item("Türkçe", () => Lang.Set(false)); var english = Item("English", () => Lang.Set(true));
        turkish.ToggleType = english.ToggleType = MenuItemToggleType.Radio;
        languages.Items.Add(turkish); languages.Items.Add(english);
        languages.Opening += (_, _) => { turkish.IsChecked = !Lang.English; english.IsChecked = Lang.English; };
        var language = Ui.Btn("Dil ▾", null, Ui.Slate, Colors.White, "Arayüz dili"); language.Flyout = languages;
        var theme = Ui.Btn(ThemeColors.ButtonText, ThemeColors.Toggle, Ui.Slate, Colors.White, "Açık ya da koyu görünüm");
        var files = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 12, 0), Children = {
            language,
            theme,
            Ui.Btn("▶  Çalıştır", () => _ = RunChart(true, false), Ui.Mint, Ui.Dark, "Şemayı çalıştır (F5)"),
            Ui.Btn("Adım adım", () => _ = RunChart(false, false), Ui.Slate, Colors.White, "Birer adım ilerle (F10)"),
            fileButton,
            Ui.Btn("Kaydet", () => _ = Save(false), Ui.Slate, Colors.White, "Şemayı kaydet (Ctrl+S)") } };
        DockPanel.SetDock(files, Dock.Right); top.Children.Add(files); top.Children.Add(brand);

        // bottom status line
        var bottom = new DockPanel { Height = 34, IsVisible = !phone, Background = Ui.Back(Color.FromRgb(234, 238, 250)) };
        guide = new TextBlock { Tag = LangAva.Raw, FontSize = 12, Foreground = Ui.MutedBrush, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(14, 0) };
        counts = new TextBlock { FontSize = 12, FontWeight = FontWeight.Bold, Foreground = Ui.MutedBrush, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(14, 0) };
        DockPanel.SetDock(counts, Dock.Right); bottom.Children.Add(counts); bottom.Children.Add(guide);

        // left rail: shapes and arrow tools
        var railBrush = Ui.Back(Color.FromRgb(248, 249, 255));
        var shapes = new StackPanel { Margin = new Thickness(14, 10, 14, 10), Spacing = 4 };
        shapes.Children.Add(new TextBlock { Text = "Şekiller", FontSize = 16, FontWeight = FontWeight.Bold, Foreground = Ui.InkBrush, Margin = new Thickness(2, 0, 0, 6) });
        var glyphs = new List<Glyph>();
        foreach (var k in Palette) {
            var kind = k;
            var glyph = new Glyph(kind); glyphs.Add(glyph);
            var content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { glyph, new TextBlock { Text = phone ? Style.Names[(int)kind] : Style.Bilingual(kind), FontSize = 12, VerticalAlignment = VerticalAlignment.Center } } };
            var b = new Button { Content = content, Background = Ui.Back(Ui.Light), Foreground = Ui.InkBrush, HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Left, Padding = new Thickness(6, 4) };
            ToolTip.SetTip(b, "Şemaya ekle");
            b.Click += async (_, _) => { Board.Add(kind); Board.Focus(); await Edit(); };
            shapes.Children.Add(b);
        }
        connect = Ui.Btn("Okla bağla", () => { Board.LinkMode(!Board.Linking); Board.Focus(); }, null, null, "İlk şekle, sonra hedef şekle tıkla (B)");
        erase = Ui.Btn("Ok sil", () => { Board.EraseMode(); Board.Focus(); }, null, null, "Silmek istediğin oka veya şekle tıkla");
        var links = new StackPanel { Margin = new Thickness(14, 6, 14, 12), Children = {
            new TextBlock { Text = "Bağlantılar", FontSize = 16, FontWeight = FontWeight.Bold, Foreground = Ui.InkBrush, Margin = new Thickness(2, 0, 0, 6) },
            new StackPanel { Orientation = Orientation.Horizontal, Children = { connect, erase } } } };
        var rail = new DockPanel { Width = Dlg.Phone ? 196 : 232, Background = railBrush };
        DockPanel.SetDock(links, Dock.Bottom); rail.Children.Add(links);
        rail.Children.Add(new ScrollViewer { Content = shapes });

        // tool row above the canvas
        undoButton = Ui.Btn("↶", () => Board.History(true), null, null, "Geri al (Ctrl+Z)");
        redoButton = Ui.Btn("↷", () => Board.History(false), null, null, "Yinele (Ctrl+Y)");
        zoom = new TextBlock { FontSize = 13, FontWeight = FontWeight.Bold, Foreground = Ui.InkBrush, VerticalAlignment = VerticalAlignment.Center, Width = 48, TextAlignment = TextAlignment.Center };
        var leftTools = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(9, 0), Children = {
            undoButton, redoButton, Ui.Btn("−", () => Board.ZoomBy(1 / 1.2), null, null, "Uzaklaştır"), zoom,
            Ui.Btn("+", () => Board.ZoomBy(1.2), null, null, "Yakınlaştır"), Ui.Btn("Sığdır", Board.Fit, null, null, "Tüm şemayı göster") } };
        var alignMenu = new MenuFlyout();
        foreach (var (text, mode) in new[] { ("Sola hizala", "left"), ("Yatay orta", "hcenter"), ("Sağa hizala", "right"), ("Üste hizala", "top"), ("Dikey orta", "vcenter"), ("Alta hizala", "bottom") }) {
            string m = mode; alignMenu.Items.Add(Item(text, () => Align(m)));
        }
        alignMenu.Items.Add(new Separator());
        alignMenu.Items.Add(Item("Yatayda eşit aralık", () => Distribute(true)));
        alignMenu.Items.Add(Item("Dikeyde eşit aralık", () => Distribute(false)));
        alignMenu.Items.Add(new Separator());
        alignMenu.Items.Add(Item("Otomatik düzenle", AutoLayout));
        var alignButton = Ui.Btn("Hizala ▾", null, null, null, "Hizala ve dağıt"); alignButton.Flyout = alignMenu;
        var viewMenu = new MenuFlyout();
        var gridItem = Item("Nokta ızgarası", () => { Board.ShowGrid = !Board.ShowGrid; Board.UpdateState(); });
        var orthoItem = Item("Köşeli oklar", () => Board.Modify(() => Board.Ortho = !Board.Ortho));
        gridItem.ToggleType = MenuItemToggleType.CheckBox; orthoItem.ToggleType = MenuItemToggleType.CheckBox;
        viewMenu.Items.Add(gridItem); viewMenu.Items.Add(orthoItem); viewMenu.Items.Add(new Separator());
        viewMenu.Items.Add(Item("Sorunları denetle", () => _ = Audit()));
        viewMenu.Opening += (_, _) => { gridItem.IsChecked = Board.ShowGrid; orthoItem.IsChecked = Board.Ortho; };
        var viewButton = Ui.Btn("Görünüm ▾", null, null, null, "Izgara, ok biçimi, denetim"); viewButton.Flyout = viewMenu;
        var rightTools = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 8, 0), Children = { alignButton, viewButton } };
        title = new TextBlock { Tag = LangAva.Raw, FontSize = 16, FontWeight = FontWeight.Bold, Foreground = Ui.InkBrush, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0), TextTrimming = TextTrimming.CharacterEllipsis };
        var tools = new DockPanel { Height = phone ? 44 : 54, Background = Ui.Back(Colors.White) };
        DockPanel.SetDock(leftTools, Dock.Left); DockPanel.SetDock(rightTools, Dock.Right);
        tools.Children.Add(leftTools); tools.Children.Add(rightTools); tools.Children.Add(title);

        // canvas context menu
        var context = new ContextMenu();
        var editItem = Item("Düzenle", () => _ = Edit(), "F2");
        var copyItem = Item("Kopyala", Copy, "Ctrl+C");
        var dupItem = Item("Çoğalt", Board.Duplicate, "Ctrl+D");
        var delItem = Item("Sil", Board.Remove, "Delete");
        var fillMenu = new MenuItem { Header = "Dolgu rengi" };
        foreach (var c in Style.Swatches) { var col = c; fillMenu.Items.Add(new MenuItem { Header = Swatch(col), Command = null }); ((MenuItem)fillMenu.Items[^1]).Click += (_, _) => ApplyFill(col.ToArgb()); }
        fillMenu.Items.Add(new Separator()); fillMenu.Items.Add(Item("Varsayılan", () => ApplyFill(null)));
        var strokeMenu = new MenuItem { Header = "Çizgi rengi" };
        foreach (var c in Style.InkSwatches) { var col = c; strokeMenu.Items.Add(new MenuItem { Header = Swatch(col) }); ((MenuItem)strokeMenu.Items[^1]).Click += (_, _) => ApplyStroke(col.ToArgb()); }
        strokeMenu.Items.Add(new Separator()); strokeMenu.Items.Add(Item("Varsayılan", () => ApplyStroke(-1)));
        var fontMenu = new MenuItem { Header = "Yazı boyutu" };
        foreach (float f in new float[] { 11, 13, 15, 17, 20, 24 }) { float size = f; fontMenu.Items.Add(Item(((int)size).ToString(), () => ApplyFont(size))); }
        fontMenu.Items.Add(new Separator()); fontMenu.Items.Add(Item("Varsayılan", () => ApplyFont(0)));
        var edgeMenu = new MenuItem { Header = "Ok biçimi" };
        foreach (float w in new float[] { 1, 2, 3, 4 }) { float width = w; edgeMenu.Items.Add(Item(width + " px", () => { var e = Board.Wire; if (e != null) Board.Modify(() => e.Width = width); })); }
        edgeMenu.Items.Add(new Separator());
        edgeMenu.Items.Add(Item("Kesikli çizgi", () => { var e = Board.Wire; if (e != null) Board.Modify(() => e.Dashed = !e.Dashed); }));
        var breakpoint = Item("Bu adımda duraklat", () => { var s = Board.Selected; if (s != null) Board.Modify(() => s.Breakpoint = !s.Breakpoint); });
        breakpoint.ToggleType = MenuItemToggleType.CheckBox;
        context.Items.Add(editItem); context.Items.Add(copyItem); context.Items.Add(dupItem); context.Items.Add(delItem); context.Items.Add(new Separator());
        context.Items.Add(fillMenu); context.Items.Add(strokeMenu); context.Items.Add(fontMenu); context.Items.Add(edgeMenu); context.Items.Add(new Separator());
        context.Items.Add(Item("Sorunları denetle", () => _ = Audit())); context.Items.Add(breakpoint);
        context.Opening += (_, _) => {
            bool box = Board.Sel.Count > 0, wire = Board.Wire != null;
            editItem.IsEnabled = delItem.IsEnabled = box || wire; copyItem.IsEnabled = dupItem.IsEnabled = box;
            breakpoint.IsEnabled = Board.Selected != null; breakpoint.IsChecked = Board.Selected?.Breakpoint == true;
            fillMenu.IsEnabled = fontMenu.IsEnabled = box; strokeMenu.IsEnabled = box || wire; edgeMenu.IsEnabled = wire;
        };
        Board.ContextMenu = context;

        var body = new DockPanel { Background = Ui.Back(Color.FromRgb(216, 224, 244)) };
        DockPanel.SetDock(tools, Dock.Top); body.Children.Add(tools); body.Children.Add(new Border { Margin = new Thickness(1, 1, 0, 0), Child = Board });
        DockPanel.SetDock(top, Dock.Top); DockPanel.SetDock(bottom, Dock.Bottom); DockPanel.SetDock(rail, Dock.Left);
        Children.Add(top); Children.Add(bottom); Children.Add(rail); Children.Add(body);

        Board.Changed += () => { dirty = true; RefreshState(); };
        Board.State += RefreshState;
        Board.EditRequested += () => _ = Edit();
        bool shown = false;
        Loaded += (_, _) => {
            if (shown) return; shown = true;
            Board.Fit(); Board.Focus();
            if (initial == "--demo") Dispatcher.UIThread.Post(() => _ = RunChart(true, true));
            else if (!string.IsNullOrEmpty(initial)) _ = OpenFile(initial);
        };
        DragDrop.SetAllowDrop(this, true);
        AddHandler(DragDrop.DropEvent, (_, e) => {
            var dropped = e.DataTransfer?.TryGetFiles()?.FirstOrDefault()?.TryGetLocalPath();
            if (dropped != null) _ = OpenFile(dropped);
        });
        KeyDown += OnKey;
        Action relabel = () => { Board.Doc.Relabel(Lang.English); RefreshState(); Board.InvalidateVisual(); }; Lang.Changed += relabel; bool listening = true;
        Loaded += (_, _) => { if (!listening) { Lang.Changed += relabel; listening = true; } };
        Unloaded += (_, _) => { if (listening) { Lang.Changed -= relabel; listening = false; } };
        Action recolor = () => { theme.Content = ThemeColors.ButtonText; foreach (var g in glyphs) g.InvalidateVisual(); RefreshState(); Board.InvalidateVisual(); };
        bool colouring = false;
        Loaded += (_, _) => { if (!colouring) { ThemeColors.Changed += recolor; colouring = true; recolor(); } };
        Unloaded += (_, _) => { if (colouring) { ThemeColors.Changed -= recolor; colouring = false; } };
        RefreshState();
    }

    static Control Swatch(System.Drawing.Color c) => new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = {
        new Border { Width = 18, Height = 14, Background = new SolidColorBrush(Shapes.C(c)), BorderBrush = Brushes.Gray, BorderThickness = new Thickness(1) },
        new TextBlock { Text = "#" + c.R.ToString("X2") + c.G.ToString("X2") + c.B.ToString("X2") } } };
    void ApplyFill(int? argb) { if (Board.Sel.Count == 0) return; Board.Modify(() => { foreach (var b in Board.Sel) { b.Fill = argb ?? -1; b.WhiteFill = argb == -1; } }); }
    void ApplyStroke(int argb) {
        if (Board.Sel.Count > 0) Board.Modify(() => { foreach (var b in Board.Sel) b.Stroke = argb; });
        else if (Board.Wire != null) { var e = Board.Wire; Board.Modify(() => e.Stroke = argb); }
    }
    void ApplyFont(float f) { if (Board.Sel.Count == 0) return; Board.Modify(() => { foreach (var b in Board.Sel) b.FontSize = f; }); }
    void Align(string mode) { if (Board.Sel.Count < 2) return; var pick = Board.Sel.ToList(); Board.Modify(() => Akis.Arrange.Align(pick, mode)); }
    void Distribute(bool horizontal) { if (Board.Sel.Count < 3) return; var pick = Board.Sel.ToList(); Board.Modify(() => Akis.Arrange.Distribute(pick, horizontal)); }
    void AutoLayout() { if (Board.Doc.Boxes.Count < 2) return; Board.Modify(() => Akis.Arrange.Auto(Board.Doc)); Board.Fit(); }
    void Copy() { if (Board.Sel.Count > 0) clip = Board.Doc.Fragment(Board.Sel, 0, 0); }
    void Paste() { if (clip == null) return; Board.Paste(clip); clip = clip.Fragment(clip.Boxes, 26, 26); }

    async void OnKey(object sender, KeyEventArgs e) {
        if (e.Source is TextBox) return;
        bool ctrl = e.KeyModifiers.HasFlag(KeyModifiers.Control);
        float step = e.KeyModifiers.HasFlag(KeyModifiers.Shift) ? 1 : 8;
        e.Handled = true;
        switch (e.Key) {
            case Key.N when ctrl: await NewChart(); break;
            case Key.O when ctrl: await OpenDialog(); break;
            case Key.S when ctrl: await Save(e.KeyModifiers.HasFlag(KeyModifiers.Shift)); break;
            case Key.Z when ctrl: Board.History(true); break;
            case Key.Y when ctrl: Board.History(false); break;
            case Key.C when ctrl: Copy(); break;
            case Key.V when ctrl: Paste(); break;
            case Key.D when ctrl: Board.Duplicate(); break;
            case Key.A when ctrl: Board.SelectAll(); break;
            case Key.Delete: case Key.Back: Board.Remove(); break;
            case Key.F2: case Key.Enter: await Edit(); break;
            case Key.F5: await RunChart(true, false); break;
            case Key.F10: await RunChart(false, false); break;
            case Key.B when !ctrl: Board.LinkMode(!Board.Linking); break;
            case Key.Escape: if (Board.Linking) Board.LinkMode(false); else if (Board.Erasing) Board.EraseMode(); else { Board.Sel.Clear(); Board.Wire = null; Board.UpdateState(); } break;
            case Key.Left: Board.Nudge(-step, 0); break;
            case Key.Right: Board.Nudge(step, 0); break;
            case Key.Up: Board.Nudge(0, -step); break;
            case Key.Down: Board.Nudge(0, step); break;
            case Key.OemPlus when ctrl: case Key.Add when ctrl: Board.ZoomBy(1.2); break;
            case Key.OemMinus when ctrl: case Key.Subtract when ctrl: Board.ZoomBy(1 / 1.2); break;
            case Key.D0 when ctrl: Board.Fit(); break;
            default: e.Handled = false; break;
        }
    }

    bool editing;
    public async Task Edit() {
        if (editing) return; editing = true;
        try { await EditDialog.Edit(this, Board); } finally { editing = false; Board.Focus(); }
    }

    void RefreshState() {
        string name = file == null ? (untitled == "Adsız şema" ? Lang.T(untitled) : untitled) : Path.GetFileNameWithoutExtension(file);
        title.Text = name + (dirty ? " *" : "");
        WindowTitle = title.Text + " — flowchartmakerots"; TitleChanged?.Invoke(WindowTitle);
        counts.Text = Board.Doc.Boxes.Count + " şekil   ·   " + Board.Doc.Edges.Count + " ok";
        zoom.Text = "%" + Math.Round(Board.Zoom * 100);
        undoButton.IsEnabled = Board.CanUndo; redoButton.IsEnabled = Board.CanRedo;
        connect.Background = Ui.Back(Board.Linking ? Ui.Mint : Ui.Light); connect.Foreground = Board.Linking ? Ui.Fore(Ui.Dark) : Ui.InkBrush;
        erase.Background = Ui.Back(Board.Erasing ? Color.FromRgb(255, 214, 214) : Ui.Light);
        guide.Text = Board.Selected != null && !Board.Linking && !Board.Erasing && Board.Sel.Count == 1 ? Engine.Name(Board.Selected) + Lang.T(" · çift tıkla ya da F2 ile düzenle · sağ tık: renk ve diğerleri") : Lang.T(Board.Linking ? (Board.Source == null ? "Okun başlayacağı şekle tıkla. Vazgeçmek için Esc." : "Şimdi okun gideceği şekle tıkla.")
            : Board.Erasing ? "Silmek istediğin oka veya şekle tıkla. Bitirmek için Esc."
            : Board.Sel.Count > 1 ? Board.Sel.Count + " şekil seçili. Sürükle, hizala ya da Delete ile sil."
            : Board.Wire != null ? "Ok seçili · çift tıkla ve etiket yaz (Evet / Hayır) · Delete ile sil"
            : "Soldan bir şekil ekle · boş yeri sürükle: kaydır · tekerlek: yakınlaştır · Ctrl+sürükle: çoklu seçim");
    }

    async Task RunChart(bool auto, bool demo) {
        if (Board.Doc.Boxes.Count == 0) { await Ui.Message(this, "Önce bir şekil ekle.", "Çalıştır"); return; }
        var issues = Engine.Problems(Board.Doc);
        if (issues.Any(i => !i.Warning)) { await ShowIssues(issues, auto, demo); return; }
        await RunNow(auto, demo);
    }
    async Task RunNow(bool auto, bool demo) {
        var view = new RunView(Board.Doc.Copy(), auto, demo);
        var host = new Dlg(RunView.Title, view, 1010, 670); view.Closer = host.Close;
        await host.ShowDialog(this);
        var fault = view.Fault == null ? null : Board.Doc.ById(view.Fault.Id);
        if (fault != null) { Board.Reveal(fault); await Edit(); }
    }
    async Task ShowIssues(List<Engine.Issue> issues, bool auto, bool demo) {
        Func<Task> after = null;
        var list = new ListBox { ItemsSource = issues.Select(i => (i.Warning ? Lang.T("Uyarı · ") : "") + Engine.Name(i.Box) + "   —   " + Lang.T(i.Text)).ToList(), Height = 250, FontSize = 13 };
        var body = new StackPanel { Children = {
            new TextBlock { Text = issues.Count == 1 ? "1 sorun bulundu" : issues.Count + " sorun bulundu", FontSize = 17, FontWeight = FontWeight.Bold, Foreground = Ui.InkBrush },
            Ui.Caption("Hatalar çalışmayı durdurur, uyarılar durdurmaz. Satıra çift tıkla, şekil açılır.", 12, false), list } };
        var fix = Ui.Btn("Şekli düzenle", null, Ui.Mint, Ui.Dark); var anyway = Ui.Btn("Yine de çalıştır", null); var close = Ui.Btn("Kapat", null);
        fix.IsDefault = true; close.IsCancel = true;
        var w = Ui.Dialog("Şemayı kontrol et", body, new StackPanel { Children = { fix, anyway, close } }, 580);
        async void EditIssue() {
            int index = list.SelectedIndex; if (index < 0 || index >= issues.Count) return;
            var box = issues[index].Box;
            if (box == null) { await Ui.Message(w, "Bu sorun tek bir şekle bağlı değil. Şemayı düzenle.", "Şemayı kontrol et"); return; }
            after = async () => { Board.Reveal(box); await Edit(); }; w.Close();
        }
        fix.Click += (_, _) => EditIssue(); list.DoubleTapped += (_, _) => EditIssue();
        anyway.Click += (_, _) => { after = () => RunNow(auto, demo); w.Close(); };
        close.Click += (_, _) => w.Close();
        w.Opened += (_, _) => { if (issues.Count > 0) list.SelectedIndex = 0; };
        await w.ShowDialog(this);
        if (after != null) await after();
    }
    async Task Audit() {
        var issues = Engine.Problems(Board.Doc);
        if (issues.Count == 0) { await Ui.Message(this, "Şema temiz. Çalıştırmaya hazır.", "Sorunları denetle"); return; }
        await ShowIssues(issues, true, false);
    }
    async Task TestDialog() {
        var input = Ui.Field("", true, 68); var expected = Ui.Field(""); var report = Ui.Field("", true, 205); report.IsReadOnly = true;
        var run = Ui.Btn("Test et", () => report.Text = Lang.T(LessonExamples.Test(Board.Doc, input.Text ?? "", expected.Text ?? "")), Ui.Mint, Ui.Dark);
        var close = Ui.Btn("Kapat", null); close.IsCancel = true;
        var body = new StackPanel { Children = { Ui.Caption("Girdileri sırayla yaz (her satırda bir girdi)"), input, Ui.Caption("Beklenen son çıktı"), expected, Ui.Caption("Test sonucu ve izlenen adımlar"), report } };
        var w = Ui.Dialog("Test senaryosu", body, new StackPanel { Children = { run, close } }, 500);
        close.Click += (_, _) => w.Close();
        await w.ShowDialog(this);
    }

    // ---- files
    void LoadChart(Chart chart, string path, string name) { stored = null; file = path; untitled = name; dirty = false; Board.Reset(chart); RefreshState(); }
    async Task NewChart() { if (await Confirm()) LoadChart(new Chart(), null, "Adsız şema"); }
    public async Task<bool> Confirm() {
        if (!dirty) return true;
        var answer = await Ui.Ask(this, "Değişiklikler kaydedilsin mi?");
        return answer == false || (answer == true && await Save(false));
    }
    Task Error(string action, Exception ex) => Ui.Message(this, action + "\n\n" + ex.GetBaseException().Message);
    string SuggestedName => file != null ? Path.GetFileNameWithoutExtension(file) : string.IsNullOrWhiteSpace(untitled) || untitled == "Adsız şema" ? Lang.T("Akış şeması") : untitled;
    async Task<IStorageFile> PickSave(string kind, string ext) {
        var storage = Ui.Storage(this); if (storage == null) return null;
        return await storage.SaveFilePickerAsync(new FilePickerSaveOptions {
            Title = Lang.T(kind), SuggestedFileName = SuggestedName + "." + ext, DefaultExtension = ext, ShowOverwritePrompt = true,
            FileTypeChoices = new[] { new FilePickerFileType(Lang.T(kind)) { Patterns = new[] { "*." + ext }, MimeTypes = new[] { "application/octet-stream" } } } });
    }
    // Writes a picked file: straight to its path on Linux; through a temporary file and the file's stream on Android.
    static async Task<string> Write(IStorageFile picked, string ext, Action<string> write) {
        string path = picked.TryGetLocalPath();
        if (path != null) {
            if (!string.Equals(Path.GetExtension(path), "." + ext, StringComparison.OrdinalIgnoreCase)) path += "." + ext;
            write(path); return path;
        }
        string temp = Path.Combine(Path.GetTempPath(), "flowchartmakerots-" + Guid.NewGuid().ToString("N") + "." + ext);
        try {
            write(temp);
            byte[] bytes = File.ReadAllBytes(temp);
            await using var stream = await picked.OpenWriteAsync();
            await stream.WriteAsync(bytes);
        } finally { try { File.Delete(temp); } catch (IOException) { } }
        return null;
    }
    public async Task<bool> Save(bool choose) {
        try {
            if (!choose && stored != null) { await Write(stored, "akis", p => Board.Doc.Save(p)); dirty = false; RefreshState(); return true; }
            string path = file;
            if (path == null || choose) {
                var picked = await PickSave("Akış şeması", "akis"); if (picked == null) return false;
                path = await Write(picked, "akis", p => Board.Doc.Save(p));
                if (path == null) { stored = picked; file = null; untitled = Path.GetFileNameWithoutExtension(picked.Name); }
                else { stored = null; file = path; }
            } else Board.Doc.Save(path);
            dirty = false; RefreshState(); return true;
        } catch (Exception ex) { await Error("Şema kaydedilemedi.", ex); return false; }
    }
    public async Task OpenFile(string path) {
        if (!File.Exists(path)) { await Ui.Message(this, "Dosya bulunamadı:\n" + path); return; }
        if (!await Confirm()) return;
        try {
            var chart = Formats.Load(path);
            if (Formats.IsNative(path)) LoadChart(chart, path, "");
            else { LoadChart(chart, null, Path.GetFileNameWithoutExtension(path)); dirty = true; RefreshState(); }
        } catch (Exception ex) { await Error("Şema açılamadı.", ex); }
    }
    // Android: the picked file is read through its stream into a temporary file with the same extension.
    async Task OpenStored(IStorageFile picked) {
        if (!await Confirm()) return;
        string ext = Path.GetExtension(picked.Name);
        string temp = Path.Combine(Path.GetTempPath(), "flowchartmakerots-" + Guid.NewGuid().ToString("N") + (string.IsNullOrEmpty(ext) ? ".akis" : ext));
        try {
            await using (var input = await picked.OpenReadAsync()) await using (var output = File.Create(temp)) await input.CopyToAsync(output);
            var chart = Formats.Load(temp);
            string name = Path.GetFileNameWithoutExtension(picked.Name);
            LoadChart(chart, null, name);
            if (Formats.IsNative(temp)) stored = picked; else { dirty = true; RefreshState(); }
        } catch (Exception ex) { await Error("Şema açılamadı.", ex); }
        finally { try { File.Delete(temp); } catch (IOException) { } }
    }
    async Task OpenDialog() {
        var storage = Ui.Storage(this); if (storage == null) return;
        var files = await storage.OpenFilePickerAsync(new FilePickerOpenOptions {
            Title = Lang.T("Şema aç"), AllowMultiple = false,
            FileTypeFilter = Dlg.Phone ? null : new[] {
                new FilePickerFileType(Lang.T("Tüm şemalar")) { Patterns = new[] { "*.akis", "*.json", "*.drawio", "*.fprg", "*.kdv", "*.py" } },
                new FilePickerFileType(Lang.T("Akış şeması")) { Patterns = new[] { "*.akis" } },
                new FilePickerFileType("JSON") { Patterns = new[] { "*.json" } },
                new FilePickerFileType("draw.io") { Patterns = new[] { "*.drawio" } },
                new FilePickerFileType("Flowgorithm") { Patterns = new[] { "*.fprg" } },
                new FilePickerFileType("Python") { Patterns = new[] { "*.kdv", "*.py" } } } });
        var picked = files.FirstOrDefault(); if (picked == null) return;
        var path = picked.TryGetLocalPath();
        if (path != null) await OpenFile(path); else await OpenStored(picked);
    }
    async Task ExportFormat(string kind, string ext, string what) {
        if (Board.Doc.Boxes.Count == 0) return;
        var picked = await PickSave(kind, ext); if (picked == null) return;
        try { await Write(picked, ext, p => Formats.Save(Board.Doc, p)); } catch (Exception ex) { await Error(what + " dosyası kaydedilemedi.", ex); }
    }
    async Task ExportPng() {
        if (Board.Doc.Boxes.Count == 0) return;
        var picked = await PickSave("PNG görüntüsü", "png"); if (picked == null) return;
        try { await Write(picked, "png", p => Chart.Atomic(p, s => Board.ExportPng(s))); } catch (Exception ex) { await Error("Görüntü kaydedilemedi.", ex); }
    }
}
