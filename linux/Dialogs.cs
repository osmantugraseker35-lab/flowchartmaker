using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;

namespace Akis {
// The shape windows on Linux. They write the same Label, Rule, Settings and ActionId fields as the
// Windows editor and the Android app, so a chart moves between them unchanged.
static class Dialogs {
    static readonly IBrush Teal = new SolidColorBrush(Color.FromRgb(52, 78, 78)), Muted = new SolidColorBrush(Color.FromRgb(83, 98, 113)), Red = new SolidColorBrush(Color.FromRgb(198, 52, 52));
    public static readonly string[] Types = { "Sayı", "Metin", "Doğru / Yanlış" };

    // ---- builders -------------------------------------------------------------------------------
    public static TextBlock Caption(string s, bool strong = true) => new TextBlock {
        Text = s, TextWrapping = TextWrapping.Wrap, Foreground = strong ? Teal : Muted, FontSize = strong ? 13 : 12.5,
        FontWeight = strong ? FontWeight.SemiBold : FontWeight.Normal, Margin = new Thickness(0, strong ? 12 : 4, 0, 3) };
    public static TextBox Field(string value, string hint = "", bool multi = false) => new TextBox {
        Text = value ?? "", Watermark = hint, AcceptsReturn = multi, TextWrapping = multi ? TextWrapping.Wrap : TextWrapping.NoWrap,
        MinHeight = multi ? 64 : 0, MaxHeight = multi ? 170 : double.PositiveInfinity };
    public static ComboBox Choice(IList<string> items, int selected) => new ComboBox {
        ItemsSource = items.ToList(), SelectedIndex = Math.Max(0, Math.Min(selected, items.Count - 1)), HorizontalAlignment = HorizontalAlignment.Stretch };
    public static AutoCompleteBox Auto(IEnumerable<string> items, string text, string hint) => new AutoCompleteBox {
        ItemsSource = items.ToList(), Text = text ?? "", Watermark = hint, MinimumPrefixLength = 1, FilterMode = AutoCompleteFilterMode.StartsWith };
    public static Button Btn(string s, Action click, bool primary = false) {
        var b = new Button { Content = s, MinWidth = 90, HorizontalContentAlignment = HorizontalAlignment.Center };
        if (primary) b.Classes.Add("accent");
        b.Click += (_, _) => click();
        return b;
    }
    static Grid Row(params (Control c, double star)[] items) {
        var g = new Grid { ColumnSpacing = 8 };
        for (int i = 0; i < items.Length; i++) {
            g.ColumnDefinitions.Add(new ColumnDefinition(items[i].star > 0 ? new GridLength(items[i].star, GridUnitType.Star) : GridLength.Auto));
            Grid.SetColumn(items[i].c, i); g.Children.Add(items[i].c);
        }
        return g;
    }
    static string T(TextBox t) => t.Text ?? "";
    static string T(AutoCompleteBox t) => t.Text ?? "";
    static void Visible(bool v, params Control[] cs) { foreach (var c in cs) c.IsVisible = v; }

