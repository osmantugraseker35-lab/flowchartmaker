using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Android.App;
using Android.Content;
using Android.Graphics;
using Android.Text;
using Android.Views;
using Android.Widget;

namespace Akis {
// The "Ne yapsın?" windows of the shapes, on the phone. They write the same Label, Rule, Settings and ActionId
// fields as the Windows editor, so a chart moves between the two without change.
static class Dialogs {
    static readonly Regex Name = new Regex(@"^[\p{L}_][\p{L}\p{Nd}_]*$");

    // ---- small builders ---------------------------------------------------------------------------
    public static int Dp(Context c, float v) => (int)(v * c.Resources.DisplayMetrics.Density + .5f);
    public static TextView Caption(Context c, string s, bool strong = true) {
        var t = new TextView(c) { Text = s };
        t.SetTextColor(strong ? Color.Rgb(52, 78, 78) : Color.Rgb(83, 98, 113));
        t.SetTextSize(Android.Util.ComplexUnitType.Sp, strong ? 14 : 13);
        if (strong) t.SetTypeface(null, TypefaceStyle.Bold);
        t.SetPadding(0, Dp(c, 10), 0, Dp(c, 2));
        return t;
    }
    public static EditText Field(Context c, string value, string hint = "", bool multi = false) {
        var e = new EditText(c) { Text = value ?? "", Hint = hint };
        e.SetTextSize(Android.Util.ComplexUnitType.Sp, 16);
        if (multi) { e.InputType = InputTypes.ClassText | InputTypes.TextFlagMultiLine | InputTypes.TextFlagNoSuggestions; e.SetMinLines(2); e.SetMaxLines(8); e.Gravity = GravityFlags.Top | GravityFlags.Start; }
        else { e.InputType = InputTypes.ClassText | InputTypes.TextFlagNoSuggestions; e.SetSingleLine(true); e.ImeOptions = Android.Views.InputMethods.ImeAction.Next; }
        return e;
    }
    public static Spinner Choice(Context c, IList<string> items, int selected) {
        var s = new Spinner(c);
        var adapter = new ArrayAdapter<string>(c, Android.Resource.Layout.SimpleSpinnerItem, items.ToList());
        adapter.SetDropDownViewResource(Android.Resource.Layout.SimpleSpinnerDropDownItem);
        s.Adapter = adapter;
        s.SetSelection(Math.Max(0, Math.Min(selected, items.Count - 1)));
        return s;
    }
    public static Button Btn(Context c, string s, Action click) {
        var b = new Button(c) { Text = s };
        b.SetAllCaps(false);
        b.Click += (_, _) => click();
        return b;
    }
    static LinearLayout Row(Context c, params (View view, float weight)[] items) {
        var row = new LinearLayout(c) { Orientation = Orientation.Horizontal };
        foreach (var (view, weight) in items)
            row.AddView(view, new LinearLayout.LayoutParams(weight > 0 ? 0 : ViewGroup.LayoutParams.WrapContent, ViewGroup.LayoutParams.WrapContent, weight));
        return row;
    }
    static LinearLayout Column(Context c) {
        var col = new LinearLayout(c) { Orientation = Orientation.Vertical };
        col.SetPadding(Dp(c, 20), Dp(c, 6), Dp(c, 20), Dp(c, 6));
        return col;
    }
    public static void Message(Context c, string title, string text) {
        new AlertDialog.Builder(c).SetTitle(title).SetMessage(text).SetPositiveButton("Tamam", (s, e) => { }).Show();
    }
    static void Toast(Context c, string s) => Android.Widget.Toast.MakeText(c, s, ToastLength.Long).Show();

    // Shows the window; "Uygula" closes it only when apply returns true.
    static void Show(Context c, string title, View content, Func<bool> apply, Action delete = null) {
        var scroll = new ScrollView(c);
        scroll.AddView(content);
        var b = new AlertDialog.Builder(c).SetTitle(title).SetView(scroll)
            .SetPositiveButton("Uygula", (EventHandler<DialogClickEventArgs>)null)
            .SetNegativeButton("Vazgeç", (s, e) => { });
        if (delete != null) b.SetNeutralButton("Sil", (s, e) => delete());
        var d = b.Create();
        d.ShowEvent += (_, _) => d.GetButton((int)DialogButtonType.Positive).Click += (_, _) => {
            try { if (apply()) d.Dismiss(); }
            catch (FormatException ex) { Toast(c, ex.Message); }
        };
        d.Window?.SetSoftInputMode(SoftInput.AdjustResize | SoftInput.StateAlwaysHidden); // the keyboard opens when a field is touched
        d.Show();
    }

