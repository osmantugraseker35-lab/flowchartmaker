using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.Graphics;
using Android.OS;
using Android.Provider;
using Android.Text;
using Android.Views;
using Android.Views.InputMethods;
using Android.Widget;
using SD = System.Drawing;

namespace Akis {
[Activity(Label = "flowchartmakerots", MainLauncher = true, Exported = true,
    ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize | ConfigChanges.Keyboard | ConfigChanges.KeyboardHidden,
    WindowSoftInputMode = SoftInput.AdjustResize)]
[IntentFilter(new[] { Intent.ActionView }, Categories = new[] { Intent.CategoryDefault, Intent.CategoryBrowsable },
    DataSchemes = new[] { "content", "file" }, DataMimeType = "*/*", DataPathPatterns = new[] { ".*\\.akis", ".*\\.fprg", ".*\\.drawio" })]
public class MainActivity : Activity {
    const int OpenCode = 11, SaveCode = 12;
    static readonly Color Dark = Color.Rgb(28, 49, 51), Mint = Color.Rgb(177, 238, 207), Ink = Color.Rgb(29, 40, 55);

    ChartView board;
    ScrollView detailScroll;
    TextView hint, runStatus, runOutput, runVariables, runLog, inputPrompt;
    LinearLayout runPanel, inputRow, toolbar;
    HorizontalScrollView toolbarScroll;
    EditText inputField;
    Button playButton, stepButton, sendButton, connectButton;
    readonly Stack<byte[]> undo = new Stack<byte[]>();
    bool connecting;
    string fileName = "sema.akis", saveExt = ".akis";

    Engine engine;
    bool automatic, failed;
    readonly Handler clock = new Handler(Looper.MainLooper);
    long delayUntil;
    readonly List<string> outputs = new List<string>();

    string AutoFile => System.IO.Path.Combine(FilesDir.AbsolutePath, "son-sema.akis");

    protected override void OnCreate(Bundle state) {
        base.OnCreate(state);
        var root = new LinearLayout(this) { Orientation = Orientation.Vertical };
        root.SetBackgroundColor(Dark);

        // toolbar
        toolbar = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        toolbar.SetPadding(Dp(6), Dp(4), Dp(6), Dp(4));
        toolbarScroll = new HorizontalScrollView(this) { HorizontalScrollBarEnabled = false };
        toolbarScroll.AddView(toolbar);
        root.AddView(toolbarScroll, new LinearLayout.LayoutParams(-1, -2));
        Tool("+ Şekil", AddShapeMenu, true);
        connectButton = Tool("Bağla", ToggleConnect);
        Tool("Düzenle", EditSelected);
        Tool("Sil", DeleteSelected);
        Tool("Geri al", Undo);
        Tool("▶ Çalıştır", () => StartRun(true), true);
        Tool("Dosya", FileMenu);

        board = new ChartView(this);
        root.AddView(board, new LinearLayout.LayoutParams(-1, 0, 1));

        hint = new TextView(this);
        hint.SetTextColor(Color.Rgb(220, 235, 230));
        hint.SetTextSize(Android.Util.ComplexUnitType.Sp, 13);
        hint.SetPadding(Dp(12), Dp(5), Dp(12), Dp(6));
        root.AddView(hint, new LinearLayout.LayoutParams(-1, -2));

        runPanel = BuildRunPanel();
        runPanel.Visibility = ViewStates.Gone;
        root.AddView(runPanel, new LinearLayout.LayoutParams(-1, -2));

        SetContentView(root);
        // Android 15+ draws behind the system bars: keep the toolbar and the input field clear of them and of the keyboard.
        root.SetOnApplyWindowInsetsListener(new Insets());

        board.BoxTapped = BoxTapped;
        board.BoxOpened = b => { if (!Running) { Select(b); EditBox(b); } };
        board.EdgeTapped = e => { if (Running) return; board.SelectedBox = null; board.SelectedEdge = e; board.Invalidate(); Hint(); };
        board.EmptyTapped = p => { if (connecting) { connecting = false; board.ConnectFrom = null; UpdateConnect(); } board.SelectedBox = null; board.SelectedEdge = null; board.Invalidate(); Hint(); };
        board.EmptyHeld = p => { if (!Running) AddShapeMenu(p); };
        board.BeforeMove = Snapshot;
        board.Moved = Save;

        Chart start = null;
        try { if (Intent?.Data != null) start = OpenUri(Intent.Data); } catch (Exception ex) { Toast(ex.Message); }
        try { if (start == null && File.Exists(AutoFile)) start = Chart.Open(AutoFile); } catch { }
        Load(start ?? Chart.Example(), false);
    }

