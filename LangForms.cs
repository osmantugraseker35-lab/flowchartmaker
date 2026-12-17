using System;
using System.Collections.Generic;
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
        if (c is ListBox list) for (int i = 0; i < list.Items.Count; i++) if (list.Items[i] is string s) { var holder = ItemKey(list, i); Apply(holder, s, t => list.Items[i] = t); }
    }
    // One key object per list position, so the Turkish text of each choice is remembered.
    static readonly ConditionalWeakTable<object, List<object>> itemKeys = new();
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
    public static DialogResult Box(string text) => MessageBox.Show(Lang.T(text));
    public static DialogResult Box(string text, string caption) => MessageBox.Show(Lang.T(text), Lang.T(caption));
    public static DialogResult Box(IWin32Window owner, string text) => MessageBox.Show(owner, Lang.T(text));
    public static DialogResult Box(IWin32Window owner, string text, string caption) => MessageBox.Show(owner, Lang.T(text), Lang.T(caption));
    public static DialogResult Box(IWin32Window owner, string text, string caption, MessageBoxButtons buttons) => MessageBox.Show(owner, Lang.T(text), Lang.T(caption), buttons);
    public static DialogResult Box(IWin32Window owner, string text, string caption, MessageBoxButtons buttons, MessageBoxIcon icon) => MessageBox.Show(owner, Lang.T(text), Lang.T(caption), buttons, icon);
    public static DialogResult Box(string text, string caption, MessageBoxButtons buttons, MessageBoxIcon icon) => MessageBox.Show(Lang.T(text), Lang.T(caption), buttons, icon);
}
}
