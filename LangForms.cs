using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows.Forms;

namespace Akis {
// Puts the Windows interface in the chosen language: every label, button, check box, menu item, list choice and window
// title is translated when it is shown and again whenever the code changes its text. Text boxes (what the person types)
// and controls marked "raw" (shape labels, the run's output and variables) are left as they are.
static class LangForms {
    static readonly ConditionalWeakTable<object, string> original = new();
    static readonly ConditionalWeakTable<object, object> attached = new();
    static readonly List<WeakReference<ToolStrip>> menus = new();
    static readonly List<(WeakReference<ToolTip>, WeakReference<Control>, string)> tips = new();
    static bool busy;

    public const string Raw = "raw";
    static bool Skip(Control c) => c is TextBoxBase || c is NumericUpDown || Equals(c.Tag, Raw) || (c is ComboBox cb && cb.DropDownStyle != ComboBoxStyle.DropDownList);

    // The text in the current language; the Turkish text is kept, so switching back restores it.
    static void Apply(object key, string current, Action<string> set) {
        if (current == null) return;
        if (!original.TryGetValue(key, out var tr) || (current != tr && current != Lang.Translate(tr))) { tr = current; original.AddOrUpdate(key, tr); }
        string want = Lang.English ? Lang.Translate(tr) : tr;
        if (want != current) { busy = true; try { set(want); } finally { busy = false; } }
    }

    public static void Attach(Control c) {
        if (c == null) return;
        if (!attached.TryGetValue(c, out _)) {
            attached.Add(c, null);
            c.TextChanged += (_, _) => { if (!busy) Translate(c); };
            c.ControlAdded += (_, e) => Attach(e.Control);
            if (c.ContextMenuStrip != null) Attach(c.ContextMenuStrip);
        }
        Translate(c);
        ThemeForms.Apply(c);
        foreach (Control child in c.Controls) Attach(child);
    }
    static void Translate(Control c) {
        // a list's Text is its selected choice: the choices are translated below, never the Text (that would change the selection)
        if (c is Form || (!Skip(c) && c is not ListControl)) Apply(c, c.Text, t => c.Text = t);
        if (c is ComboBox box && box.DropDownStyle == ComboBoxStyle.DropDownList) {
            int selected = box.SelectedIndex;
            for (int i = 0; i < box.Items.Count; i++) {
                if (box.Items[i] is not string s) continue;
                var holder = ItemKey(box, i);
                Apply(holder, s, t => box.Items[i] = t);
            }
            if (box.SelectedIndex != selected && selected < box.Items.Count) box.SelectedIndex = selected;
        }
        // the grey hint inside an empty text box (Ör. a) is interface text, the typed text is not
        if (c is TextBox tb && !string.IsNullOrEmpty(tb.PlaceholderText)) Apply(hints.GetValue(tb, _ => new object()), tb.PlaceholderText, t => tb.PlaceholderText = t);
        if (c is ListBox list) for (int i = 0; i < list.Items.Count; i++) if (list.Items[i] is string s) { var holder = ItemKey(list, i); Apply(holder, s, t => list.Items[i] = t); }
    }
    // One key object per list position, so the Turkish text of each choice is remembered.
    static readonly ConditionalWeakTable<object, List<object>> itemKeys = new();
    static readonly ConditionalWeakTable<TextBox, object> hints = new();
    static object ItemKey(object owner, int i) {
        var keys = itemKeys.GetOrCreateValue(owner);
        while (keys.Count <= i) keys.Add(new object());
        return keys[i];
    }

    public static void Attach(ToolStrip strip) {
        if (strip == null) return;
        if (!attached.TryGetValue(strip, out _)) { attached.Add(strip, null); menus.Add(new WeakReference<ToolStrip>(strip)); strip.ItemAdded += (_, e) => Attach(e.Item); }
        foreach (ToolStripItem item in strip.Items) Attach(item);
    }
    static void Attach(ToolStripItem item) {
        if (!attached.TryGetValue(item, out _)) { attached.Add(item, null); item.TextChanged += (_, _) => { if (!busy) Apply(item, item.Text, t => item.Text = t); }; }
        Apply(item, item.Text, t => item.Text = t);
        if (item is ToolStripDropDownItem drop) foreach (ToolStripItem sub in drop.DropDownItems) Attach(sub);
    }

    public static void Tip(ToolTip tip, Control c, string text) {
        tips.Add((new WeakReference<ToolTip>(tip), new WeakReference<Control>(c), text));
        tip.SetToolTip(c, Lang.T(text));
    }

    // After the language changes: every open window, every menu and every tooltip again.
    public static void Refresh() {
        foreach (Form f in Application.OpenForms.Cast<Form>().ToList()) Attach(f);
        foreach (var w in menus.ToList()) { if (w.TryGetTarget(out var m)) Attach(m); else menus.Remove(w); }
        foreach (var (tw, cw, text) in tips.ToList()) {
            if (tw.TryGetTarget(out var tip) && cw.TryGetTarget(out var c) && !c.IsDisposed) tip.SetToolTip(c, Lang.T(text));
            else tips.Remove((tw, cw, text));
        }
    }

