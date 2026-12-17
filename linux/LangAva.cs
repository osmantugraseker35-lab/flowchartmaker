using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;

namespace Akis;

// Puts the Linux interface in the chosen language: every text block (labels, button and menu texts, list choices),
// window title and placeholder is translated when it is set, and again when the language changes.
// Text blocks tagged "raw" (shape labels, the run's output and variables) and typed text are left as they are.
static class LangAva {
    public const string Raw = "raw";
    static readonly ConditionalWeakTable<AvaloniaObject, Dictionary<AvaloniaProperty, string>> original = new();
    static readonly List<(WeakReference<AvaloniaObject>, AvaloniaProperty<string>)> seen = new();
    static bool busy, started;

    public static void Init() {
        if (started) return; started = true;
        TextBlock.TextProperty.Changed.AddClassHandler<TextBlock>((t, _) => { if (!Equals(t.Tag, Raw)) Apply(t, TextBlock.TextProperty); });
        Window.TitleProperty.Changed.AddClassHandler<Window>((w, _) => Apply(w, Window.TitleProperty));
        TextBox.PlaceholderTextProperty.Changed.AddClassHandler<TextBox>((t, _) => Apply(t, TextBox.PlaceholderTextProperty));
        Lang.Changed += Refresh;
    }

    static void Apply(AvaloniaObject o, AvaloniaProperty<string> p) {
        if (busy) return;
        string current = o.GetValue(p) as string;
        if (string.IsNullOrEmpty(current)) return;
        var map = original.GetOrCreateValue(o);
        if (!map.TryGetValue(p, out var tr) || (current != tr && current != Lang.Translate(tr))) {
            if (!map.ContainsKey(p)) seen.Add((new WeakReference<AvaloniaObject>(o), p));
            tr = current; map[p] = tr;
        }
        string want = Lang.English ? Lang.Translate(tr) : tr;
        if (want != current) { busy = true; try { o.SetValue(p, want); } finally { busy = false; } }
    }

    static void Refresh() {
        foreach (var item in seen.ToList()) {
            if (item.Item1.TryGetTarget(out var o)) Apply(o, item.Item2);
            else seen.Remove(item);
        }
    }
}