    // ---- the value row shared by Başlangıç and İşlem: name, type, value -------------------------
    public static readonly string[] Types = { "Sayı", "Metin", "Doğru / Yanlış" };

    // The value as the engine reads it after "=": a number or variable, a text in quotes, true or false.
    public static string Value(string value, int kind, bool allowVariable) {
        if (kind == LessonExamples.TextValue) return LessonExamples.QuoteText(value);
        if (kind == LessonExamples.BooleanValue) {
            if (!LessonExamples.ReadFlag(value, out bool flag)) throw new FormatException("Doğru / Yanlış için true veya false yaz.");
            return flag ? "true" : "false";
        }
        value = value.Trim();
        if (value.Length == 0) throw new FormatException("Bir sayı yaz" + (allowVariable ? " ya da bir değişken seç." : "."));
        if (Engine.ReadNumber(value, out _) || (allowVariable && Name.IsMatch(value))) return value;
        throw new FormatException("“" + value + "” bir sayı değil. Metin yazacaksan türü Metin seç.");
    }

    // ---- shape window ---------------------------------------------------------------------------
    public static void EditBox(Context c, Chart chart, Box box, Action<Action> modify, Action delete) {
        var col = Column(c);
        string title = Engine.KindName(box.Kind);
        col.AddView(Caption(c, "Şekilde ne yazsın?"));
        var label = Field(c, box.Label, "", true);
        col.AddView(label);
        string oldRule = box.Rule ?? "";
        bool AutoLabel() => label.Text.Trim() == oldRule.Trim() || label.Text.Replace("\n", " ").Trim() == Style.Bilingual(box.Kind).Replace("\n", " ");
        Func<bool> apply;
        switch (box.Kind) {
            case Shape.Start: apply = StartPart(c, col, box, label, modify); break;
            case Shape.Process: case Shape.Preparation: case Shape.Subprocess: case Shape.ManualWork:
                apply = ProcessPart(c, col, chart, box, label, AutoLabel, modify); break;
            case Shape.Decision: case Shape.Loop:
                apply = RulePart(c, col, box, label, AutoLabel, modify, Engine.RuleTitle(box.Kind), Engine.Help(box.Kind), false); break;
            case Shape.Display:
                apply = RulePart(c, col, box, label, AutoLabel, modify, "Ekranda ne gösterilsin?", "Değişkeni süslü parantezle yaz: Sonuç = {toplam}. Metin değişkeni de aynı biçimde gösterilir: Merhaba {ad}", true); break;
            case Shape.Data: case Shape.ManualInput: apply = InputPart(c, col, chart, box, label, AutoLabel, modify); break;
            case Shape.Delay: apply = DelayPart(c, col, box, label, modify); break;
            case Shape.Function: apply = FunctionPart(c, col, box, label, modify); break;
            case Shape.Window: apply = WindowPart(c, col, box, label, modify); break;
            default: apply = () => { modify(() => box.Label = label.Text); return true; }; break;
        }
        var breakpoint = new CheckBox(c) { Text = "Çalıştırırken bu şekilde dur", Checked = box.Breakpoint };
        if (box.Kind != Shape.Note) col.AddView(breakpoint);
        Show(c, title, col, () => {
            if (!apply()) return false;
            if (breakpoint.Checked != box.Breakpoint) modify(() => box.Breakpoint = breakpoint.Checked);
            return true;
        }, delete);
    }

