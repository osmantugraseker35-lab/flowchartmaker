using System;
using System.IO;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace Akis;

// Drives the Linux editor without a screen (Avalonia.Headless): editing, Start variables, dragging, linking, running, export.
static class T {
    static int fails;
    static void Check(bool ok, string what) { Console.WriteLine((ok ? "PASS " : "FAIL ") + what); if (!ok) fails++; }
    static readonly string Out = Path.Combine(Path.GetTempPath(), "flowchartmakerots-ui-check");
    static ClassicDesktopStyleApplicationLifetime life;
    static void Pump(int n = 6) { for (int i = 0; i < n; i++) { Dispatcher.UIThread.RunJobs(); AvaloniaHeadlessPlatform.ForceRenderTimerTick(); } }
    static void Shot(Window w, string name) { Pump(); var f = w.CaptureRenderedFrame(); f?.Save(Path.Combine(Out, name)); Check(f != null, "screenshot " + name); }
    static Window Top() => life.Windows.Last();
    static T2 Find<T2>(Window w, Func<T2, bool> p) where T2 : class => w.GetVisualDescendants().OfType<T2>().FirstOrDefault(p);
    static void Click(Window w, string text) { var b = Find<Button>(w, x => (x.Content as string) == text); Check(b != null, "button " + text); b?.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Pump(); }

    [STAThread]
    static int Main() {
        Directory.CreateDirectory(Out);
        life = new ClassicDesktopStyleApplicationLifetime { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        AppBuilder.Configure<Application>().UseSkia().UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false })
            .WithInterFont().AfterSetup(b => { b.Instance.Styles.Add(new FluentTheme()); b.Instance.RequestedThemeVariant = Avalonia.Styling.ThemeVariant.Light; })
            .SetupWithLifetime(life);

        LangAva.Init(); Lang.Set(false);
        var main = new MainWindow(); main.Show(); Pump();
        Shot(main, "1-main.png");
        var board = main.Board;
        Check(board.Doc.Boxes.Count == 6, "example chart loaded");

        // edit the input shape: name a, value 5
        var input = board.Doc.Boxes.First(b => b.Kind == Shape.Data);
        board.Sel.Clear(); board.Sel.Add(input);
        _ = main.Edit(); Pump();
        var dlg = Top(); Check(dlg != main, "edit dialog opened");
        Shot(dlg, "2-edit-input.png");
        var value = Find<TextBox>(dlg, t => t.Name == "inputValue");
        Check(value != null, "value field present");
        var name = Find<AutoCompleteBox>(dlg, _ => true);
        name.Text = "a"; value.Text = "5"; Pump();
        Shot(dlg, "3-edit-input-filled.png");
        Click(dlg, "Uygula");
        Check(input.Rule == "a" && input.Settings == "5" && input.ActionId == "auto", "input saved name=a value=5 (" + input.Rule + "," + input.Settings + "," + input.ActionId + ")");
        board.History(true);
        Check(board.Doc.Boxes.First(b => b.Kind == Shape.Data).Rule == "sayi", "undo restores");
        board.History(false);
        Check(board.Doc.Boxes.First(b => b.Kind == Shape.Data).Settings == "5", "redo reapplies");

        // add a process shape via the palette path and edit it
        board.Reset(Chart.Example()); Pump();
        int before = board.Doc.Boxes.Count;
        var p = board.Add(Shape.Process); Pump();
        Check(board.Doc.Boxes.Count == before + 1, "shape added");
        _ = main.Edit(); Pump();
        dlg = Top(); Shot(dlg, "4-edit-process.png");
        Click(dlg, "Uygula");
        Check(p.Rule == "sayi = 5 + 2", "process rule kept: " + p.Rule);