    class Insets : Java.Lang.Object, View.IOnApplyWindowInsetsListener {
        public WindowInsets OnApplyWindowInsets(View v, WindowInsets insets) {
            int top, bottom, left, right;
            if (Build.VERSION.SdkInt >= BuildVersionCodes.R) {
                var i = insets.GetInsets(WindowInsets.Type.SystemBars() | WindowInsets.Type.Ime() | WindowInsets.Type.DisplayCutout());
                top = i.Top; bottom = i.Bottom; left = i.Left; right = i.Right;
            } else {
#pragma warning disable CS0618
                top = insets.SystemWindowInsetTop; bottom = insets.SystemWindowInsetBottom; left = insets.SystemWindowInsetLeft; right = insets.SystemWindowInsetRight;
#pragma warning restore CS0618
            }
            v.SetPadding(left, top, right, bottom);
            return insets;
        }
    }

    int Dp(float v) => Dialogs.Dp(this, v);
    void Toast(string s) => Android.Widget.Toast.MakeText(this, s, ToastLength.Long).Show();

    Button Tool(string text, Action click, bool strong = false) {
        var b = new Button(this) { Text = text };
        b.SetAllCaps(false);
        b.SetTextSize(Android.Util.ComplexUnitType.Sp, 14);
        b.SetTextColor(strong ? Dark : Color.White);
        var bg = new Android.Graphics.Drawables.GradientDrawable();
        bg.SetCornerRadius(Dp(8)); bg.SetColor(strong ? Mint : Color.Rgb(52, 78, 78));
        b.Background = bg;
        b.SetPadding(Dp(11), 0, Dp(11), 0);
        b.SetMinWidth(0); b.SetMinimumWidth(0);
        b.Click += (_, _) => click();
        var lp = new LinearLayout.LayoutParams(-2, Dp(40)); lp.SetMargins(Dp(2), 0, Dp(2), 0);
        toolbar.AddView(b, lp);
        return b;
    }

    // ---- chart state --------------------------------------------------------------------------
    void Load(Chart chart, bool snapshot) {
        if (snapshot) Snapshot();
        StopRun();
        board.Doc = chart; board.SelectedBox = null; board.SelectedEdge = null; board.ConnectFrom = null;
        connecting = false; UpdateConnect();
        board.Fit(); Hint(); Save();
    }
    void Snapshot() { try { undo.Push(board.Doc.ToBytes()); while (undo.Count > 60) { var keep = undo.Reverse().Skip(1).ToList(); undo.Clear(); foreach (var k in keep) undo.Push(k); } } catch { } }
    void Modify(Action change) { Snapshot(); change(); board.Invalidate(); Save(); Hint(); }
    void Undo() {
        if (Running) return;
        if (undo.Count == 0) { Toast("Geri alınacak bir şey yok."); return; }
        using (var m = new MemoryStream(undo.Pop())) board.Doc = Chart.Read(m);
        board.SelectedBox = null; board.SelectedEdge = null; board.Invalidate(); Save(); Hint();
    }
    void Save() { try { board.Doc.Save(AutoFile); } catch { } }
    protected override void OnPause() { base.OnPause(); Save(); clock.RemoveCallbacksAndMessages(null); }
    protected override void OnResume() { base.OnResume(); if (Running && automatic) Schedule(); }

    void Select(Box b) { board.SelectedBox = b; board.SelectedEdge = null; board.Invalidate(); Hint(); }