    public static DialogResult ShowLocalized(this Form f, IWin32Window owner) { Attach(f); return f.ShowDialog(owner); }
    public static DialogResult ShowLocalized(this Form f) { Attach(f); return f.ShowDialog(); }
    public static DialogResult ShowLocalized(this CommonDialog d, IWin32Window owner) {
        if (d is FileDialog fd) { fd.Filter = Lang.T(fd.Filter); fd.Title = Lang.T(fd.Title); }
        return d.ShowDialog(owner);
    }
    public static DialogResult Box(string text) => Message(null, text, "flowchartmakerots", MessageBoxButtons.OK, MessageBoxIcon.None);
    public static DialogResult Box(string text, string caption) => Message(null, text, caption, MessageBoxButtons.OK, MessageBoxIcon.None);
    public static DialogResult Box(IWin32Window owner, string text) => Message(owner, text, "flowchartmakerots", MessageBoxButtons.OK, MessageBoxIcon.None);
    public static DialogResult Box(IWin32Window owner, string text, string caption) => Message(owner, text, caption, MessageBoxButtons.OK, MessageBoxIcon.None);
    public static DialogResult Box(IWin32Window owner, string text, string caption, MessageBoxButtons buttons) => Message(owner, text, caption, buttons, MessageBoxIcon.None);
    public static DialogResult Box(IWin32Window owner, string text, string caption, MessageBoxButtons buttons, MessageBoxIcon icon) => Message(owner, text, caption, buttons, icon);
    public static DialogResult Box(string text, string caption, MessageBoxButtons buttons, MessageBoxIcon icon) => Message(null, text, caption, buttons, icon);

    // Windows' own message box writes its buttons in the system's language (Evet / Hayır on a Turkish Windows),
    // so the messages use this small window instead: its buttons follow the language chosen in the app.
    static DialogResult Message(IWin32Window owner, string text, string caption, MessageBoxButtons buttons, MessageBoxIcon icon) {
        using var f = new Form {
            Text = Lang.T(caption ?? ""), FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false, ShowInTaskbar = owner == null,
            StartPosition = owner == null ? FormStartPosition.CenterScreen : FormStartPosition.CenterParent, AutoScaleMode = AutoScaleMode.Font,
            Font = SystemFonts.MessageBoxFont, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, BackColor = Color.White, Tag = Raw };
        var grid = new TableLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 2, RowCount = 2, Padding = new Padding(16, 18, 16, 10), Dock = DockStyle.Fill };
        Icon picture = icon switch {
            MessageBoxIcon.Question => SystemIcons.Question, MessageBoxIcon.Warning => SystemIcons.Warning,
            MessageBoxIcon.Error => SystemIcons.Error, MessageBoxIcon.Information => SystemIcons.Information, _ => null };
        if (picture != null) grid.Controls.Add(new PictureBox { Image = picture.ToBitmap(), SizeMode = PictureBoxSizeMode.AutoSize, Margin = new Padding(0, 0, 12, 8) }, 0, 0);
        var label = new Label { Text = Lang.T(text ?? ""), AutoSize = true, MaximumSize = new Size(470, 0), Margin = new Padding(0, picture != null ? 8 : 0, 8, 16), Tag = Raw };
        grid.Controls.Add(label, 1, 0);
        var row = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Dock = DockStyle.Fill, Margin = new Padding(0), WrapContents = false };
        grid.SetColumnSpan(row, 2); grid.Controls.Add(row, 0, 1);
        var choices = buttons switch {
            MessageBoxButtons.OKCancel => new[] { DialogResult.OK, DialogResult.Cancel },
            MessageBoxButtons.YesNo => new[] { DialogResult.Yes, DialogResult.No },
            MessageBoxButtons.YesNoCancel => new[] { DialogResult.Yes, DialogResult.No, DialogResult.Cancel },
            MessageBoxButtons.RetryCancel => new[] { DialogResult.Retry, DialogResult.Cancel },
            _ => new[] { DialogResult.OK } };
        foreach (var choice in choices.Reverse()) {
            string name = choice switch {
                DialogResult.Yes => Lang.Pick("Evet", "Yes"), DialogResult.No => Lang.Pick("Hayır", "No"), DialogResult.Cancel => Lang.Pick("Vazgeç", "Cancel"),
                DialogResult.Retry => Lang.Pick("Yeniden dene", "Try again"), _ => Lang.Pick("Tamam", "OK") };
            var b = new Button { Text = name, DialogResult = choice, AutoSize = true, MinimumSize = new Size(88, 30), Margin = new Padding(6, 0, 0, 0), Tag = Raw, UseVisualStyleBackColor = true };
            row.Controls.Add(b);
            if (choice == choices[0]) f.AcceptButton = b;
        }
        f.CancelButton = (IButtonControl)row.Controls.Cast<Button>().FirstOrDefault(b => b.DialogResult == DialogResult.Cancel)
            ?? (choices.Length == 1 ? row.Controls.Cast<Button>().First() : null);
        f.Controls.Add(grid);
        Attach(f);
        f.Shown += (_, _) => {
            (f.AcceptButton as Control)?.Focus();
            if (icon == MessageBoxIcon.Warning || icon == MessageBoxIcon.Error) System.Media.SystemSounds.Exclamation.Play();
            else if (icon == MessageBoxIcon.Question) System.Media.SystemSounds.Question.Play();
        };
        return owner == null ? f.ShowDialog() : f.ShowDialog(owner); // the title bar's X gives Cancel
    }
}
}