        // Start shape: add variables via + Ekle
        var start = board.Doc.Boxes.First(b => b.Kind == Shape.Start);
        board.Sel.Clear(); board.Sel.Add(start); _ = main.Edit(); Pump();
        dlg = Top(); Shot(dlg, "5-edit-start.png");
        var tbs = dlg.GetVisualDescendants().OfType<TextBox>().Where(t => t.PlaceholderText != null).ToList();
        tbs.First(t => t.PlaceholderText == "Ör. a").Text = "x"; tbs.First(t => t.PlaceholderText == "Ör. 5 ya da asd").Text = "asd"; Pump();
        Click(dlg, "+ Ekle");
        tbs.First(t => t.PlaceholderText == "Ör. a").Text = "y"; tbs.First(t => t.PlaceholderText == "Ör. 5 ya da asd").Text = "3,5"; Pump();
        Click(dlg, "Uygula");
        Check(start.Settings == "x=\"asd\"; y=3,5", "start variables: " + start.Settings);

        // drag a shape with the mouse
        board.Reset(Chart.Example()); Pump();
        var first = board.Doc.Boxes[0];
        var origin = board.TranslatePoint(new Point(0, 0), main).Value;
        double zoomBefore = board.Zoom;
        Point screen(Box b) => new Point(origin.X + 0, origin.Y + 0) + ScreenOf(board, b);
        var at = screen(first); float x0 = first.X;
        main.MouseDown(at, MouseButton.Left); main.MouseMove(at + new Point(40, 0)); main.MouseMove(at + new Point(80, 0)); main.MouseUp(at + new Point(80, 0), MouseButton.Left); Pump();
        Check(Math.Abs(first.X - x0) > 20, "drag moved shape " + x0 + " -> " + first.X);

        // link mode: connect two shapes
        board.Reset(new Chart()); Pump();
        var a = board.Add(Shape.Decision); var c = board.Add(Shape.Display); Pump();
        c.X = a.X + 300; board.UpdateState(); Pump();
        board.LinkMode(true);
        main.MouseDown(screen(a), MouseButton.Left); main.MouseUp(screen(a), MouseButton.Left);
        main.MouseDown(screen(c), MouseButton.Left); main.MouseUp(screen(c), MouseButton.Left); Pump();
        Check(board.Doc.Edges.Count == 1 && board.Doc.Edges[0].Label == "Evet", "link made with Evet label");
        Shot(main, "6-link.png");

        // run the example: input 7 -> Tek
        var runner = new RunWindow(Chart.Example(), false, false); runner.Show(); Pump();
        for (int i = 0; i < 3; i++) Click(runner, "Sonraki adım");
        var field = Find<TextBox>(runner, t => t.Name == "runInput");
        Check(field != null, "runner asks input"); field.Text = "7"; Click(runner, "Onayla");
        for (int i = 0; i < 6; i++) { var s = Find<Button>(runner, x => (x.Content as string) == "Sonraki adım"); if (s != null && s.IsEnabled) { s.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Pump(); } }
        var texts = runner.GetVisualDescendants().OfType<TextBlock>().Select(t => t.Text).ToList();
        Check(texts.Contains("Tek"), "output Tek");
        Check(texts.Any(t => t != null && t.StartsWith("Tamamlandı")), "run finished");
        Shot(runner, "7-run.png");
        runner.Close();

        // preset input: value 5 runs without asking
        var chart = new Chart(); var s0 = chart.Add(Shape.Start, 0, 0); var i0 = chart.Add(Shape.ManualInput, 0, 100); var d0 = chart.Add(Shape.Display, 0, 200); var e0 = chart.Add(Shape.End, 0, 300);
        i0.Rule = "a"; i0.Settings = "5"; d0.Rule = "{a * 2}"; chart.Link(s0, i0, ""); chart.Link(i0, d0, ""); chart.Link(d0, e0, "");
        runner = new RunWindow(chart, false, false); runner.Show(); Pump();
        for (int i = 0; i < 6; i++) { var s = Find<Button>(runner, x => (x.Content as string) == "Sonraki adım"); if (s != null && s.IsEnabled) { s.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Pump(); } }
        texts = runner.GetVisualDescendants().OfType<TextBlock>().Select(t => t.Text).ToList();
        Check(texts.Contains("10"), "preset value used: a*2=10");
        runner.Close();