    void Hint() {
        if (Running) return;
        string s = connecting ? (board.ConnectFrom == null ? "Ok nereden başlasın? Bir şekle dokun." : "Ok nereye gitsin? Hedef şekle dokun.")
            : board.SelectedBox != null ? "Seçili: " + Engine.Name(board.SelectedBox) + " · sürükleyerek taşı, tekrar dokunarak düzenle"
            : board.SelectedEdge != null ? "Ok seçili · Düzenle ile etiketini değiştir, Sil ile kaldır"
            : "Şekle dokunarak seç, tekrar dokunarak düzenle. Boş yere basılı tutarak şekil ekle. İki parmakla yakınlaştır.";
        hint.Text = s;
    }

    void BoxTapped(Box b) {
        if (Running) return;
        if (!connecting) { if (board.SelectedBox == b) EditBox(b); else Select(b); return; } // a second tap opens the shape
        if (board.ConnectFrom == null) { board.ConnectFrom = b; board.Invalidate(); Hint(); return; }
        var from = board.ConnectFrom;
        board.ConnectFrom = null;
        if (from == b) { Toast("Bir şekli kendisine bağlamak için farklı bir hedef seç."); board.Invalidate(); Hint(); return; }
        if (board.Doc.Edges.Any(e => e.From == from.Id && e.To == b.Id)) { Toast("Bu iki şekil zaten bağlı."); board.Invalidate(); Hint(); return; }
        string label = "";
        if (Engine.IsBranch(from.Kind)) {
            var labels = board.Doc.Out(from).Select(e => e.Label).ToList();
            label = labels.Any(l => l == "Evet") ? "Hayır" : "Evet";
        }
        Modify(() => board.Doc.Link(from, b, label));
        connecting = false; UpdateConnect();
        Select(b);
    }

    void ToggleConnect() {
        if (Running) return;
        connecting = !connecting;
        board.ConnectFrom = connecting ? board.SelectedBox : null;
        UpdateConnect(); board.Invalidate(); Hint();
    }
    void UpdateConnect() {
        if (connectButton == null) return;
        connectButton.Text = connecting ? "Bağlama ✕" : "Bağla";
    }

    static readonly (string name, Shape kind)[] Kinds = {
        ("Başlangıç", Shape.Start), ("Bitiş", Shape.End), ("İşlem", Shape.Process), ("Karar", Shape.Decision),
        ("Elle giriş (girdi al)", Shape.ManualInput), ("Ekran çıktısı", Shape.Display), ("Girdi / Çıktı", Shape.Data),
        ("Döngü", Shape.Loop), ("Hazırlık", Shape.Preparation), ("Fonksiyon", Shape.Function), ("Pencere", Shape.Window),
        ("Gecikme", Shape.Delay), ("Alt süreç", Shape.Subprocess), ("Bağlayıcı", Shape.Connector), ("Not", Shape.Note)
    };

    void AddShapeMenu() => AddShapeMenu(null);
    void AddShapeMenu(SD.PointF? at) {
        if (Running) return;
        new AlertDialog.Builder(this).SetTitle("Şekil ekle")
            .SetItems(Kinds.Select(k => k.name).ToArray(), (s, e) => AddShape(Kinds[e.Which].kind, at)).Show();
    }