    static Func<bool> StartPart(Context c, LinearLayout col, Box box, EditText label, Action<Action> modify) {
        string[] options = { "Başlangıç değişkenleri oluştur", "Sayıyı sıfırdan başlat", "Başlangıç mesajı göster" };
        int idx = box.ActionId == "zero" ? 1 : box.ActionId == "message" ? 2 : 0;
        col.AddView(Caption(c, "Ne yapsın?"));
        var pick = Choice(c, options, idx);
        col.AddView(pick);
        var settingsTitle = Caption(c, "Değişkenler");
        col.AddView(settingsTitle);
        var settings = Field(c, string.Join(";\n", Engine.SettingItems(box.Settings)), "ör. sayac=1; ad=\"Ada\"", true);
        col.AddView(settings);
        var addTitle = Caption(c, "Yeni değişken ekle");
        col.AddView(addTitle);
        var name = Field(c, "", "Değişken adı (ör. ad)");
        var type = Choice(c, Types, 0);
        var value = Field(c, "", "İlk değer");
        var add = Btn(c, "+ Değişkeni ekle", () => { });
        var addRow = Row(c, (Caption(c, "Tür", false), 0), (type, 1));
        col.AddView(name); col.AddView(addRow); col.AddView(value); col.AddView(add);
        var help = Caption(c, "Metin için tırnak yazman gerekmez. Doğru / Yanlış için true ya da false yaz.", false);
        col.AddView(help);
        void Hints() {
            int t = type.SelectedItemPosition;
            value.Hint = t == LessonExamples.TextValue ? "İlk değer (ör. Ada Yılmaz)" : t == LessonExamples.BooleanValue ? "true / false" : "İlk değer (ör. 0)";
            value.InputType = t == LessonExamples.NumberValue ? InputTypes.ClassNumber | InputTypes.NumberFlagDecimal | InputTypes.NumberFlagSigned : InputTypes.ClassText | InputTypes.TextFlagNoSuggestions;
        }
        type.ItemSelected += (_, _) => Hints(); Hints();
        name.EditorAction += (_, e) => { if (e.ActionId == Android.Views.InputMethods.ImeAction.Next) { value.RequestFocus(); e.Handled = true; } else e.Handled = false; };
        value.ImeOptions = Android.Views.InputMethods.ImeAction.Done;
        value.EditorAction += (_, e) => { if (e.ActionId == Android.Views.InputMethods.ImeAction.Done) { Append(); e.Handled = true; } else e.Handled = false; };
        void Shown() {
            var vis = pick.SelectedItemPosition == 0 ? ViewStates.Visible : ViewStates.Gone;
            foreach (var v in new View[] { settingsTitle, settings, addTitle, name, addRow, value, add, help }) v.Visibility = vis;
        }
        pick.ItemSelected += (_, _) => Shown(); Shown();
        bool Append() {
            try {
                settings.Text = string.Join(";\n", Engine.SettingItems(LessonExamples.AddVariable(string.Join("; ", Engine.SettingItems(settings.Text)), name.Text, value.Text, type.SelectedItemPosition)));
                name.Text = ""; value.Text = ""; name.RequestFocus();
                return true;
            } catch (FormatException ex) { Toast(c, ex.Message); return false; }
        }
        add.Click += (_, _) => Append();
        return () => {
            if (pick.SelectedItemPosition == 0 && (name.Text.Trim().Length > 0 || value.Text.Trim().Length > 0) && !Append()) return false;
            string action = new[] { "", "zero", "message" }[pick.SelectedItemPosition];
            string s = pick.SelectedItemPosition == 0 ? string.Join("; ", Engine.SettingItems(settings.Text)) : "";
            foreach (var item in Engine.SettingItems(s)) { // a mistake shows now, not when the chart runs
                string n = item.Split('=', ':', '[')[0].Trim();
                if (n.Length > 0) Engine.CheckName(n);
            }
            modify(() => { box.Label = label.Text; box.ActionId = action; box.Settings = s; });
            return true;
        };
    }