        // PNG export and file round trip
        board.Reset(Chart.Example());
        using (var m = new MemoryStream()) { board.ExportPng(m); Check(m.Length > 1000, "png export " + m.Length + " bytes"); File.WriteAllBytes(Path.Combine(Out, "8-export.png"), m.ToArray()); }
        string tmp = Path.Combine(Out, "t.akis"); board.Doc.Save(tmp); Check(Formats.Load(tmp).Boxes.Count == 6, "akis round trip");
        foreach (var ext in new[] { "json", "drawio", "fprg" }) { string f = Path.Combine(Out, "t." + ext); Formats.Save(board.Doc, f); Check(Formats.Load(f).Boxes.Count >= 5, ext + " round trip"); }

        // English interface, then back to Turkish
        board.Reset(Chart.Example()); Pump();
        Lang.Set(true); Pump();
        var shown = main.GetVisualDescendants().OfType<TextBlock>().Select(t => t.Text).ToList();
        Check(shown.Contains("Shapes") && shown.Contains("Connect") && shown.Contains("Save") && !shown.Contains("Şekiller"), "editor in English");
        Check(main.Title.Contains("Untitled chart"), "title in English: " + main.Title);
        Check(board.Doc.Boxes.Any(x => x.Label == "Is the number even?") && board.Doc.Boxes.Any(x => x.Label == "Start") && board.Doc.Edges.Any(x => x.Label == "Yes") && board.Doc.Boxes.Any(x => x.Rule == "Odd"), "chart texts in English");
        Shot(main, "9-english.png");
        var data = board.Doc.Boxes.First(b => b.Kind == Shape.Data);
        board.Sel.Clear(); board.Sel.Add(data); _ = main.Edit(); Pump();
        dlg = Top(); var dtexts = dlg.GetVisualDescendants().OfType<TextBlock>().Select(t => t.Text).ToList();
        Check(dlg.Title == "Input / Output" && dtexts.Contains("Variable name") && dtexts.Contains("Apply"), "edit dialog in English: " + dlg.Title);
        Shot(dlg, "10-english-edit.png");
        Click(dlg, "Vazgeç"); // the button keeps its Turkish content; only the text shown is English
        runner = new RunWindow(Chart.Example(), false, false); runner.Show(); Pump();
        var rtexts = runner.GetVisualDescendants().OfType<TextBlock>().Select(t => t.Text).ToList();
        Check(rtexts.Contains("Next step") && rtexts.Contains("RUN LOG") && rtexts.Contains("Start"), "runner in English, example in English");
        Shot(runner, "11-english-run.png");
        runner.Close();
        Lang.Set(false); Pump();
        shown = main.GetVisualDescendants().OfType<TextBlock>().Select(t => t.Text).ToList();
        Check(shown.Contains("Şekiller") && shown.Contains("Okla bağla") && !shown.Contains("Shapes"), "back to Turkish");
        Check(board.Doc.Boxes.Any(x => x.Label == "Sayı çift mi?") && board.Doc.Edges.Any(x => x.Label == "Hayır") && board.Doc.Boxes.Any(x => x.Rule == "Tek") && !board.Doc.Boxes.Any(x => x.Label == "Start"), "chart texts back in Turkish");
        Check(Lang.Translate("Tanımsız değişken: x") == "Undefined variable: x" && Lang.Translate("3 sorun bulundu") == "3 problems found", "translated messages");

        // dark theme: switched from the top bar, also while a chart runs; kept for the next start; the PNG stays white
        Ui.StartTheme(); if (ThemeColors.Dark) ThemeColors.Toggle();
        main.Width = 1280; board.Reset(Chart.Example()); Pump(); board.Fit();
        Shot(main, "theme-light.png");
        var lightPng = new MemoryStream(); board.ExportPng(lightPng);
        Click(main, "Koyu tema");
        Check(ThemeColors.Dark && Application.Current.RequestedThemeVariant == Avalonia.Styling.ThemeVariant.Dark, "dark theme on");
        ThemeColors.Load(false); Check(ThemeColors.Dark, "choice kept, over the system setting");
        Shot(main, "theme-dark.png");
        var darkPng = new MemoryStream(); board.ExportPng(darkPng);
        Check(lightPng.ToArray().SequenceEqual(darkPng.ToArray()), "exported PNG is the same in both themes");
        board.Sel.Clear(); board.Sel.Add(board.Doc.Boxes.First(b => b.Kind == Shape.Data)); board.UpdateState();
        _ = main.Edit(); Pump(); dlg = Top(); Shot(dlg, "theme-dark-edit.png"); Click(dlg, "Vazgeç");
        runner = new RunWindow(Chart.Example(), false, false); runner.Show(); Pump();
        for (int i = 0; i < 3; i++) Click(runner, "Sonraki adım");
        Shot(runner, "theme-dark-run.png");
        Click(runner, "Açık tema"); Check(!ThemeColors.Dark, "switched while running");
        Shot(runner, "theme-light-run.png");
        Click(runner, "Koyu tema"); Check(ThemeColors.Dark, "and back");
        runner.Close(); Pump();
        Shot(main, "theme-dark-after-run.png");
        ThemeColors.Toggle(); Pump();