    // A new shape goes under the selected one and is joined to it, so a chart is built top to bottom with a few taps.
    void AddShape(Shape kind, SD.PointF? at) {
        var parent = at == null ? board.SelectedBox : null;
        SD.PointF p = at ?? board.Center();
        if (parent != null) {
            var r = parent.Bounds();
            p = new SD.PointF(parent.X, r.Bottom + 50 + Style.Size(kind).Height / 2);
            if (Engine.IsBranch(parent.Kind) && board.Doc.Out(parent).Any()) p = new SD.PointF(r.Right + 60 + Style.Size(kind).Width / 2, parent.Y);
            else if (board.Doc.Out(parent).Any() && !Engine.IsBranch(parent.Kind)) parent = null; // already goes somewhere: just place it
        }
        Box created = null;
        Modify(() => {
            created = kind == Shape.Start ? board.Doc.Add(kind, p.X, p.Y, "Başla") : kind == Shape.End ? board.Doc.Add(kind, p.X, p.Y, "Bitir") : board.Doc.Add(kind, p.X, p.Y);
            if (kind == Shape.ManualInput || kind == Shape.Data) { created.Label = created.Rule = "sayi"; }
            if (kind == Shape.Function) { created.ActionId = "0"; created.Settings = LessonExamples.Arguments[0]; created.Rule = "sonuc"; created.Label = "Fonksiyon"; }
            if (kind == Shape.Window) { created.Rule = "sonuc"; created.Settings = "Bir sayı gir."; created.Label = "Pencere"; }
            if (kind == Shape.Note) created.Label = "Not";
            if (parent != null && kind != Shape.Start && kind != Shape.Note) {
                string label = "";
                if (Engine.IsBranch(parent.Kind)) label = board.Doc.Out(parent).Any(e => e.Label == "Evet") ? "Hayır" : "Evet";
                board.Doc.Link(parent, created, label);
            }
        });
        Select(created);
        board.KeepVisible(created);
    }

    void EditSelected() {
        if (Running) return;
        if (board.SelectedBox != null) EditBox(board.SelectedBox);
        else if (board.SelectedEdge != null) EditEdge(board.SelectedEdge);
        else Toast("Önce bir şekle ya da oka dokun.");
    }
    void EditBox(Box b) => Dialogs.EditBox(this, board.Doc, b, Modify, () => { board.SelectedBox = b; DeleteSelected(); });
    void EditEdge(Edge e) => Dialogs.EditEdge(this, board.Doc, e, Modify, () => { board.SelectedEdge = e; board.SelectedBox = null; DeleteSelected(); });

    void DeleteSelected() {
        if (Running) return;
        if (board.SelectedBox != null) {
            var b = board.SelectedBox;
            Modify(() => { board.Doc.Boxes.Remove(b); board.Doc.Edges.RemoveAll(e => e.From == b.Id || e.To == b.Id); });
            board.SelectedBox = null;
        } else if (board.SelectedEdge != null) {
            var e = board.SelectedEdge;
            Modify(() => board.Doc.Edges.Remove(e));
            board.SelectedEdge = null;
        } else { Toast("Silmek için önce bir şekle ya da oka dokun."); return; }
        board.Invalidate(); Hint();
    }

    // ---- file menu ------------------------------------------------------------------------------
    void FileMenu() {
        if (Running) StopRun();
        string[] items = { "Yeni şema", "Örnek şema (çift / tek)", "Aç… (.akis, .fprg, .drawio, .json)", "Kaydet (.akis)", "Flowgorithm olarak kaydet (.fprg)",
            "draw.io olarak kaydet (.drawio)", "JSON olarak kaydet (.json)", "Sorunları denetle", "Otomatik düzenle", "Şemayı ekrana sığdır", "Hakkında" };
        new AlertDialog.Builder(this).SetTitle("Dosya").SetItems(items, (s, e) => {
            switch (e.Which) {
                case 0: Confirm("Açık şema silinsin mi?", () => { var c = new Chart(); var a = c.Add(Shape.Start, 0, 0, "Başla"); var z = c.Add(Shape.End, 0, 160, "Bitir"); c.Link(a, z, ""); fileName = "sema.akis"; Load(c, true); }); break;
                case 1: Load(Chart.Example(), true); break;
                case 2: Pick(); break;
                case 3: SaveAs(".akis"); break;
                case 4: SaveAs(".fprg"); break;
                case 5: SaveAs(".drawio"); break;
                case 6: SaveAs(".json"); break;
                case 7: Problems(); break;
                case 8: Modify(() => Arrange.Auto(board.Doc)); board.Fit(); break;
                case 9: board.Fit(); break;
                case 10: Dialogs.Message(this, "flowchartmakerots", "Türkçe akış şeması düzenleyicisi, Android sürümü.\n\nŞemalar Windows sürümüyle aynı motorla çalışır; .akis, .fprg (Flowgorithm), .drawio ve .json dosyaları iki sürüm arasında taşınabilir.\n\ngithub.com/osmantugraseker35-lab/flowchartmaker"); break;
            }
        }).Show();
    }
    void Confirm(string q, Action yes) => new AlertDialog.Builder(this).SetMessage(q).SetPositiveButton("Evet", (s, e) => yes()).SetNegativeButton("Vazgeç", (s, e) => { }).Show();

