using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace Akis {
// Arrangement helpers shared by the toolbar and the menus.
static class Arrange {
    public static RectangleF Union(IEnumerable<Box> sel) {
        RectangleF u = RectangleF.Empty; bool first = true;
        foreach (var b in sel) { if (first) { u = b.Bounds(); first = false; } else u = RectangleF.Union(u, b.Bounds()); }
        return u;
    }

    public static void Align(IList<Box> sel, string mode) {
        if (sel.Count < 2) return;
        RectangleF u = Union(sel);
        foreach (var b in sel) {
            RectangleF r = b.Bounds();
            switch (mode) {
                case "left": b.X = u.Left + r.Width / 2; break;
                case "right": b.X = u.Right - r.Width / 2; break;
                case "hcenter": b.X = u.X + u.Width / 2; break;
                case "top": b.Y = u.Top + r.Height / 2; break;
                case "bottom": b.Y = u.Bottom - r.Height / 2; break;
                case "vcenter": b.Y = u.Y + u.Height / 2; break;
            }
        }
    }

    public static void Distribute(IList<Box> sel, bool horizontal) {
        if (sel.Count < 3) return;
        var list = sel.OrderBy(b => horizontal ? b.X : b.Y).ToList();
        float first = horizontal ? list[0].X : list[0].Y;
        float last = horizontal ? list[list.Count - 1].X : list[list.Count - 1].Y;
        float step = (last - first) / (list.Count - 1);
        for (int i = 1; i < list.Count - 1; i++) {
            if (horizontal) list[i].X = first + step * i; else list[i].Y = first + step * i;
        }
    }

    // Longest-path layering: every shape sits one row below its deepest parent.
    public static void Auto(Chart doc) {
        if (doc.Boxes.Count < 2) return;
        var depth = new Dictionary<string, int>();
        foreach (var b in doc.Boxes) depth[b.Id] = 0;
        var roots = doc.Boxes.Where(b => !doc.Edges.Any(e => e.To == b.Id)).ToList();
        if (roots.Count == 0) roots.Add(doc.Boxes.OrderBy(b => b.Y).First());
        // Arrows that go back up a loop are left out, otherwise every shape in a loop is pushed to the bottom.
        var back = new HashSet<Edge>(); var state = new Dictionary<string, int>();
        var outs = doc.Boxes.ToDictionary(b => b.Id, b => new List<Edge>());
        foreach (var e in doc.Edges) if (outs.ContainsKey(e.From)) outs[e.From].Add(e);
        foreach (var r in roots.Concat(doc.Boxes)) {
            if (state.ContainsKey(r.Id)) continue;
            var stack = new Stack<KeyValuePair<string, int>>(); stack.Push(new KeyValuePair<string, int>(r.Id, 0)); state[r.Id] = 1;
            while (stack.Count > 0) {
                var top = stack.Pop(); var list = outs[top.Key];
                if (top.Value >= list.Count) { state[top.Key] = 2; continue; }
                stack.Push(new KeyValuePair<string, int>(top.Key, top.Value + 1));
                var e = list[top.Value]; if (!outs.ContainsKey(e.To)) continue;
                int st; state.TryGetValue(e.To, out st);
                if (st == 1) back.Add(e);
                else if (st == 0) { state[e.To] = 1; stack.Push(new KeyValuePair<string, int>(e.To, 0)); }
            }
        }
        for (int pass = 0; pass < doc.Boxes.Count + 1; pass++) {
            bool changed = false;
            foreach (var e in doc.Edges) {
                if (back.Contains(e)) continue;
                if (!depth.ContainsKey(e.From) || !depth.ContainsKey(e.To)) continue;
                int want = depth[e.From] + 1;
                if (depth[e.To] < want && want <= doc.Boxes.Count) { depth[e.To] = want; changed = true; }
            }
            if (!changed) break;
        }
        var rows = new Dictionary<int, List<Box>>();
        foreach (var b in doc.Boxes) {
            int d = depth[b.Id];
            if (!rows.ContainsKey(d)) rows[d] = new List<Box>();
            rows[d].Add(b);
        }
        // Each shape keeps 60 px from its neighbours (and the usual 210 px between centres): wide or tall shapes do not
        // overlap. The whole chart is centred on 0, so even a very long one stays inside what a file may hold.
        var ordered = rows.Keys.OrderBy(k => k).Select(k => rows[k].OrderBy(b => b.X).ToList()).ToList();
        var tall = ordered.Select(r => r.Max(b => b.Bounds().Height)).ToList();
        double total = tall.Sum() + 74.0 * (ordered.Count - 1);
        double y = -total / 2 + tall[0] / 2;
        for (int k = 0; k < ordered.Count; k++) {
            var row = ordered[k]; var centre = new double[row.Count]; double x = 0;
            for (int i = 0; i < row.Count; i++) {
                if (i > 0) x += Math.Max(210, (row[i - 1].Bounds().Width + row[i].Bounds().Width) / 2 + 60);
                centre[i] = x;
            }
            double shift = -x / 2;
            for (int i = 0; i < row.Count; i++) { row[i].X = (float)(centre[i] + shift); row[i].Y = (float)y; }
            if (k + 1 < ordered.Count) y += tall[k] / 2 + 74 + tall[k + 1] / 2;
        }
    }
}
}