    public static Task Message(Window owner, string title, string text) {
        var w = new Window { Title = title, Width = 420, SizeToContent = SizeToContent.Height, CanResize = false, WindowStartupLocation = WindowStartupLocation.CenterOwner };
        var ok = Btn("Tamam", () => w.Close(), true); ok.HorizontalAlignment = HorizontalAlignment.Right; ok.IsDefault = true;
        w.Content = new StackPanel { Margin = new Thickness(20), Spacing = 16, Children = { new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap }, ok } };
        return w.ShowDialog(owner);
    }
    public static async Task<bool> Confirm(Window owner, string text) {
        bool yes = false;
        var w = new Window { Title = "flowchartmakerots", Width = 400, SizeToContent = SizeToContent.Height, CanResize = false, WindowStartupLocation = WindowStartupLocation.CenterOwner };
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right,
            Children = { Btn("Vazgeç", () => w.Close()), Btn("Evet", () => { yes = true; w.Close(); }, true) } };
        w.Content = new StackPanel { Margin = new Thickness(20), Spacing = 16, Children = { new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap }, row } };
        await w.ShowDialog(owner);
        return yes;
    }

    // A window with "Uygula" that closes only when apply works; a FormatException shows under the fields.
    static Task Show(Window owner, string title, StackPanel content, Func<bool> apply, Action delete) {
        var w = new Window { Title = title, Width = 480, SizeToContent = SizeToContent.Height, MaxHeight = 760, CanResize = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, ShowInTaskbar = false };
        var error = new TextBlock { Foreground = Red, TextWrapping = TextWrapping.Wrap, IsVisible = false, Margin = new Thickness(20, 0, 20, 6) };
        var okButton = Btn("Uygula", () => {
            try { if (apply()) w.Close(); }
            catch (FormatException ex) { error.Text = ex.Message; error.IsVisible = true; }
        }, true);
        okButton.IsDefault = false;
        var bar = new Grid { Margin = new Thickness(20, 6, 20, 16), ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto,Auto"), ColumnSpacing = 8 };
        if (delete != null) { var del = Btn("Sil", () => { w.Close(); delete(); }); del.Foreground = Red; bar.Children.Add(del); }
        var cancel = Btn("Vazgeç", () => w.Close()); cancel.IsCancel = true; Grid.SetColumn(cancel, 2); bar.Children.Add(cancel);
        Grid.SetColumn(okButton, 3); bar.Children.Add(okButton);
        content.Margin = new Thickness(20, 8, 20, 8);
        var dock = new DockPanel();
        var bottom = new StackPanel { Children = { error, bar } };
        DockPanel.SetDock(bottom, Dock.Bottom);
        dock.Children.Add(bottom);
        dock.Children.Add(new ScrollViewer { Content = content, MaxHeight = 640 });
        w.Content = dock;
        w.KeyDown += (_, e) => { if (e.Key == Key.Enter && e.KeyModifiers.HasFlag(KeyModifiers.Control)) { okButton.Command?.Execute(null); okButton.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent)); } };
        return w.ShowDialog(owner);
    }

    // The value after "=": a number or variable, a quoted text, true or false.
    public static string Value(string value, int kind, bool allowVariable) {
        if (kind == LessonExamples.TextValue) return LessonExamples.QuoteText(value);
        if (kind == LessonExamples.BooleanValue) {
            if (!LessonExamples.ReadFlag(value, out bool flag)) throw new FormatException("Doğru / Yanlış için true veya false yaz.");
            return flag ? "true" : "false";
        }
        value = (value ?? "").Trim();
        if (value.Length == 0) throw new FormatException("Bir sayı yaz" + (allowVariable ? " ya da bir değişken seç." : "."));
        if (Engine.ReadNumber(value, out _) || (allowVariable && System.Text.RegularExpressions.Regex.IsMatch(value, @"^[\p{L}_][\p{L}\p{Nd}_]*$"))) return value;
        throw new FormatException("“" + value + "” bir sayı değil. Metin yazacaksan türü Metin seç.");
    }

    // ---- shape window ---------------------------------------------------------------------------
    public static Task EditBox(Window owner, Chart chart, Box box, Action<Action> modify, Action delete) {
        var col = new StackPanel();
        col.Children.Add(Caption("Şekilde ne yazsın?"));
        var label = Field(box.Label, "", true);
        col.Children.Add(label);
        string oldRule = box.Rule ?? "";
        bool AutoLabel() => T(label).Trim() == oldRule.Trim() || T(label).Replace("\r", "").Replace("\n", " ").Trim() == Style.Bilingual(box.Kind).Replace("\n", " ");
        Func<bool> apply;
        switch (box.Kind) {
            case Shape.Start: apply = StartPart(col, box, label, modify); break;
            case Shape.Process: case Shape.Preparation: case Shape.Subprocess: case Shape.ManualWork: apply = ProcessPart(col, chart, box, label, AutoLabel, modify); break;
            case Shape.Decision: case Shape.Loop: apply = RulePart(col, box, label, AutoLabel, modify, Engine.RuleTitle(box.Kind), Engine.Help(box.Kind), false); break;
            case Shape.Display: apply = RulePart(col, box, label, AutoLabel, modify, "Ekranda ne gösterilsin?", "Değişkeni süslü parantezle yaz: Sonuç = {toplam}. Metin değişkeni de aynı biçimde gösterilir: Merhaba {ad}", true); break;
            case Shape.Data: case Shape.ManualInput: apply = InputPart(col, chart, box, label, AutoLabel, modify); break;
            case Shape.Delay: apply = DelayPart(col, box, label, modify); break;
            case Shape.Function: apply = FunctionPart(col, box, label, modify); break;
            case Shape.Window: apply = WindowPart(col, box, label, modify); break;
            default: apply = () => { modify(() => box.Label = T(label)); return true; }; break;
        }
        var breakpoint = new CheckBox { Content = "Çalıştırırken bu şekilde dur", IsChecked = box.Breakpoint, Margin = new Thickness(0, 10, 0, 0) };
        if (box.Kind != Shape.Note) col.Children.Add(breakpoint);
        return Show(owner, Engine.KindName(box.Kind), col, () => {
            if (!apply()) return false;
            bool bp = breakpoint.IsChecked == true;
            if (bp != box.Breakpoint) modify(() => box.Breakpoint = bp);
            return true;
        }, delete);
    }

    static Func<bool> StartPart(StackPanel col, Box box, TextBox label, Action<Action> modify) {
        col.Children.Add(Caption("Ne yapsın?"));
        var pick = Choice(new[] { "Başlangıç değişkenleri oluştur", "Sayıyı sıfırdan başlat", "Başlangıç mesajı göster" }, box.ActionId == "zero" ? 1 : box.ActionId == "message" ? 2 : 0);
        col.Children.Add(pick);
        var settingsTitle = Caption("Değişkenler (her satıra bir tane)");
        var settings = Field(string.Join("\n", Engine.SettingItems(box.Settings)), "ör. sayac=1\nad=\"Ada\"", true);
        var addTitle = Caption("Yeni değişken ekle");
        var name = Field("", "Değişken adı (ör. ad)");
        var type = Choice(Types, 0);
        var value = Field("", "İlk değer");
        var add = Btn("+ Ekle", () => { }); add.VerticalAlignment = VerticalAlignment.Bottom;
        var header = Row((Caption("Ad", false), 1), (Caption("Tür", false), 1.15), (Caption("İlk değer", false), 1), (new Control { Width = 90 }, 0));
        var row = Row((name, 1), (type, 1.15), (value, 1), (add, 0));
        var help = Caption("Metin için tırnak yazman gerekmez. Doğru / Yanlış için true ya da false yaz.", false);
        foreach (var c in new Control[] { settingsTitle, settings, addTitle, header, row, help }) col.Children.Add(c);
        void Hints() { int t = type.SelectedIndex; value.Watermark = t == LessonExamples.TextValue ? "ör. Ada Yılmaz" : t == LessonExamples.BooleanValue ? "true / false" : "ör. 0"; }
        type.SelectionChanged += (_, _) => Hints(); Hints();
        void Shown() => Visible(pick.SelectedIndex == 0, settingsTitle, settings, addTitle, header, row, help);
        pick.SelectionChanged += (_, _) => Shown(); Shown();
        string Joined() => string.Join("; ", Engine.SettingItems(T(settings)));
        bool Append() {
            settings.Text = string.Join("\n", Engine.SettingItems(LessonExamples.AddVariable(Joined(), T(name), T(value), type.SelectedIndex)));
            name.Text = ""; value.Text = ""; name.Focus();
            return true;
        }
        add.Click += (_, _) => { try { Append(); } catch (FormatException ex) { help.Text = ex.Message; help.Foreground = Red; } };
        foreach (var f in new[] { name, value }) f.KeyDown += (_, e) => { if (e.Key == Key.Enter) { try { Append(); } catch (FormatException ex) { help.Text = ex.Message; help.Foreground = Red; } e.Handled = true; } };
        return () => {
            if (pick.SelectedIndex == 0 && (T(name).Trim().Length > 0 || T(value).Trim().Length > 0)) Append();
            string action = new[] { "", "zero", "message" }[pick.SelectedIndex];
            string s = pick.SelectedIndex == 0 ? Joined() : "";
            foreach (var item in Engine.SettingItems(s)) { string n = item.Split('=', ':', '[')[0].Trim(); if (n.Length > 0) Engine.CheckName(n); }
            modify(() => { box.Label = T(label); box.ActionId = action; box.Settings = s; });
            return true;
        };
    }

    static Func<bool> ProcessPart(StackPanel col, Chart chart, Box box, TextBox label, Func<bool> autoLabel, Action<Action> modify) {
        col.Children.Add(Caption("İşlem (her satıra bir tane)"));
        var rule = Field(string.Join("\n", Engine.Statements(box.Rule)), "ör. sayi = 5 + 2", true);
        col.Children.Add(rule);
        col.Children.Add(Caption(Engine.Help(box.Kind), false));
        col.Children.Add(Caption("Kolay ekle"));
        var names = Engine.Sources(chart).Keys.OrderBy(n => n).ToList();
        var op = Choice(new[] { "Değer ata", "Toplama (+)", "Çıkarma (−)", "Çarpma (×)", "Bölme (÷)" }, 0);
        var type = Choice(Types, 0);
        col.Children.Add(Row((op, 1), (type, 1)));
        var target = Auto(names, "", "Sonuç hangi değişkene? (ör. ad)");
        var first = Auto(names, "", "Değer");
        var second = Auto(names, "", "İkinci sayı veya değişken");
        var add = Btn("+ İşleme ekle", () => { });
        col.Children.Add(Row((target, 1)));
        var valuesRow = Row((first, 1), (second, 1));
        valuesRow.Margin = new Thickness(0, 6, 0, 0);
        col.Children.Add(valuesRow);
        var preview = Caption("", false); preview.Foreground = new SolidColorBrush(Color.FromRgb(18, 107, 99)); preview.FontFamily = new FontFamily("monospace");
        col.Children.Add(Row((preview, 1), (add, 0)));
        string Statement() {
            string dest = T(target).Trim(); Engine.CheckName(dest);
            int o = op.SelectedIndex;
            if (o == 0) return dest + " = " + Value(T(first), type.SelectedIndex, true);
            string a = Value(T(first), LessonExamples.NumberValue, true), b = Value(T(second), LessonExamples.NumberValue, true);
            if (o == 4 && Engine.ReadNumber(b, out double n) && n == 0) throw new FormatException("Bölen sıfır olamaz.");
            return dest + " = " + a + " " + "+-*/"[o - 1] + " " + b;
        }
        void Sync() {
            bool assign = op.SelectedIndex == 0;
            type.IsEnabled = assign; second.IsVisible = !assign;
            int t = assign ? type.SelectedIndex : 0;
            first.Watermark = !assign ? "İlk sayı veya değişken" : t == 1 ? "Metin (tırnak gerekmez)" : t == 2 ? "true / false" : "Sayı veya değişken";
            try { preview.Text = T(target).Trim().Length == 0 ? "" : "→ " + Statement(); } catch (FormatException) { preview.Text = ""; }
        }
        op.SelectionChanged += (_, _) => Sync();
        type.SelectionChanged += (_, _) => { if (type.SelectedIndex == 2 && !Engine.ReadBoolean(T(first), out _)) first.Text = "true"; Sync(); };
        foreach (var f in new[] { target, first, second }) f.PropertyChanged += (_, e) => { if (e.Property == AutoCompleteBox.TextProperty) Sync(); };
        Sync();
        void Append() {
            string s = Statement(), now = T(rule).TrimEnd();
            rule.Text = now.Length == 0 ? s : now.TrimEnd(';') + "\n" + s;
            first.Text = ""; second.Text = ""; target.Text = "";
        }
        add.Click += (_, _) => { try { Append(); } catch (FormatException ex) { preview.Text = ex.Message; } };
        return () => {
            if (T(target).Trim().Length > 0) Append();
            string r = string.Join("; ", Engine.Statements(T(rule)));
            bool auto = autoLabel();
            modify(() => { box.Rule = r; box.Label = auto ? r : T(label); });
            return true;
        };
    }

    static Func<bool> RulePart(StackPanel col, Box box, TextBox label, Func<bool> autoLabel, Action<Action> modify, string title, string help, bool multi) {
        col.Children.Add(Caption(title));
        var rule = Field(box.Rule, "", multi);
        col.Children.Add(rule);
        col.Children.Add(Caption(help, false));
        return () => {
            string r = T(rule).Trim();
            bool auto = autoLabel();
            modify(() => { box.Rule = r; box.Label = auto && r.Length > 0 ? r : T(label); });
            return true;
        };
    }

    static Func<bool> InputPart(StackPanel col, Chart chart, Box box, TextBox label, Func<bool> autoLabel, Action<Action> modify) {
        var output = new CheckBox { Content = "Çıktı olarak kullan (girdi isteme, ekrana yaz)", IsChecked = box.Kind == Shape.Data && box.DataOutput, Margin = new Thickness(0, 8, 0, 0) };
        if (box.Kind == Shape.Data) col.Children.Add(output);
        var nameTitle = Caption("Girilen değer hangi değişkene kaydedilsin?");
        var name = Auto(Engine.Sources(chart).Keys.OrderBy(n => n), output.IsChecked == true ? "" : box.Rule, "ör. boy");
        var typeTitle = Caption("Giriş türü");
        var type = Choice(new[] { "Sayı", "Metin", "Tam sayı" }, box.ActionId == "text" ? 1 : box.ActionId == "integer" ? 2 : 0);
        var writeTitle = Caption("Yazılacak metin veya ifade");
        var write = Field(output.IsChecked == true ? box.Rule : "", "ör. Sonuç = {toplam}", true);
        foreach (var c in new Control[] { nameTitle, name, typeTitle, type, writeTitle, write }) col.Children.Add(c);
        void Sync() { bool w = output.IsChecked == true; Visible(!w, nameTitle, name, typeTitle, type); Visible(w, writeTitle, write); }
        output.IsCheckedChanged += (_, _) => { if (output.IsChecked == true && T(write).Trim() == "" && T(name).Trim() != "") write.Text = "{" + T(name).Trim() + "}"; Sync(); };
        Sync();
        return () => {
            if (output.IsChecked == true) {
                string r = T(write).Trim(); bool auto = autoLabel();
                modify(() => { box.DataOutput = true; box.Rule = r; box.ActionId = ""; box.Label = auto ? r : T(label); });
                return true;
            }
            string id = type.SelectedIndex == 1 ? "text" : type.SelectedIndex == 2 ? "integer" : "";
            string n = T(name).Trim(); if (n.Length == 0) n = id == "text" ? "metin" : "sayi";
            if (!Engine.ValidInputTarget(n)) throw new FormatException("Geçerli bir değişken adı yaz. Örnek: boy");
            bool a = autoLabel();
            modify(() => { box.DataOutput = false; box.Rule = n; box.ActionId = id; box.Label = a ? n : T(label); });
            return true;
        };
    }

    static Func<bool> DelayPart(StackPanel col, Box box, TextBox label, Action<Action> modify) {
        col.Children.Add(Caption("Kaç saniye beklesin?"));
        var seconds = Field(box.DelaySeconds.ToString(CultureInfo.GetCultureInfo("tr-TR")), "1");
        col.Children.Add(seconds);
        return () => {
            if (!decimal.TryParse(T(seconds).Trim().Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out decimal s) || s < 0 || s > 86400)
                throw new FormatException("0 ile 86.400 arasında bir saniye yaz.");
            modify(() => { box.DelaySeconds = s; box.Label = T(label); });
            return true;
        };
    }

    static Func<bool> FunctionPart(StackPanel col, Box box, TextBox label, Action<Action> modify) {
        int.TryParse(box.ActionId, out int idx);
        col.Children.Add(Caption("Ne yapsın?"));
        var pick = Choice(LessonExamples.Functions, idx);
        col.Children.Add(pick);
        col.Children.Add(Caption("Girdiler (birden fazla değer için ; kullan)"));
        var inputs = Field(string.IsNullOrWhiteSpace(box.Settings) ? LessonExamples.Arguments[Math.Max(0, Math.Min(idx, LessonExamples.Arguments.Length - 1))] : box.Settings);
        col.Children.Add(inputs);
        var formulaTitle = Caption("Formül: girdileri a, b, c… diye kullan (ör. a ^ 2 + b * 3)");
        var formula = Field(box.Custom, "a ^ 2 + b * 3", true);
        col.Children.Add(formulaTitle); col.Children.Add(formula);
        col.Children.Add(Caption("Sonucun kaydedileceği değişken"));
        var result = Field(string.IsNullOrWhiteSpace(box.Rule) ? "sonuc" : box.Rule);
        col.Children.Add(result);
        int shown = idx;
        void Sync() => Visible(pick.SelectedIndex == LessonExamples.OwnFormula, formulaTitle, formula);
        pick.SelectionChanged += (_, _) => {
            int now = pick.SelectedIndex;
            if (T(inputs).Trim().Length == 0 || (shown >= 0 && shown < LessonExamples.Arguments.Length && T(inputs).Trim() == LessonExamples.Arguments[shown]))
                inputs.Text = now < LessonExamples.Arguments.Length ? LessonExamples.Arguments[now] : "";
            shown = now; Sync();
        };
        Sync();
        return () => {
            string key = T(result).Trim(); Engine.CheckName(key);
            int p = pick.SelectedIndex;
            modify(() => { box.ActionId = p.ToString(); box.Settings = T(inputs).Trim(); box.Rule = key; box.Custom = p == LessonExamples.OwnFormula ? T(formula).Trim() : ""; box.Label = T(label); });
            return true;
        };
    }

    static Func<bool> WindowPart(StackPanel col, Box box, TextBox label, Action<Action> modify) {
        col.Children.Add(Caption("Ne yapsın?"));
        var pick = Choice(new[] { "Sayı al ve düğmeyle devam et", "Metin al ve düğmeyle devam et", "Düğmeye basılınca bir değer ata" }, box.ActionId == "text" ? 1 : box.ActionId == "click" ? 2 : 0);
        col.Children.Add(pick);
        col.Children.Add(Caption("Pencere mesajı"));
        var message = Field(box.Settings, "Devam etmek için değer gir.", true);
        col.Children.Add(message);
        col.Children.Add(Caption("Değerin kaydedileceği değişken"));
        var variable = Field(string.IsNullOrWhiteSpace(box.Rule) ? "sonuc" : box.Rule);
        col.Children.Add(variable);
        return () => {
            string v = T(variable).Trim();
            if (!Engine.ValidInputTarget(v)) throw new FormatException("Geçerli bir değişken adı yaz. Örnek: sonuc");
            string action = new[] { "", "text", "click" }[pick.SelectedIndex];
            modify(() => { box.ActionId = action; box.Settings = T(message).Trim(); box.Rule = v; box.Label = T(label); });
            return true;
        };
    }

    public static Task EditEdge(Window owner, Chart chart, Edge edge, Action<Action> modify, Action delete) {
        var col = new StackPanel();
        var from = chart.ById(edge.From);
        col.Children.Add(Caption("Ok etiketi"));
        var label = Field(edge.Label, from != null && Engine.IsBranch(from.Kind) ? "Evet ya da Hayır" : "");
        col.Children.Add(label);
        if (from != null && Engine.IsBranch(from.Kind)) {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Margin = new Thickness(0, 8, 0, 0),
                Children = { Btn("Evet", () => label.Text = "Evet"), Btn("Hayır", () => label.Text = "Hayır") } };
            col.Children.Add(row);
            col.Children.Add(Caption("Karardan çıkan oklardan birine Evet, diğerine Hayır yaz.", false));
        }
        var ortho = new CheckBox { Content = "Dik açılı çiz", IsChecked = edge.Ortho, Margin = new Thickness(0, 8, 0, 0) };
        col.Children.Add(ortho);
        return Show(owner, "Ok", col, () => { bool o = ortho.IsChecked == true; modify(() => { edge.Label = T(label).Trim(); edge.Ortho = o; }); return true; }, delete);
    }
}
}