    // İşlem: the rule, and a helper that writes "ad = değer" (or a sum, product...) for you.
    static Func<bool> ProcessPart(Context c, LinearLayout col, Chart chart, Box box, EditText label, Func<bool> autoLabel, Action<Action> modify) {
        col.AddView(Caption(c, "İşlem"));
        var rule = Field(c, string.Join(";\n", Engine.Statements(box.Rule)), "ör. sayi = 5 + 2", true);
        col.AddView(rule);
        col.AddView(Caption(c, Engine.Help(box.Kind), false));
        col.AddView(Caption(c, "Kolay ekle"));
        string[] ops = { "Değer ata", "Toplama (+)", "Çıkarma (−)", "Çarpma (×)", "Bölme (÷)" };
        var op = Choice(c, ops, 0);
        var type = Choice(c, Types, 0);
        col.AddView(Row(c, (op, 1), (type, 1)));
        var target = new AutoCompleteTextView(c) { Hint = "Sonuç hangi değişkene? (ör. ad)", Threshold = 1 };
        target.InputType = InputTypes.ClassText | InputTypes.TextFlagNoSuggestions;
        var names = Engine.Sources(chart).Keys.OrderBy(n => n).ToList();
        target.Adapter = new ArrayAdapter<string>(c, Android.Resource.Layout.SimpleDropDownItem1Line, names);
        var first = new AutoCompleteTextView(c) { Hint = "Değer", Threshold = 1 };
        first.Adapter = new ArrayAdapter<string>(c, Android.Resource.Layout.SimpleDropDownItem1Line, names);
        var second = new AutoCompleteTextView(c) { Hint = "İkinci sayı veya değişken", Threshold = 1 };
        second.Adapter = new ArrayAdapter<string>(c, Android.Resource.Layout.SimpleDropDownItem1Line, names);
        foreach (var f in new[] { target, first, second }) { f.SetSingleLine(true); f.ImeOptions = Android.Views.InputMethods.ImeAction.Next; f.InputType = InputTypes.ClassText | InputTypes.TextFlagNoSuggestions; }
        col.AddView(target); col.AddView(first); col.AddView(second);
        void NextTo(EditText from, Func<View> to) => from.EditorAction += (_, e) => {
            var next = to();
            if (e.ActionId == Android.Views.InputMethods.ImeAction.Next && next != null && next.Visibility == ViewStates.Visible) { next.RequestFocus(); e.Handled = true; }
            else e.Handled = false;
        };
        NextTo(target, () => first); NextTo(first, () => second);
        var preview = Caption(c, "", false);
        preview.SetTextColor(Color.Rgb(18, 107, 99));
        col.AddView(preview);
        var add = Btn(c, "+ İşleme ekle", () => { });
        col.AddView(add);
        string Statement() {
            string dest = target.Text.Trim();
            Engine.CheckName(dest);
            int o = op.SelectedItemPosition;
            if (o == 0) return dest + " = " + Value(first.Text, type.SelectedItemPosition, true);
            string a = Value(first.Text, LessonExamples.NumberValue, true), b = Value(second.Text, LessonExamples.NumberValue, true);
            if (o == 4 && Engine.ReadNumber(b, out double n) && n == 0) throw new FormatException("Bölen sıfır olamaz.");
            return dest + " = " + a + " " + "+-*/"[o - 1] + " " + b;
        }
        void Sync() {
            bool assign = op.SelectedItemPosition == 0;
            type.Visibility = assign ? ViewStates.Visible : ViewStates.Invisible;
            second.Visibility = assign ? ViewStates.Gone : ViewStates.Visible;
            int t = assign ? type.SelectedItemPosition : 0;
            first.Hint = !assign ? "İlk sayı veya değişken" : t == 1 ? "Metin (tırnak gerekmez)" : t == 2 ? "true / false" : "Sayı veya değişken";
            try { preview.Text = target.Text.Trim().Length == 0 ? "" : "→ " + Statement(); } catch (FormatException) { preview.Text = ""; }
        }
        op.ItemSelected += (_, _) => Sync(); type.ItemSelected += (_, _) => {
            if (type.SelectedItemPosition == 2 && !Engine.ReadBoolean(first.Text, out _)) first.Text = "true";
            Sync();
        };
        foreach (var f in new[] { target, first, second }) f.TextChanged += (_, _) => Sync();
        Sync();
        bool Append() {
            try {
                string s = Statement(), now = rule.Text.TrimEnd();
                rule.Text = now.Length == 0 ? s : now.TrimEnd(';') + ";\n" + s;
                first.Text = ""; second.Text = ""; target.Text = "";
                return true;
            } catch (FormatException ex) { Toast(c, ex.Message); return false; }
        }
        add.Click += (_, _) => Append();
        return () => {
            if (target.Text.Trim().Length > 0 && !Append()) return false;
            string r = string.Join("; ", Engine.Statements(rule.Text));
            bool auto = autoLabel();
            modify(() => { box.Rule = r; box.Label = auto ? r : label.Text; });
            return true;
        };
    }

    static Func<bool> RulePart(Context c, LinearLayout col, Box box, EditText label, Func<bool> autoLabel, Action<Action> modify, string title, string help, bool multi) {
        col.AddView(Caption(c, title));
        var rule = Field(c, box.Rule, "", multi);
        col.AddView(rule);
        col.AddView(Caption(c, help, false));
        return () => {
            string r = rule.Text.Trim();
            bool auto = autoLabel();
            modify(() => { box.Rule = r; box.Label = auto && r.Length > 0 ? r : label.Text; });
            return true;
        };
    }