        // phone (Android): the same editor on one screen; dialogs and the runner are layers over it
        var shell = new Grid(); Dlg.Layer = shell; var ed = new Editor(); shell.Children.Add(ed);
        var phone = new Window { Width = 800, Height = 400, Content = shell }; phone.Show(); Pump();
        Shot(phone, "12-phone.png");
        Click(phone, "Adım adım");
        Check(shell.Children.Count == 2 && life.Windows.Last() == phone, "phone: runner is a layer, no new window");
        for (int i = 0; i < 3; i++) Click(phone, "Sonraki adım");
        var pf = Find<TextBox>(phone, t => t.Name == "runInput"); Check(pf != null, "phone: runner asks input");
        pf.Text = "7"; Click(phone, "Onayla");
        for (int i = 0; i < 6; i++) { var st = Find<Button>(phone, x => (x.Content as string) == "Sonraki adım"); if (st != null && st.IsEnabled) { st.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Pump(); } }
        Check(phone.GetVisualDescendants().OfType<TextBlock>().Any(t => t.Text == "Tek"), "phone: output Tek");
        Shot(phone, "13-phone-run.png");
        Click(phone, "Düzenleyiciye dön");
        Check(shell.Children.Count == 1, "phone: runner closed");
        var pin = ed.Board.Doc.Boxes.First(b => b.Kind == Shape.Data); ed.Board.Sel.Clear(); ed.Board.Sel.Add(pin);
        _ = ed.Edit(); Pump();
        Check(shell.Children.Count == 2 && life.Windows.Last() == phone, "phone: edit dialog is a layer");
        Shot(phone, "14-phone-edit.png");
        var pv = Find<TextBox>(phone, t => t.Name == "inputValue"); var pn = Find<AutoCompleteBox>(phone, _ => true);
        pn.Text = "b"; pv.Text = "asd"; Pump(); Click(phone, "Uygula");
        Check(shell.Children.Count == 1 && pin.Rule == "b" && pin.Settings == "asd", "phone: dialog applied and closed (" + pin.Rule + "," + pin.Settings + ")");
        _ = ed.Edit(); Pump(); Check(Dlg.CloseTop() && shell.Children.Count == 1 && pin.Settings == "asd", "phone: back button closes the dialog");
        ed.Board.Sel.Clear(); ed.Board.Add(Shape.Start); Pump(); _ = ed.Edit(); Pump();
        var addName = Find<TextBox>(phone, t => t.PlaceholderText == "Ör. a"); var addValue = Find<TextBox>(phone, t => t.PlaceholderText == "Ör. 5 ya da asd");
        Check(addName != null && addValue != null, "phone: Start + Ekle fields");
        if (addName != null) { addName.Text = "x"; addValue.Text = "9"; Click(phone, "+ Ekle"); Click(phone, "Uygula"); }
        Check(ed.Board.Selected?.Settings?.Contains("x=9") == true, "phone: Start variable added (" + ed.Board.Selected?.Settings + ")");
        Dlg.Layer = null; phone.Close(); Pump();

        Console.WriteLine(fails == 0 ? "ALL PASS" : fails + " FAILED");
        return fails;
    }
    static Point ScreenOf(BoardView board, Box b) {
        var f = typeof(BoardView).GetField("ox", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var g = typeof(BoardView).GetField("oy", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        return new Point(b.X * board.Zoom + (double)f.GetValue(board), b.Y * board.Zoom + (double)g.GetValue(board));
    }
}