    void Problems() {
        var list = Engine.Problems(board.Doc);
        if (list.Count == 0) { Dialogs.Message(this, "Sorunları denetle", "Sorun bulunamadı. Şema çalışmaya hazır."); return; }
        var lines = list.Select(i => (i.Warning ? "Uyarı · " : "Hata · ") + (i.Box != null ? Engine.Name(i.Box) + ": " : "") + i.Text).ToArray();
        new AlertDialog.Builder(this).SetTitle("Sorunları denetle").SetItems(lines, (s, e) => {
            var box = list[e.Which].Box; if (box != null) { Select(box); board.KeepVisible(box); }
        }).SetPositiveButton("Kapat", (s, e) => { }).Show();
    }

    void Pick() {
        var i = new Intent(Intent.ActionOpenDocument);
        i.AddCategory(Intent.CategoryOpenable);
        i.SetType("*/*");
        StartActivityForResult(i, OpenCode);
    }
    void SaveAs(string ext) {
        saveExt = ext;
        var i = new Intent(Intent.ActionCreateDocument);
        i.AddCategory(Intent.CategoryOpenable);
        i.SetType(ext == ".json" ? "application/json" : ext == ".akis" ? "application/octet-stream" : "application/xml");
        i.PutExtra(Intent.ExtraTitle, System.IO.Path.GetFileNameWithoutExtension(fileName) + ext);
        StartActivityForResult(i, SaveCode);
    }

    string DisplayName(Android.Net.Uri uri) {
        try {
            using (var cursor = ContentResolver.Query(uri, new[] { IOpenableColumns.DisplayName }, null, null, null)) {
                if (cursor != null && cursor.MoveToFirst()) return cursor.GetString(0);
            }
        } catch { }
        return uri.LastPathSegment ?? "sema.akis";
    }

    Chart OpenUri(Android.Net.Uri uri) {
        string name = DisplayName(uri), ext = System.IO.Path.GetExtension(name).ToLowerInvariant();
        if (ext != ".fprg" && ext != ".drawio" && ext != ".json" && ext != ".xml") ext = ".akis";
        string tmp = System.IO.Path.Combine(CacheDir.AbsolutePath, "acilan" + ext);
        using (var input = ContentResolver.OpenInputStream(uri))
        using (var output = File.Create(tmp)) input.CopyTo(output);
        try { var c = Formats.Load(tmp); fileName = name; return c; }
        finally { File.Delete(tmp); }
    }

    protected override void OnActivityResult(int requestCode, Result resultCode, Intent data) {
        base.OnActivityResult(requestCode, resultCode, data);
        if (resultCode != Result.Ok || data?.Data == null) return;
        try {
            if (requestCode == OpenCode) { Load(OpenUri(data.Data), true); Toast(fileName + " açıldı."); }
            else if (requestCode == SaveCode) {
                string tmp = System.IO.Path.Combine(CacheDir.AbsolutePath, "kayit" + saveExt);
                Formats.Save(board.Doc, tmp);
                using (var output = ContentResolver.OpenOutputStream(data.Data, "wt"))
                using (var input = File.OpenRead(tmp)) input.CopyTo(output);
                File.Delete(tmp);
                fileName = DisplayName(data.Data);
                Toast(fileName + " kaydedildi.");
            }
        } catch (Exception ex) { Dialogs.Message(this, requestCode == OpenCode ? "Dosya açılamadı" : "Kaydedilemedi", ex.Message); }
    }