    static Func<bool> InputPart(Context c, LinearLayout col, Chart chart, Box box, EditText label, Func<bool> autoLabel, Action<Action> modify) {
        var output = new CheckBox(c) { Text = "Çıktı olarak kullan (girdi isteme, ekrana yaz)", Checked = box.Kind == Shape.Data && box.DataOutput };
        if (box.Kind == Shape.Data) col.AddView(output);
        var nameTitle = Caption(c, "Girilen değer hangi değişkene kaydedilsin?");
        col.AddView(nameTitle);
        var name = new AutoCompleteTextView(c) { Text = output.Checked ? "" : box.Rule ?? "", Hint = "ör. boy", Threshold = 1 };
        name.InputType = InputTypes.ClassText | InputTypes.TextFlagNoSuggestions; name.SetSingleLine(true);
        name.Adapter = new ArrayAdapter<string>(c, Android.Resource.Layout.SimpleDropDownItem1Line, Engine.Sources(chart).Keys.OrderBy(n => n).ToList());
        col.AddView(name);
        var typeTitle = Caption(c, "Giriş türü");
        col.AddView(typeTitle);
        var type = Choice(c, new[] { "Sayı", "Metin", "Tam sayı" }, box.ActionId == "text" ? 1 : box.ActionId == "integer" ? 2 : 0);
        col.AddView(type);
        var writeTitle = Caption(c, "Yazılacak metin veya ifade");
        var write = Field(c, output.Checked ? box.Rule : "", "ör. Sonuç = {toplam}", true);
        col.AddView(writeTitle); col.AddView(write);
        void Sync() {
            bool w = output.Checked;
            foreach (var v in new View[] { nameTitle, name, typeTitle, type }) v.Visibility = w ? ViewStates.Gone : ViewStates.Visible;
            writeTitle.Visibility = write.Visibility = w ? ViewStates.Visible : ViewStates.Gone;
        }
        output.CheckedChange += (_, _) => { if (output.Checked && write.Text.Trim() == "" && name.Text.Trim() != "") write.Text = "{" + name.Text.Trim() + "}"; Sync(); };
        Sync();
        return () => {
            if (output.Checked) {
                string r = write.Text.Trim();
                modify(() => { box.DataOutput = true; box.Rule = r; box.ActionId = ""; if (autoLabel()) box.Label = r; else box.Label = label.Text; });
                return true;
            }
            string id = type.SelectedItemPosition == 1 ? "text" : type.SelectedItemPosition == 2 ? "integer" : "";
            string n = name.Text.Trim();
            if (n.Length == 0) n = id == "text" ? "metin" : "sayi";
            if (!Engine.ValidInputTarget(n)) throw new FormatException("Geçerli bir değişken adı yaz. Örnek: boy");
            bool auto = autoLabel();
            modify(() => { box.DataOutput = false; box.Rule = n; box.ActionId = id; box.Label = auto ? n : label.Text; });
            return true;
        };
    }

    static Func<bool> DelayPart(Context c, LinearLayout col, Box box, EditText label, Action<Action> modify) {
        col.AddView(Caption(c, "Kaç saniye beklesin?"));
        var seconds = Field(c, box.DelaySeconds.ToString(CultureInfo.GetCultureInfo("tr-TR")), "1");
        seconds.InputType = InputTypes.ClassNumber | InputTypes.NumberFlagDecimal;
        col.AddView(seconds);
        return () => {
            if (!decimal.TryParse(seconds.Text.Trim().Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out decimal s) || s < 0 || s > 86400)
                throw new FormatException("0 ile 86.400 arasında bir saniye yaz.");
            modify(() => { box.DelaySeconds = s; box.Label = label.Text; });
            return true;
        };
    }

