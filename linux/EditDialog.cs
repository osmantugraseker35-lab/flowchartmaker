using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace Akis;

// The shape and arrow editor of the Linux version: the same choices as the Windows dialog, laid out in a stacking panel.
static class EditDialog {
    const string Identifier = @"[\p{L}_][\p{L}\p{Nd}_]*";
    const string Operand = @"(?:" + Identifier + @"|[+-]?(?:\d+(?:[.,]\d+)?|[.,]\d+))";
    static readonly Regex SimpleRule = new(@"^\s*(?<dest>" + Identifier + @")\s*=\s*(?<a>" + Operand + @")\s*(?:(?<op>[+*/-])\s*(?<b>" + Operand + @"))?\s*$");
    static readonly Regex NamePattern = new("^" + Identifier + "$");

    static AutoCompleteBox Names(IEnumerable<string> names, string text) =>
        new() { ItemsSource = names.OrderBy(n => n).ToList(), Text = text ?? "", FilterMode = AutoCompleteFilterMode.StartsWith, MinimumPrefixLength = 0, FontSize = 14 };
    static ComboBox Pick(IEnumerable<string> items, int index) {
        var c = new ComboBox { ItemsSource = items.ToList(), HorizontalAlignment = HorizontalAlignment.Stretch, FontSize = 14 };
        c.SelectedIndex = Math.Max(0, index); return c;
    }
    static bool Checked(CheckBox c) => c.IsChecked == true;