    protected override void OnNewIntent(Intent intent) {
        base.OnNewIntent(intent);
        if (intent?.Data == null) return;
        try { Load(OpenUri(intent.Data), true); } catch (Exception ex) { Dialogs.Message(this, "Dosya açılamadı", ex.Message); }
    }

    // ---- running --------------------------------------------------------------------------------
    bool Running => runPanel.Visibility == ViewStates.Visible;

    TextView PanelText(float size, bool bold, Color color) {
        var t = new TextView(this);
        t.SetTextSize(Android.Util.ComplexUnitType.Sp, size);
        t.SetTextColor(color);
        if (bold) t.SetTypeface(null, TypefaceStyle.Bold);
        return t;
    }

    LinearLayout BuildRunPanel() {
        var p = new LinearLayout(this) { Orientation = Orientation.Vertical };
        p.SetBackgroundColor(Color.White);
        p.SetPadding(Dp(12), Dp(8), Dp(12), Dp(8));
        var bar = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        Button B(string s, Action a, bool strong = false) {
            var b = Dialogs.Btn(this, s, a);
            b.SetTextSize(Android.Util.ComplexUnitType.Sp, 14);
            bar.AddView(b, new LinearLayout.LayoutParams(0, -2, 1));
            return b;
        }
        playButton = B("Duraklat", TogglePlay);
        stepButton = B("Adım", () => { automatic = false; Advance(null); });
        B("Baştan", () => StartRun(automatic));
        B("Kapat", StopRun);
        p.AddView(bar);
        runStatus = PanelText(16, true, Ink);
        runStatus.SetMaxLines(2);
        p.AddView(runStatus);
        inputRow = new LinearLayout(this) { Orientation = Orientation.Vertical };
        inputPrompt = PanelText(14, false, Color.Rgb(83, 98, 113));
        inputRow.AddView(inputPrompt);
        var row = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        inputField = new EditText(this) { ImeOptions = ImeAction.Done };
        inputField.SetSingleLine(true);
        inputField.EditorAction += (s, e) => { if (e.ActionId == ImeAction.Done || e.ActionId == ImeAction.Go || e.ActionId == ImeAction.Unspecified) { Submit(); e.Handled = true; } };
        row.AddView(inputField, new LinearLayout.LayoutParams(0, -2, 1));
        sendButton = Dialogs.Btn(this, "Onayla", Submit);
        row.AddView(sendButton);
        inputRow.AddView(row);
        p.AddView(inputRow);
        // output, variables and the log scroll inside a fixed height, so the chart keeps most of the screen
        var details = new LinearLayout(this) { Orientation = Orientation.Vertical };
        details.AddView(Dialogs.Caption(this, "EKRAN ÇIKTISI"));
        runOutput = PanelText(17, true, Color.Rgb(18, 107, 99));
        details.AddView(runOutput);
        details.AddView(Dialogs.Caption(this, "DEĞİŞKENLER"));
        runVariables = PanelText(14, false, Ink);
        details.AddView(runVariables);
        details.AddView(Dialogs.Caption(this, "ÇALIŞMA GÜNLÜĞÜ"));
        runLog = PanelText(12.5f, false, Color.Rgb(83, 98, 113));
        details.AddView(runLog);
        detailScroll = new ScrollView(this);
        detailScroll.AddView(details);
        p.AddView(detailScroll, new LinearLayout.LayoutParams(-1, Dp(170)));
        return p;
    }