    static Func<bool> FunctionPart(Context c, LinearLayout col, Box box, EditText label, Action<Action> modify) {
        int.TryParse(box.ActionId, out int idx);
        col.AddView(Caption(c, "Ne yapsın?"));
        var pick = Choice(c, LessonExamples.Functions, idx);
        col.AddView(pick);
        col.AddView(Caption(c, "Girdiler (birden fazla değer için ; kullan)"));
        var inputs = Field(c, string.IsNullOrWhiteSpace(box.Settings) ? LessonExamples.Arguments[Math.Max(0, Math.Min(idx, LessonExamples.Arguments.Length - 1))] : box.Settings);
        col.AddView(inputs);
        var formulaTitle = Caption(c, "Formül: girdileri a, b, c… diye kullan (ör. a ^ 2 + b * 3)");
        var formula = Field(c, box.Custom, "a ^ 2 + b * 3", true);
        col.AddView(formulaTitle); col.AddView(formula);
        col.AddView(Caption(c, "Sonucun kaydedileceği değişken"));
        var result = Field(c, string.IsNullOrWhiteSpace(box.Rule) ? "sonuc" : box.Rule);
        col.AddView(result);
        int shown = idx;
        pick.ItemSelected += (_, _) => {
            int now = pick.SelectedItemPosition;
            if (inputs.Text.Trim().Length == 0 || (shown >= 0 && shown < LessonExamples.Arguments.Length && inputs.Text.Trim() == LessonExamples.Arguments[shown]))
                inputs.Text = now < LessonExamples.Arguments.Length ? LessonExamples.Arguments[now] : "";
            shown = now;
            formulaTitle.Visibility = formula.Visibility = now == LessonExamples.OwnFormula ? ViewStates.Visible : ViewStates.Gone;
        };
        formulaTitle.Visibility = formula.Visibility = idx == LessonExamples.OwnFormula ? ViewStates.Visible : ViewStates.Gone;
        return () => {
            string key = result.Text.Trim();
            Engine.CheckName(key);
            int p = pick.SelectedItemPosition;
            modify(() => { box.ActionId = p.ToString(); box.Settings = inputs.Text.Trim(); box.Rule = key; box.Custom = p == LessonExamples.OwnFormula ? formula.Text.Trim() : ""; box.Label = label.Text; });
            return true;
        };
    }

    static Func<bool> WindowPart(Context c, LinearLayout col, Box box, EditText label, Action<Action> modify) {
        string[] options = { "Sayı al ve düğmeyle devam et", "Metin al ve düğmeyle devam et", "Düğmeye basılınca bir değer ata" };
        col.AddView(Caption(c, "Ne yapsın?"));
        var pick = Choice(c, options, box.ActionId == "text" ? 1 : box.ActionId == "click" ? 2 : 0);
        col.AddView(pick);
        col.AddView(Caption(c, "Pencere mesajı"));
        var message = Field(c, box.Settings, "Devam etmek için değer gir.", true);
        col.AddView(message);
        col.AddView(Caption(c, "Değerin kaydedileceği değişken"));
        var variable = Field(c, string.IsNullOrWhiteSpace(box.Rule) ? "sonuc" : box.Rule);
        col.AddView(variable);
        return () => {
            string v = variable.Text.Trim();
            if (!Engine.ValidInputTarget(v)) throw new FormatException("Geçerli bir değişken adı yaz. Örnek: sonuc");
            string action = new[] { "", "text", "click" }[pick.SelectedItemPosition];
            modify(() => { box.ActionId = action; box.Settings = message.Text.Trim(); box.Rule = v; box.Label = label.Text; });
            return true;
        };
    }

    // ---- arrows ---------------------------------------------------------------------------------
    public static void EditEdge(Context c, Chart chart, Edge edge, Action<Action> modify, Action delete) {
        var col = Column(c);
        var from = chart.ById(edge.From);
        col.AddView(Caption(c, "Ok etiketi"));
        var label = Field(c, edge.Label, Engine.IsBranch(from?.Kind ?? Shape.Process) ? "Evet ya da Hayır" : "");
        col.AddView(label);
        if (from != null && Engine.IsBranch(from.Kind)) {
            col.AddView(Row(c, (Btn(c, "Evet", () => label.Text = "Evet"), 1), (Btn(c, "Hayır", () => label.Text = "Hayır"), 1)));
            col.AddView(Caption(c, "Karardan çıkan oklardan birine Evet, diğerine Hayır yaz.", false));
        }
        var ortho = new CheckBox(c) { Text = "Dik açılı çiz", Checked = edge.Ortho };
        col.AddView(ortho);
        Show(c, "Ok", col, () => { modify(() => { edge.Label = label.Text.Trim(); edge.Ortho = ortho.Checked; }); return true; }, delete);
    }
}
}