    public static async Task Edit(object owner, BoardView board) {
        Box b = board.Selected; Edge edge = board.Wire;
        if (b == null && edge == null) return;
        if (b == null) { await EditEdge(owner, board, edge); return; }
        if (b.Kind == Shape.Start || b.Kind == Shape.Function || b.Kind == Shape.Window) { await EditSpecial(owner, board, b); return; }

        bool delay = b.Kind == Shape.Delay;
        bool varName = b.Kind == Shape.Data || b.Kind == Shape.ManualInput;
        bool presets = !delay && !varName && Engine.HasRule(b.Kind);
        bool assignment = presets && !Engine.IsBranch(b.Kind) && b.Kind != Shape.Display;
        bool customAction = !presets && !delay && !varName;
        string old = b.Label ?? "";

        var body = new StackPanel();
        var ok = Ui.Btn("Uygula", null, Ui.Mint, Ui.Dark); var cancel = Ui.Btn("Vazgeç", null);
        ok.IsDefault = true; cancel.IsCancel = true;
        var label = Ui.Field(old, true, 52);
        body.Children.Add(Ui.Caption("Kutuda ne yazsın?")); body.Children.Add(label);
        var formula = Ui.Field(b.Rule ?? "", true, 64);
        string generated = "", action = b.ActionId ?? "", inputValue = b.Settings ?? "";
        var seconds = new NumericUpDown { Minimum = 0, Maximum = 86400, Increment = 0.1m, FormatString = "0.###", Value = delay ? b.DelaySeconds : 1, FontSize = 14, HorizontalAlignment = HorizontalAlignment.Left, Width = 180 };
        var outputMode = new CheckBox { Content = "Çıktı olarak kullan", IsChecked = varName && b.DataOutput };
        bool autoLabel = Ui.Same(old) == Ui.Same(Style.Bilingual(b.Kind)) || old == b.Rule;
        bool updating = false;
        label.TextChanged += (_, _) => { if (!updating) autoLabel = false; };
        void SetLabel(string text) { if (autoLabel && label.Text != text) { updating = true; label.Text = text; updating = false; } }

        if (assignment) {
            var match = SimpleRule.Match(b.Rule ?? "");
            var sources = Engine.Sources(board.Doc, b);
            var mode = Pick(new[] { "Değer ata", "Toplama (+)", "Çıkarma (−)", "Çarpma (×)", "Bölme (÷)", "İkiye katla", "Karesini al", "Sıfırla" }, 0);
            string op = match.Groups["op"].Value;
            mode.SelectedIndex = op.Length == 0 ? 0 : 1 + "+-*/".IndexOf(op);
            var first = Names(sources.Keys, match.Success ? match.Groups["a"].Value : "0");
            var second = Names(sources.Keys, op.Length > 0 ? match.Groups["b"].Value : "2");
            var target = Names(Engine.Sources(board.Doc).Keys, match.Success ? match.Groups["dest"].Value : "sayi");
            var firstTitle = Ui.Caption("İlk sayı veya değişken"); var secondTitle = Ui.Caption("İkinci sayı veya değişken");
            var help = Ui.Caption("", 12, false); var preview = new TextBlock { FontSize = 16, FontWeight = FontWeight.Bold, TextWrapping = TextWrapping.Wrap };
            var previewBox = new Border { Background = new SolidColorBrush(Color.FromRgb(235, 247, 244)), Padding = new Thickness(9, 8), Margin = new Thickness(0, 8, 0, 0), Child = preview };
            var advanced = new CheckBox { Content = "Kendim yazacağım", IsChecked = !match.Success && !string.IsNullOrWhiteSpace(b.Rule) };
            var hint = Ui.Caption(Engine.Help(b.Kind), 12, false);
            var modeTitle = Ui.Caption("Ne yapsın?");
            var simple = new StackPanel { Children = { mode, firstTitle, first, secondTitle, second, Ui.Caption("Sonuç hangi değişkene yazılsın?"), target, help, previewBox } };
            var manual = new StackPanel { Children = { formula, hint } };
            body.Children.Add(modeTitle); body.Children.Add(simple); body.Children.Add(manual); body.Children.Add(advanced);
            string lastRule = b.Rule ?? "";
            void Sync() {
                bool own = Checked(advanced); int index = mode.SelectedIndex; bool binary = index >= 1 && index <= 4;
                simple.IsVisible = !own; manual.IsVisible = own;
                modeTitle.Text = own ? "İşlem kuralı" : "Ne yapsın?";
                first.IsVisible = firstTitle.IsVisible = index != 7;
                firstTitle.Text = binary ? "İlk sayı veya değişken" : "Atanacak değer veya değişken";
                secondTitle.IsVisible = second.IsVisible = binary;
                string dest = (target.Text ?? "").Trim(), a = (first.Text ?? "").Trim(), c = (second.Text ?? "").Trim(), error = "";
                bool Valid(string s) => NamePattern.IsMatch(s) || Engine.ReadNumber(s, out _);
                if (!NamePattern.IsMatch(dest)) error = "Geçerli bir değişken adı yaz. Örnek: alan";
                else if (index != 7 && !Valid(a) && !(index == 0 && Regex.IsMatch(a, "^(\"[^\"]*\"|'[^']*')$"))) error = "Bir sayı veya değişken seç." + (index == 0 ? " Metni tırnak içine al." : "");
                else if (binary && !Valid(c)) error = "İkinci sayıyı veya değişkeni seç.";
                else if (index == 4 && Engine.ReadNumber(c, out double n) && n == 0) error = "Bölen sıfır olamaz.";
                var operands = (binary ? new[] { a, c } : index == 7 ? Array.Empty<string>() : new[] { a })
                    .Where(v => NamePattern.IsMatch(v) && !Engine.Constant(v)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
                string missing = operands.FirstOrDefault(v => !sources.ContainsKey(v));
                help.Foreground = missing == null ? Ui.MutedBrush : Ui.ErrorBrush;
                help.Text = missing != null ? "“" + missing + "” için başka bir şekilde tanım bulunamadı." :
                    operands.Length == 0 ? "Listeden seç veya yeni bir değişken adı yaz." : string.Join("    •    ", operands.Select(v => v + " → " + sources[v]));
                if (error == "" && missing != null) error = "Böyle bir değişken yok: " + missing;
                string expr = index switch { 0 => a, 5 => a + " * 2", 6 => a + " * " + a, 7 => "0", _ => a + " " + "+-*/"[index - 1] + " " + c };
                ok.IsEnabled = own || error == "";
                preview.Foreground = error == "" ? Ui.InkBrush : Ui.ErrorBrush;
                string rule = own ? (formula.Text ?? "").Trim() : dest + " = " + expr;
                preview.Text = error == "" ? rule : error;
                if (!ok.IsEnabled) return;
                lastRule = rule; generated = rule; SetLabel(rule);
            }
            bool hasDraft = Checked(advanced);
            advanced.IsCheckedChanged += (_, _) => { if (Checked(advanced) && !hasDraft) formula.Text = lastRule; hasDraft = true; Sync(); };
            first.TextChanged += (_, _) => Sync(); second.TextChanged += (_, _) => Sync(); target.TextChanged += (_, _) => Sync(); formula.TextChanged += (_, _) => Sync();
            mode.SelectionChanged += (_, _) => Sync();
            Sync();
        } else if (presets) {
            bool matched = Engine.MatchPreset(b.Kind, b.Rule ?? "", b.Label ?? "", out int picked, out double number, out string variableName);
            if (matched && (number < -1000000d || number > 1000000d || Math.Round(number, 3) != number)) matched = false;
            var list = Engine.Presets(b.Kind);
            var variable = Ui.Field(matched ? variableName : Engine.GuessVariable(b.Kind, b.Rule ?? ""));
            var valueCap = Ui.Caption("Hangi sayı veya değişken? (ör. 5 ya da sayi)");
            var presetBox = Pick(list.Select(p => p.Name), matched ? picked : 0);
            var amount = new NumericUpDown { Minimum = -1000000, Maximum = 1000000, FormatString = "0.###", FontSize = 15, Width = 180, HorizontalAlignment = HorizontalAlignment.Left,
                Value = matched ? (decimal)Math.Max(-1000000d, Math.Min(1000000d, number)) : (decimal)list[0].Default };
            var amountCap = Ui.Caption("Kaç?", 14, true, Ui.InkBrush);
            var big = new TextBlock { FontSize = 15, FontWeight = FontWeight.Bold, Foreground = Ui.InkBrush, TextWrapping = TextWrapping.Wrap };
            var small = new TextBlock { FontSize = 12, Foreground = Ui.MutedBrush, TextWrapping = TextWrapping.Wrap };
            var preview = new Border { Background = new SolidColorBrush(Color.FromRgb(240, 246, 244)), Padding = new Thickness(12, 8), Margin = new Thickness(0, 10, 0, 0), Child = new StackPanel { Children = { big, small } } };
            var advanced = new CheckBox { Content = "Kendim yazacağım", IsChecked = !matched && !string.IsNullOrWhiteSpace(b.Rule) };
            var hint = Ui.Caption("", 12, false);
            body.Children.Add(valueCap); body.Children.Add(variable);
            body.Children.Add(Ui.Caption("Ne yapsın?", 14, true, Ui.InkBrush)); body.Children.Add(presetBox);
            body.Children.Add(amountCap); body.Children.Add(amount); body.Children.Add(preview); body.Children.Add(formula); body.Children.Add(advanced); body.Children.Add(hint);
            string customDraft = formula.Text; bool updatingFormula = false;
            void Sync() {
                var p = list[presetBox.SelectedIndex < 0 ? 0 : presetBox.SelectedIndex];
                bool adv = Checked(advanced); double value = (double)(amount.Value ?? 0);
                presetBox.IsEnabled = !adv; variable.IsEnabled = !adv;
                amount.IsVisible = amountCap.IsVisible = !adv && p.UsesNumber;
                valueCap.IsVisible = variable.IsVisible = !adv;
                ok.IsEnabled = adv || !(p.UsesNumber && value == 0 && (p.Format.Contains("/ {n}") || p.Format.Contains("% {n}")));
                generated = adv ? (formula.Text ?? "").Trim() : Engine.Generate(p, variable.Text ?? "", value, label.Text ?? "");
                if (!adv) { updatingFormula = true; formula.Text = generated; updatingFormula = false; }
                formula.IsVisible = adv; preview.IsVisible = !adv; hint.IsVisible = adv;
                big.Text = adv ? "Kendi kuralın" : Engine.Sentence(p, value);
                small.Text = !ok.IsEnabled ? "Bölen sıfır olamaz. Başka bir sayı seç." : adv ? "" : Engine.Preview(b.Kind, generated, 7d);
                hint.Text = adv ? Engine.Help(b.Kind) : "";
            }
            label.TextChanged += (_, _) => Sync(); presetBox.SelectionChanged += (_, _) => Sync(); variable.TextChanged += (_, _) => Sync();
            amount.ValueChanged += (_, _) => Sync();
            advanced.IsCheckedChanged += (_, _) => { if (Checked(advanced)) { updatingFormula = true; formula.Text = customDraft; updatingFormula = false; } else customDraft = formula.Text; Sync(); };
            formula.TextChanged += (_, _) => { if (!updatingFormula && Checked(advanced)) customDraft = formula.Text; Sync(); };
            Sync();
        } else if (delay) {
            body.Children.Add(Ui.Caption("Bekleme süresi (saniye)", 14, true, Ui.InkBrush)); body.Children.Add(seconds);
            body.Children.Add(Ui.Caption("Örneğin 0,5 saniye yarım saniye bekletir.", 13, false));
        } else if (varName) {
            // the value: a number or text written here is stored when the run reaches the shape; left empty, the run asks for it
            if (b.Kind == Shape.Data) body.Children.Add(outputMode); else outputMode.IsChecked = false;
            var cap = Ui.Caption("Değişken adı");
            var variable = Names(Engine.Sources(board.Doc).Keys, Checked(outputMode) ? "" : b.Rule);
            var hint = Ui.Caption("", 13, false);
            var valueTitle = Ui.Caption("Değer (sayı ya da metin, boş bırakırsan çalışırken sorulur)");
            var value = Ui.Field(b.DataOutput ? "" : b.Settings);
            value.Name = "inputValue";
            body.Children.Add(cap); body.Children.Add(variable); body.Children.Add(formula); body.Children.Add(hint); body.Children.Add(valueTitle); body.Children.Add(value);
            string outputDraft = Checked(outputMode) ? formula.Text : null;
            void Sync() {
                bool writing = Checked(outputMode);
                cap.Text = writing ? "Yazılacak metin veya ifade" : "Değişken adı";
                variable.IsVisible = value.IsVisible = valueTitle.IsVisible = !writing; formula.IsVisible = writing;
                string name = (variable.Text ?? "").Trim(); if (name == "") name = "sayi";
                action = writing ? (b.DataOutput ? b.ActionId : "") : "auto";
                inputValue = writing ? "" : (value.Text ?? "").Trim();
                if (!writing) formula.Text = (variable.Text ?? "").Trim();
                ok.IsEnabled = writing || Engine.ValidInputTarget(name);
                hint.Foreground = ok.IsEnabled ? Ui.MutedBrush : Ui.ErrorBrush;
                hint.Text = writing ? Engine.Help(Shape.Display) : !ok.IsEnabled ? (name.Length > 0 && char.IsDigit(name[0]) ? "Ad harfle başlamalı. Örnek: a" + name : "Geçerli bir değişken adı yaz. Örnek: boy") :
                    inputValue.Length > 0 ? "“" + name + "” değişkenine “" + inputValue + "” yazılacak." : "Girdi “" + name + "” değişkenine kaydedilecek. Listeden seç veya yeni bir ad yaz.";
                if (ok.IsEnabled) SetLabel(writing ? b.Label : name);
            }
            outputMode.IsCheckedChanged += (_, _) => {
                if (Checked(outputMode)) formula.Text = outputDraft ?? "{" + ((variable.Text ?? "").Trim() == "" ? "sayi" : variable.Text.Trim()) + "}";
                else outputDraft = formula.Text;
                Sync();
            };
            variable.TextChanged += (_, _) => Sync(); value.TextChanged += (_, _) => Sync();
            Sync();
        }

        bool customActionVisible() => action == "customMessage" || action == "customLog" || action == "customRule";
        if (!presets && !varName) {
            string[] names, ids;
            if (delay) { names = new[] { "Özel süre bekle", "1 saniye bekle", "3 saniye bekle", "5 saniye bekle" }; ids = new[] { "", "1", "3", "5" }; }
            else if (b.Kind == Shape.Database) { names = new[] { "Sonraki adıma geç", "Sayıyı bu çalıştırmada sakla", "Saklanan sayıyı geri al" }; ids = new[] { "", "store", "read" }; }
            else if (b.Kind == Shape.End) { names = new[] { "Akışı bitir", "Bitiş mesajı göster" }; ids = new[] { "", "message" }; }
            else { names = new[] { "Sonraki adıma geç", "Şeklin metnini ekranda göster", "Metni çalışma günlüğüne yaz" }; ids = new[] { "", "message", "log" }; }
            if (customAction) { names = names.Concat(new[] { "Kendi mesajımı ekranda göster", "Kendi notumu günlüğe yaz", "Kendi işlemimi yazacağım" }).ToArray(); ids = ids.Concat(new[] { "customMessage", "customLog", "customRule" }).ToArray(); }
            var choices = Pick(names, Array.IndexOf(ids, delay ? Engine.Number(seconds.Value ?? 0) : action));
            body.Children.Add(Ui.Caption("Ne yapsın?", 14, true, Ui.InkBrush)); body.Children.Add(choices);
            var customLabel = Ui.Caption("Gösterilecek metin");
            if (customAction) { body.Children.Add(customLabel); body.Children.Add(formula); }
            bool changing = false;
            void ShowCustom() {
                if (!customAction) return;
                bool shown = customActionVisible();
                formula.IsVisible = customLabel.IsVisible = shown;
                customLabel.Text = action == "customRule" ? "İşlem (ör. sayi += 5; sonuc = sayi * 2)" : action == "customLog" ? "Günlüğe yazılacak metin" : "Ekranda gösterilecek metin";
            }
            choices.SelectionChanged += (_, _) => {
                if (choices.SelectedIndex < 0) return;
                changing = true; string id = ids[choices.SelectedIndex];
                if (delay && id != "") seconds.Value = decimal.Parse(id);
                else if (!delay) action = id;
                changing = false; ShowCustom();
            };
            seconds.ValueChanged += (_, _) => { if (!changing && delay) choices.SelectedIndex = Math.Max(0, Array.IndexOf(ids, Engine.Number(seconds.Value ?? 0))); };
            ShowCustom();
        }
        // "Kendim yazacağım" on a wait or input shape: statements it runs before its own work
        bool ownable = delay || varName;
        var own = Ui.Field(b.Custom, true, 96);
        var ownCheck = new CheckBox { Content = "Kendim yazacağım", IsChecked = !string.IsNullOrWhiteSpace(b.Custom) };
        if (ownable) {
            var ownCap = Ui.Caption("Önce çalışacak işlemler (ör. sayac += 1; toplam = 0)");
            body.Children.Add(ownCheck); body.Children.Add(ownCap); body.Children.Add(own);
            void Place() { own.IsVisible = ownCap.IsVisible = Checked(ownCheck); }
            ownCheck.IsCheckedChanged += (_, _) => Place(); Place();
        }

        bool accepted = false;
        var w = Ui.Dialog(Style.Names[(int)b.Kind], body, new StackPanel { Children = { cancel, ok } });
        ok.Click += (_, _) => { accepted = true; w.Close(); }; cancel.Click += (_, _) => w.Close();
        w.Opened += (_, _) => { if (Dlg.Phone) return; label.Focus(); label.SelectAll(); }; // a phone's keyboard would cover the dialog
        await w.ShowDialog(owner);
        if (!accepted) return;

        string text = label.Text ?? "";
        string newRule = presets ? generated : (formula.Text ?? "").Trim();
        if (presets && Ui.Same(text) == Ui.Same(old) && (old == Style.Bilingual(b.Kind) || old == b.Rule)) text = newRule;
        if (Ui.Same(text) == Ui.Same(old)) text = old;
        if (Ui.Same(newRule) == Ui.Same((b.Rule ?? "").Trim())) newRule = b.Rule ?? "";
        decimal secs = seconds.Value ?? 0;
        string custom = ownable && Checked(ownCheck) ? (own.Text ?? "").Trim() : "";
        if (Ui.Same(custom) == Ui.Same((b.Custom ?? "").Trim())) custom = b.Custom ?? "";
        bool rule = delay || varName || presets;
        board.Modify(() => {
            b.ActionId = action; b.Label = text;
            if (delay) b.DelaySeconds = secs; else if (rule || customAction) b.Rule = newRule;
            if (varName) { b.DataOutput = Checked(outputMode); b.Settings = inputValue; }
            if (ownable) b.Custom = custom;
        });
    }

    static async Task EditEdge(object owner, BoardView board, Edge edge) {
        var label = Ui.Field(edge.Label);
        var ok = Ui.Btn("Uygula", null, Ui.Mint, Ui.Dark); var cancel = Ui.Btn("Vazgeç", null);
        ok.IsDefault = true; cancel.IsCancel = true;
        var body = new StackPanel { Children = { Ui.Caption("Ok etiketi (karar oklarında Evet ya da Hayır)"), label } };
        bool accepted = false;
        var w = Ui.Dialog("Ok etiketi", body, new StackPanel { Children = { cancel, ok } }, 420);
        ok.Click += (_, _) => { accepted = true; w.Close(); }; cancel.Click += (_, _) => w.Close();
        w.Opened += (_, _) => { if (Dlg.Phone) return; label.Focus(); label.SelectAll(); }; // a phone's keyboard would cover the dialog
        await w.ShowDialog(owner);
        if (accepted) { string text = label.Text ?? ""; board.Modify(() => edge.Label = text); }
    }

    // Start, Function and Window shapes: the same fields as the Windows dialog.
    static async Task EditSpecial(object owner, BoardView board, Box box) {
        bool function = box.Kind == Shape.Function, window = box.Kind == Shape.Window;
        var body = new StackPanel();
        var label = Ui.Field(box.Label, true, 52);
        body.Children.Add(Ui.Caption("Şekilde ne yazsın?")); body.Children.Add(label);
        string[] items = function ? LessonExamples.Functions : window ? new[] { "Sayı al ve düğmeyle devam et", "Metin al ve düğmeyle devam et", "Düğmeye basılınca bir değer ata" } : new[] { "Başlangıç değişkenleri oluştur", "Sayıyı sıfırdan başlat", "Başlangıç mesajı göster" };
        int idx = 0;
        if (function) int.TryParse(box.ActionId, out idx); else if (window) idx = box.ActionId == "text" ? 1 : box.ActionId == "click" ? 2 : 0; else idx = box.ActionId == "zero" ? 1 : box.ActionId == "message" ? 2 : 0;
        var pick = Pick(items, Math.Max(0, Math.Min(idx, items.Length - 1)));
        body.Children.Add(Ui.Caption("Ne yapsın?")); body.Children.Add(pick);
        var settings = Ui.Field(box.Settings);
        body.Children.Add(Ui.Caption(function ? "Girdiler (birden fazla değer için ; kullan)" : window ? "Pencere mesajı" : "Değişkenler (ör. sayac=1; toplam=0; ad=\"Ada\")"));
        body.Children.Add(settings);
        TextBox variable = null;
        if (function || window) {
            variable = Ui.Field(string.IsNullOrWhiteSpace(box.Rule) ? "sonuc" : box.Rule);
            body.Children.Add(Ui.Caption(function ? "Sonucun kaydedileceği değişken" : "Değerin kaydedileceği değişken")); body.Children.Add(variable);
        }
        if (function) {
            if (string.IsNullOrWhiteSpace(settings.Text)) settings.Text = LessonExamples.Arguments[pick.SelectedIndex];
            int shown = pick.SelectedIndex;
            pick.SelectionChanged += (_, _) => {
                if (pick.SelectedIndex < 0) return;
                if (string.IsNullOrWhiteSpace(settings.Text) || (shown >= 0 && shown < LessonExamples.Arguments.Length && settings.Text.Trim() == LessonExamples.Arguments[shown])) settings.Text = LessonExamples.Arguments[pick.SelectedIndex];
                shown = pick.SelectedIndex;
            };
        }
        string picture = box.Picture ?? "";
        if (window) {
            var add = Ui.Btn(picture.Length > 0 ? "Görseli değiştir" : "Görsel seç…", null);
            var remove = Ui.Btn("Görseli kaldır", () => picture = "");
            add.Click += async (_, _) => {
                var files = await Ui.Storage(owner).OpenFilePickerAsync(new Avalonia.Platform.Storage.FilePickerOpenOptions {
                    Title = "Görsel seç", FileTypeFilter = new[] { new Avalonia.Platform.Storage.FilePickerFileType("PNG ve JPEG") { Patterns = new[] { "*.png", "*.jpg", "*.jpeg" } } } });
                if (files.Count == 0) return;
                try {
                    await using var s = await files[0].OpenReadAsync();
                    using var mem = new System.IO.MemoryStream(); await s.CopyToAsync(mem);
                    if (mem.Length > 1000000) throw new FormatException("Görsel en fazla 1 MB olabilir.");
                    mem.Position = 0; using (new Avalonia.Media.Imaging.Bitmap(mem)) { }
                    picture = Convert.ToBase64String(mem.ToArray()); add.Content = "Görseli değiştir";
                } catch (Exception ex) { await Ui.Message(owner, ex.Message, "Görsel açılamadı"); }
            };
            body.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 10, 0, 0), Children = { add, remove } });
        }
        Func<object, Task<bool>> addPending = _ => Task.FromResult(true);
        if (box.Kind == Shape.Start) addPending = VariableEntry(body, pick, settings);
        var own = Ui.Field(box.Custom, true, 96);
        var ownLabel = Ui.Caption(function ? "Formül: girdileri a, b, c… diye kullan (ör. a ^ 2 + b * 3)" : "Önce çalışacak işlemler (ör. sayac += 1; toplam = 0)");
        var ownCheck = function ? null : new CheckBox { Content = "Kendim yazacağım", IsChecked = !string.IsNullOrWhiteSpace(box.Custom), Margin = new Thickness(0, 8, 0, 0) };
        if (ownCheck != null) body.Children.Add(ownCheck);
        body.Children.Add(ownLabel); body.Children.Add(own);
        bool OwnShown() => function ? pick.SelectedIndex == LessonExamples.OwnFormula : Checked(ownCheck);
        void Layout() { own.IsVisible = ownLabel.IsVisible = OwnShown(); }
        if (function) pick.SelectionChanged += (_, _) => Layout(); else ownCheck.IsCheckedChanged += (_, _) => Layout();
        Layout();

        var ok = Ui.Btn("Uygula", null, Ui.Mint, Ui.Dark); var cancel = Ui.Btn("Vazgeç", null);
        ok.IsDefault = true; cancel.IsCancel = true;
        bool accepted = false;
        var w = Ui.Dialog(Engine.KindName(box.Kind), body, new StackPanel { Children = { cancel, ok } }, 510);
        ok.Click += async (_, _) => { if (!await addPending(w)) return; accepted = true; w.Close(); };
        cancel.Click += (_, _) => w.Close();
        await w.ShowDialog(owner);
        if (!accepted) return;
        int index = Math.Max(0, pick.SelectedIndex);
        string act = function ? index.ToString() : window ? new[] { "", "text", "click" }[index] : new[] { "", "zero", "message" }[index];
        string custom = OwnShown() ? (own.Text ?? "").Trim() : "";
        string text = label.Text ?? "", set = (settings.Text ?? "").Trim(), rule = variable?.Text?.Trim();
        board.Modify(() => {
            box.Label = text; box.ActionId = act;
            box.Settings = index == 0 || function || window ? set : "";
            if (rule != null) box.Rule = rule;
            box.Picture = picture; box.Custom = custom;
        });
    }

    // Start's "+ Ekle": a name and a value; 5 or 3,5 is a number, anything else (asd) is text.
    static Func<object, Task<bool>> VariableEntry(StackPanel body, ComboBox pick, TextBox settings) {
        var name = new TextBox { PlaceholderText = "Ör. a", FontSize = 14, Width = 140 };
        var value = new TextBox { PlaceholderText = "Ör. 5 ya da asd", FontSize = 14, Width = 210, Margin = new Thickness(8, 0) };
        var add = Ui.Btn("+ Ekle", null);
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,Auto,Auto"), RowDefinitions = new RowDefinitions("Auto,Auto") };
        var nameCap = Ui.Caption("Değişken adı"); var valueCap = Ui.Caption("Değeri (sayı ya da metin)"); valueCap.Margin = new Thickness(8, 6, 0, 3);
        Grid.SetColumn(valueCap, 1); Grid.SetRow(name, 1); Grid.SetRow(value, 1); Grid.SetColumn(value, 1); Grid.SetRow(add, 1); Grid.SetColumn(add, 2);
        grid.Children.Add(nameCap); grid.Children.Add(valueCap); grid.Children.Add(name); grid.Children.Add(value); grid.Children.Add(add);
        body.Children.Add(grid);
        void ShowEntry() { settings.IsEnabled = name.IsEnabled = value.IsEnabled = add.IsEnabled = pick.SelectedIndex == 0; }
        pick.SelectionChanged += (_, _) => ShowEntry(); ShowEntry();
        object shownIn = null;
        async Task<bool> Append(object w) {
            try {
                string v = (value.Text ?? "").Trim(); if (Engine.IsQuoted(v)) v = v.Substring(1, v.Length - 2);
                settings.Text = LessonExamples.AddVariable(settings.Text ?? "", name.Text ?? "", v, v.Length > 0 && !Engine.ReadNumber(v, out _));
                name.Text = ""; value.Text = ""; name.Focus(); return true;
            } catch (FormatException ex) { if (w != null) await Ui.Message(w, ex.Message, "Değişken eklenemedi"); return false; }
        }
        add.Click += async (_, _) => await Append(shownIn ?? add);
        return async w => { shownIn = w; return pick.SelectedIndex != 0 || (string.IsNullOrEmpty(name.Text) && string.IsNullOrEmpty(value.Text)) || await Append(w); };
    }
}