    void StartRun(bool auto) {
        connecting = false; board.ConnectFrom = null; UpdateConnect();
        board.SelectedBox = null; board.SelectedEdge = null;
        clock.RemoveCallbacksAndMessages(null);
        runPanel.Visibility = ViewStates.Visible;
        board.ReadOnly = true;
        toolbarScroll.Visibility = ViewStates.Gone;
        hint.Visibility = ViewStates.Gone;
        failed = false; automatic = auto; outputs.Clear(); runLog.Text = ""; delayUntil = 0;
        board.Fault = null; board.Active = null;
        try {
            var issues = Engine.Problems(board.Doc).Where(i => !i.Warning).ToList();
            if (issues.Count > 0) throw new FormatException((issues[0].Box != null ? Engine.Name(issues[0].Box) + ": " : "") + issues[0].Text);
            engine = new Engine(board.Doc);
            Refresh();
        } catch (Exception ex) { engine = null; Fail(ex, issueBox: Engine.Problems(board.Doc).FirstOrDefault(i => !i.Warning)?.Box); }
    }

    void StopRun() {
        clock.RemoveCallbacksAndMessages(null);
        engine = null; automatic = false;
        if (runPanel == null) return;
        runPanel.Visibility = ViewStates.Gone;
        hint.Visibility = ViewStates.Visible;
        board.ReadOnly = false; board.Active = null; board.Fault = null; board.Invalidate();
        toolbarScroll.Visibility = ViewStates.Visible;
        HideKeyboard();
        Hint();
    }
    public override void OnBackPressed() { if (Running) StopRun(); else base.OnBackPressed(); }

    void TogglePlay() {
        if (engine == null || failed || engine.Finished) return;
        automatic = !automatic;
        Refresh();
    }

    bool IsDelay => engine != null && !engine.Finished && engine.Current.Kind == Shape.Delay;

    void Schedule() {
        clock.RemoveCallbacksAndMessages(null);
        if (!automatic || engine == null || failed || engine.Finished || engine.Input) return;
        long wait = 450;
        if (IsDelay) {
            if (delayUntil == 0) delayUntil = SystemClock.UptimeMillis() + (long)(engine.Current.DelaySeconds * 1000);
            wait = Math.Max(0, delayUntil - SystemClock.UptimeMillis());
        }
        clock.PostDelayed(() => { if (automatic) Advance(null); }, wait);
    }

    void Advance(string value) {
        if (engine == null || failed || engine.Finished) return;
        if (engine.Input && value == null) { Refresh(); inputField.RequestFocus(); return; }
        var node = engine.Current;
        try {
            string line = engine.Step(value);
            delayUntil = 0;
            runLog.Text = engine.Steps + ". " + line.Replace('\n', ' ') + "\n" + runLog.Text; // newest first: visible without scrolling
            if (node.Kind == Shape.Display || (node.Kind == Shape.Data && node.DataOutput) || node.ActionId == "message" || node.ActionId == "customMessage")
                outputs.Add(engine.LatestOutput);
            if (value != null) inputField.Text = "";
            Refresh();
        } catch (Exception ex) {
            if (value != null && engine.Current == node && ex is FormatException) { // a wrong input: ask again, the run goes on
                inputPrompt.Text = ex.Message; inputPrompt.SetTextColor(Color.Rgb(198, 52, 52));
                inputField.SelectAll(); inputField.RequestFocus(); return;
            }
            Fail(ex, node);
        }
    }

    void Submit() {
        if (engine == null || failed || engine.Finished || !engine.Input) return;
        string v = engine.Current.Kind == Shape.Window && engine.Current.ActionId == "click" ? "1" : inputField.Text;
        if (engine.ReadsBoolean) { if (!Engine.ReadBoolean(v, out _)) { InputError("true ya da false gir."); return; } }
        else if (!Engine.ReadsText(engine.Current) && !Engine.ReadNumber(v, out _)) { InputError("Geçerli bir sayı gir."); return; }
        Advance(v);
    }
    void InputError(string s) { inputPrompt.Text = s; inputPrompt.SetTextColor(Color.Rgb(198, 52, 52)); inputField.SelectAll(); inputField.RequestFocus(); }

    void Fail(Exception ex, Box issueBox = null) {
        failed = true; automatic = false; clock.RemoveCallbacksAndMessages(null);
        board.Fault = issueBox ?? engine?.Current; board.Active = null; board.Invalidate();
        if (board.Fault != null) board.KeepVisible(board.Fault);
        runStatus.SetTextColor(Color.Rgb(198, 52, 52));
        runStatus.Text = "Hata" + (board.Fault != null ? " · " + Engine.Name(board.Fault) : "");
        runLog.Text = "HATA: " + ex.Message + "\n" + runLog.Text;
        inputRow.Visibility = ViewStates.Gone;
        playButton.Enabled = stepButton.Enabled = false;
        runOutput.Text = outputs.Count == 0 ? "—" : string.Join("\n", outputs.Skip(Math.Max(0, outputs.Count - 6)));
        Dialogs.Message(this, "Çalışma durdu", ex.Message);
        HideKeyboard();
    }

    void Refresh() {
        if (engine == null) return;
        bool running = !engine.Finished, ask = running && engine.Input;
        if (automatic && running && engine.Current.Breakpoint && engine.Steps > 0 && !ask) automatic = false;
        board.Active = running ? engine.Current : null;
        if (running) board.KeepVisible(engine.Current);
        board.Invalidate();
        runStatus.SetTextColor(Ink);
        runStatus.Text = running ? "Adım " + (engine.Steps + 1) + " · " + (engine.Current.Label ?? "").Replace('\n', ' ')
            : "Tamamlandı · " + engine.Steps + " adım" + (engine.Current.Kind == Shape.End || engine.Current.Kind == Shape.Terminal ? "" : " · Bitiş'e ulaşmadı");
        playButton.Text = automatic ? "Duraklat" : "Otomatik";
        playButton.Enabled = running; stepButton.Enabled = running && !ask;
        runOutput.Text = outputs.Count == 0 ? "—" : string.Join("\n", outputs.Skip(Math.Max(0, outputs.Count - 6)));
        var vars = engine.Variables.Select(v => v.Key + " = " + engine.Show(v.Key, v.Value)).Concat(engine.TextValues.Select(v => v.Key + " = \"" + v.Value + "\"")).ToList();
        runVariables.Text = vars.Count == 0 ? "—" : string.Join("   ·   ", vars);
        inputRow.Visibility = ask ? ViewStates.Visible : ViewStates.Gone;
        if (ask) {
            var b = engine.Current;
            bool text = Engine.ReadsText(b), click = b.Kind == Shape.Window && b.ActionId == "click";
            string target = string.IsNullOrWhiteSpace(b.Rule) ? (text ? "metin" : "sayi") : b.Rule.Trim();
            inputPrompt.SetTextColor(Color.Rgb(83, 98, 113));
            inputPrompt.Text = b.Kind == Shape.Window ? (string.IsNullOrWhiteSpace(b.Settings) ? "Devam etmek için değer gir." : b.Settings)
                : engine.ReadsBoolean ? target + " için true ya da false gir" : text ? target + " için metin gir" : b.ActionId == "integer" ? target + " için tam sayı gir" : target + " için sayı gir";
            inputField.Visibility = click ? ViewStates.Gone : ViewStates.Visible;
            sendButton.Text = click ? "Devam et" : "Onayla";
            inputField.InputType = text || engine.ReadsBoolean ? InputTypes.ClassText | InputTypes.TextFlagNoSuggestions
                : b.ActionId == "integer" ? InputTypes.ClassNumber | InputTypes.NumberFlagSigned
                : InputTypes.ClassNumber | InputTypes.NumberFlagSigned | InputTypes.NumberFlagDecimal;
            if (!click) { inputField.RequestFocus(); ShowKeyboard(); }
        } else HideKeyboard();
        if (IsDelay) runStatus.Text += " · " + engine.Current.DelaySeconds + " sn bekleniyor";
        Schedule();
    }

    void ShowKeyboard() { inputField.Post(() => ((InputMethodManager)GetSystemService(InputMethodService)).ShowSoftInput(inputField, ShowFlags.Implicit)); }
    void HideKeyboard() {
        var im = (InputMethodManager)GetSystemService(InputMethodService);
        if (inputField != null) im.HideSoftInputFromWindow(inputField.WindowToken, HideSoftInputFlags.None);
    }
}
}
