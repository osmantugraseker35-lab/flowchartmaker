using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;

namespace Akis;

// The drawing surface: shapes and arrows, selection, dragging with snap, resize handles, pan, zoom, arrow linking and undo.
class BoardView : Control {
    public Chart Doc = Chart.Example();
    public readonly List<Box> Sel = new();
    public Edge Wire;
    public Box Source, Active, Fault;
    public Edge Traversed;
    public bool Linking, Erasing, ReadOnly, ShowGrid = true;
    public double Zoom = 1;
    public bool Ortho { get => Doc.OrthogonalArrows == true; set => Doc.OrthogonalArrows = value; }
    public event Action Changed, State, EditRequested;

    double ox, oy;
    readonly List<Chart> undo = new(), redo = new();
    bool dragging, panning, resizing, rubber, moved, fitPending = true;
    Point start, last, panFrom;
    Rect rubberRect, startBounds;
    int handle = -1;
    Box resized;
    readonly Dictionary<string, Point> dragFrom = new();
    double vGuide = double.NaN, hGuide = double.NaN;

    static Color Accent => Shapes.C(ThemeColors.Accent(ThemeColors.Dark));

    public BoardView() {
        Focusable = true; ClipToBounds = true;
        InputElement.SetIsHoldingEnabled(this, false); // a long press is handled below, once
        hold.Tick += (_, _) => Held();
    }

    // ---- touch (Android): two fingers zoom and pan, a double tap edits, a long press opens the menu
    readonly Dictionary<IPointer, Point> touches = new();
    bool pinching;
    double pinchDistance; Point pinchMid;
    readonly DispatcherTimer hold = new() { Interval = TimeSpan.FromMilliseconds(550) };
    IPointer holdPointer; Point holdAt;
    DateTime lastTap = DateTime.MinValue; Point lastTapAt;
    static double Distance(Point a, Point b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));
    void StopHold() { hold.Stop(); holdPointer = null; }
    void Held() {
        var pointer = holdPointer; StopHold();
        if (pointer == null || pinching) return;
        bool pending = (dragging || resizing) && moved;
        dragging = panning = resizing = rubber = moved = false; vGuide = hGuide = double.NaN;
        if (pending) Modified();
        pointer.Capture(null);
        var p = World(holdAt);
        if (!InSel(p)) { Sel.Clear(); var hb = Hit(p); if (hb != null) Sel.Add(hb); Wire = hb == null ? HitEdge(p) : null; }
        UpdateState(); InvalidateVisual();
        ContextMenu?.Open(this);
    }
    // true: the event belonged to a two-finger gesture
    bool PinchPressed(PointerPressedEventArgs e) {
        if (e.Pointer.Type != PointerType.Touch) return false;
        touches[e.Pointer] = e.GetPosition(this);
        if (touches.Count < 2) return false;
        StopHold();
        bool pending = (dragging || resizing) && moved;
        dragging = panning = resizing = rubber = moved = false; vGuide = hGuide = double.NaN;
        if (pending) Modified();
        var pts = touches.Values.Take(2).ToArray();
        pinching = true; pinchDistance = Math.Max(1, Distance(pts[0], pts[1])); pinchMid = new Point((pts[0].X + pts[1].X) / 2, (pts[0].Y + pts[1].Y) / 2);
        e.Pointer.Capture(this); e.Handled = true; return true;
    }
    bool PinchMoved(PointerEventArgs e) {
        if (e.Pointer.Type != PointerType.Touch || !touches.ContainsKey(e.Pointer)) return false;
        touches[e.Pointer] = e.GetPosition(this);
        if (!pinching) return false;
        if (touches.Count < 2) return true;
        var pts = touches.Values.Take(2).ToArray();
        double d = Math.Max(1, Distance(pts[0], pts[1])); var mid = new Point((pts[0].X + pts[1].X) / 2, (pts[0].Y + pts[1].Y) / 2);
        ox += mid.X - pinchMid.X; oy += mid.Y - pinchMid.Y;
        ScaleAt(d / pinchDistance, mid);
        pinchDistance = d; pinchMid = mid; InvalidateVisual(); return true;
    }
    bool PinchReleased(PointerEventArgs e) {
        if (e.Pointer.Type != PointerType.Touch) return false;
        touches.Remove(e.Pointer);
        if (!pinching) return false;
        if (touches.Count == 0) pinching = false;
        e.Pointer.Capture(null); return true;
    }
    public Box Selected => Sel.Count > 0 ? Sel[0] : null;
    public bool CanUndo => undo.Count > 0;
    public bool CanRedo => redo.Count > 0;

    public void UpdateState() { InvalidateVisual(); State?.Invoke(); }
    void Modified() { UpdateState(); Changed?.Invoke(); }
    void Front(Box b) { if (b != null && Sel.Remove(b)) Sel.Insert(0, b); }
    void Remember(Chart previous = null) { undo.Add(previous ?? Doc.Copy()); if (undo.Count > 80) undo.RemoveAt(0); redo.Clear(); }
    public void Modify(Action action) {
        var previous = Doc.Copy();
        action();
        if (previous.ToBytes().SequenceEqual(Doc.Copy().ToBytes())) { UpdateState(); return; }
        Remember(previous); Modified();
    }
    public void Reset(Chart doc) { Doc = doc; undo.Clear(); redo.Clear(); ClearSelection(); Fit(); }
    void ClearSelection() { Erasing = false; Sel.Clear(); Source = null; Wire = null; Linking = false; Cursor = Cursor.Default; }
    public void SelectAll() { Sel.Clear(); Sel.AddRange(Doc.Boxes); Wire = null; UpdateState(); }
    public void EraseMode() { bool on = !Erasing; ClearSelection(); Erasing = on; Cursor = new Cursor(on ? StandardCursorType.Cross : StandardCursorType.Arrow); UpdateState(); }
    public void LinkMode(bool on) { Erasing = false; Source = null; Linking = on; Cursor = new Cursor(on ? StandardCursorType.Cross : StandardCursorType.Arrow); UpdateState(); }
    public void History(bool back) {
        var a = back ? undo : redo; var b = back ? redo : undo; if (a.Count == 0) return;
        b.Add(Doc.Copy()); Doc = a[^1]; a.RemoveAt(a.Count - 1); ClearSelection(); Modified();
    }
    public void Remove() {
        if (Sel.Count > 0) { var pick = Sel.ToList(); if (Source != null && pick.Contains(Source)) Source = null; Modify(() => { foreach (var b in pick) { Doc.Edges.RemoveAll(e => e.From == b.Id || e.To == b.Id); Doc.Boxes.Remove(b); } Sel.Clear(); Wire = null; }); }
        else if (Wire != null) { var w = Wire; Modify(() => { Doc.Edges.Remove(w); Wire = null; }); }
    }
    static float Lim(double v) => (float)Math.Max(-1000000, Math.Min(1000000, v));
    public void Nudge(float dx, float dy) { if (Sel.Count == 0) return; Modify(() => { foreach (var b in Sel) { b.X = Lim(b.X + dx); b.Y = Lim(b.Y + dy); } }); }
    public Box Add(Shape k) {
        var p = World(new Point(Bounds.Width / 2, Bounds.Height / 2)); double x = Math.Round(p.X / 8) * 8, y = Math.Round(p.Y / 8) * 8;
        while (Doc.Boxes.Any(b => Math.Abs(b.X - x) < 44 && Math.Abs(b.Y - y) < 32)) { x += 25; y += 25; }
        Box made = null;
        Modify(() => { Sel.Clear(); Wire = null; made = Doc.Add(k, Lim(x), Lim(y)); Sel.Add(made); });
        return made;
    }
    public void Duplicate() {
        if (Sel.Count == 0) return;
        Wire = null; var part = Doc.Fragment(Sel, 26, 26);
        Modify(() => { Sel.Clear(); foreach (var b in part.Boxes) { b.X = Lim(b.X); b.Y = Lim(b.Y); Doc.Boxes.Add(b); Sel.Add(b); } foreach (var e in part.Edges) Doc.Edges.Add(e); });
    }
    public void Paste(Chart part) {
        if (part == null || part.Boxes.Count == 0) return;
        Wire = null; var copy = part.Fragment(part.Boxes, 26, 26);
        Modify(() => { Sel.Clear(); foreach (var b in copy.Boxes) { b.X = Lim(b.X); b.Y = Lim(b.Y); Doc.Boxes.Add(b); Sel.Add(b); } foreach (var e in copy.Edges) Doc.Edges.Add(e); });
    }

    Point World(Point p) => new((p.X - ox) / Zoom, (p.Y - oy) / Zoom);
    public void Fit() {
        if (Bounds.Width < 2 || Bounds.Height < 2) { fitPending = true; UpdateState(); return; }
        fitPending = false;
        var r = Shapes.R(Doc.Bounds());
        double w = Math.Max(1, Bounds.Width - 84), h = Math.Max(1, Bounds.Height - 70);
        Zoom = Math.Max(.02, Math.Min(1.25, Math.Min(w / r.Width, h / r.Height)));
        ox = Bounds.Width / 2 - r.Center.X * Zoom; oy = Bounds.Height / 2 - r.Center.Y * Zoom; UpdateState();
    }
    protected override void OnSizeChanged(SizeChangedEventArgs e) { base.OnSizeChanged(e); if (fitPending) Fit(); }
    public void Reveal(Box b) {
        if (b == null) return;
        Sel.Clear(); Sel.Add(b); Wire = null;
        var r = Shapes.R(b.Bounds());
        if (Zoom < .6) Zoom = .85;
        ox = Bounds.Width / 2 - r.Center.X * Zoom; oy = Bounds.Height / 2 - r.Center.Y * Zoom;
        UpdateState();
    }
    public void KeepVisible(Box b) {
        if (b == null || Bounds.Width < 2) return;
        var r = Shapes.R(b.Bounds()).Inflate(48);
        double left = r.X * Zoom + ox, top = r.Y * Zoom + oy, right = left + r.Width * Zoom, bottom = top + r.Height * Zoom;
        if (left < 0) ox -= left - 16;
        if (top < 0) oy -= top - 16;
        if (right > Bounds.Width) ox -= right - Bounds.Width + 16;
        if (bottom > Bounds.Height) oy -= bottom - Bounds.Height + 16;
    }
    public void ScaleAt(double factor, Point at) {
        var p = World(at);
        Zoom = Math.Max(.02, Math.Min(4, Zoom * factor)); ox = at.X - p.X * Zoom; oy = at.Y - p.Y * Zoom;
        UpdateState();
    }
    public void ZoomBy(double factor) => ScaleAt(factor, new Point(Bounds.Width / 2, Bounds.Height / 2));

    Dictionary<string, Box> Map() { var m = new Dictionary<string, Box>(); foreach (var b in Doc.Boxes) m[b.Id] = b; return m; }
    Box Hit(Point p) {
        for (int i = Doc.Boxes.Count - 1; i >= 0; i--) { var b = Doc.Boxes[i]; if (Shapes.Outline(b.Kind, Shapes.R(b.Bounds()).Inflate(3)).FillContains(p)) return b; }
        return null;
    }
    Edge HitEdge(Point p) {
        var map = Map(); Edge best = null; double bestD = 7 / Zoom;
        foreach (var e in Doc.Edges) { var pts = Shapes.Route(Doc, e, map); if (pts == null) continue; double d = Shapes.Distance(p, pts); if (d < bestD) { bestD = d; best = e; } }
        return best;
    }
    bool InSel(Point p) => Sel.Any(b => Shapes.Outline(b.Kind, Shapes.R(b.Bounds()).Inflate(3)).FillContains(p));
    Point[] HandlePoints() {
        var r = Shapes.R(Sel[0].Bounds());
        return new Point[] { r.TopLeft, new(r.Center.X, r.Top), r.TopRight, new(r.Right, r.Center.Y), r.BottomRight, new(r.Center.X, r.Bottom), r.BottomLeft, new(r.Left, r.Center.Y) };
    }
    int HitHandle(Point screen) {
        if (Sel.Count != 1 || Linking || Erasing || ReadOnly) return -1;
        var pts = HandlePoints();
        for (int i = 0; i < pts.Length; i++) { var s = new Point(pts[i].X * Zoom + ox, pts[i].Y * Zoom + oy); if (Math.Abs(s.X - screen.X) <= 7 && Math.Abs(s.Y - screen.Y) <= 7) return i; }
        return -1;
    }

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e) {
        base.OnPointerWheelChanged(e);
        ScaleAt(Math.Pow(1.15, e.Delta.Y), e.GetPosition(this)); e.Handled = true;
    }
    protected override void OnPointerPressed(PointerPressedEventArgs e) {
        base.OnPointerPressed(e); Focus();
        if (PinchPressed(e) || pinching) return;
        var props = e.GetCurrentPoint(this).Properties; var pos = e.GetPosition(this);
        start = last = pos; moved = false;
        bool touch = e.Pointer.Type == PointerType.Touch, doubleTap = false;
        if (touch) {
            doubleTap = (DateTime.UtcNow - lastTap).TotalMilliseconds < 450 && Distance(pos, lastTapAt) < 32;
            lastTap = doubleTap ? DateTime.MinValue : DateTime.UtcNow; lastTapAt = pos;
            if (!ReadOnly && !Linking && !Erasing && !doubleTap) { holdPointer = e.Pointer; holdAt = pos; hold.Start(); }
        }
        bool ctrl = e.KeyModifiers.HasFlag(KeyModifiers.Control);
        if (props.IsMiddleButtonPressed || (ReadOnly && props.IsLeftButtonPressed)) { panning = true; panFrom = new Point(ox, oy); e.Pointer.Capture(this); return; }
        if (ReadOnly) return;
        var p = World(pos);
        if (props.IsRightButtonPressed) {
            if (!InSel(p)) { Sel.Clear(); var hb = Hit(p); if (hb != null) Sel.Add(hb); Wire = hb == null ? HitEdge(p) : null; }
            else Front(Hit(p));
            UpdateState(); return;
        }
        if (!props.IsLeftButtonPressed) return;
        if ((e.ClickCount == 2 || doubleTap) && !Linking && !Erasing) {
            var hb = Hit(p);
            if (hb != null) { if (!Sel.Contains(hb)) { Sel.Clear(); Sel.Add(hb); } Front(hb); Wire = null; }
            else { var he = HitEdge(p); if (he != null) { Sel.Clear(); Wire = he; } }
            if (Sel.Count > 0 || Wire != null) { UpdateState(); EditRequested?.Invoke(); }
            return;
        }
        if (Erasing) {
            var b = Hit(p);
            if (b != null) { Sel.Clear(); Sel.Add(b); Remove(); Sel.Clear(); }
            else { var target = HitEdge(p); if (target != null) Modify(() => Doc.Edges.Remove(target)); }
            return;
        }
        if (Linking) {
            var b = Hit(p);
            if (b != null) {
                if (Source != null && !Doc.Boxes.Contains(Source)) Source = null;
                if (Source == null) { Source = b; Sel.Clear(); Sel.Add(b); Wire = null; }
                else if (Source != b) {
                    var from = Source; var dest = b; var existing = Doc.Edges.FirstOrDefault(v => v.From == from.Id && v.To == dest.Id);
                    if (existing == null) Modify(() => {
                        string label = "";
                        if (Engine.IsBranch(from.Kind)) { var exits = Doc.Out(from).ToList(); if (!exits.Any(v => Engine.IsYes(v.Label))) label = Lang.Pick("Evet", "Yes"); else if (!exits.Any(v => Engine.IsNo(v.Label))) label = Lang.Pick("Hayır", "No"); }
                        Sel.Clear(); Wire = Doc.Link(from, dest, label);
                    });
                    else { Sel.Clear(); Wire = existing; }
                    Source = null; LinkMode(false);
                }
            }
            UpdateState(); return;
        }
        int h = HitHandle(pos);
        if (h >= 0) { resizing = true; handle = h; resized = Sel[0]; startBounds = Shapes.R(resized.Bounds()); e.Pointer.Capture(this); return; }
        var hit = Hit(p);
        if (hit != null) {
            if (ctrl && Sel.Contains(hit)) { Sel.Remove(hit); UpdateState(); return; }
            if (!Sel.Contains(hit)) { if (!ctrl) Sel.Clear(); Sel.Add(hit); }
            Wire = null;
            dragFrom.Clear(); foreach (var s in Sel) dragFrom[s.Id] = new Point(s.X, s.Y);
            dragging = true; e.Pointer.Capture(this); UpdateState(); return;
        }
        var edge = HitEdge(p);
        if (edge != null) { Sel.Clear(); Wire = edge; UpdateState(); return; }
        if (ctrl) { rubber = true; rubberRect = new Rect(p, new Size(0, 0)); }
        else { Sel.Clear(); Wire = null; panning = true; panFrom = new Point(ox, oy); }
        e.Pointer.Capture(this); UpdateState();
    }
    protected override void OnPointerMoved(PointerEventArgs e) {
        base.OnPointerMoved(e);
        if (PinchMoved(e)) return;
        var pos = e.GetPosition(this); last = pos;
        if (holdPointer != null && Distance(pos, holdAt) > 10) StopHold();
        bool alt = e.KeyModifiers.HasFlag(KeyModifiers.Alt);
        if (panning) { ox = panFrom.X + pos.X - start.X; oy = panFrom.Y + pos.Y - start.Y; InvalidateVisual(); return; }
        if (dragging && Sel.Count > 0) {
            if (Sel.Any(s => !dragFrom.ContainsKey(s.Id))) { bool pending = moved; dragging = moved = false; vGuide = hGuide = double.NaN; if (pending) Modified(); else InvalidateVisual(); return; }
            double rawX = pos.X - start.X, rawY = pos.Y - start.Y;
            if (!moved && Math.Abs(rawX) + Math.Abs(rawY) < 4) return;
            if (!moved) { Remember(); moved = true; }
            var lead = Sel[0]; var from = dragFrom[lead.Id];
            double nx = from.X + rawX / Zoom, ny = from.Y + rawY / Zoom;
            if (!alt) { nx = Math.Round(nx / 8) * 8; ny = Math.Round(ny / 8) * 8; }
            vGuide = hGuide = double.NaN;
            if (!alt) {
                double tol = 7 / Zoom, adjX = 0, adjY = 0, bx = tol, by = tol;
                var size = lead.Bounds().Size;
                var pr = new Rect(nx - size.Width / 2, ny - size.Height / 2, size.Width, size.Height);
                foreach (var o in Doc.Boxes) {
                    if (Sel.Contains(o)) continue;
                    var or = Shapes.R(o.Bounds());
                    foreach (double a in new[] { pr.Left, pr.Center.X, pr.Right }) foreach (double b in new[] { or.Left, or.Center.X, or.Right }) { double d = b - a; if (Math.Abs(d) < bx) { bx = Math.Abs(d); adjX = d; vGuide = b; } }
                    foreach (double a in new[] { pr.Top, pr.Center.Y, pr.Bottom }) foreach (double b in new[] { or.Top, or.Center.Y, or.Bottom }) { double d = b - a; if (Math.Abs(d) < by) { by = Math.Abs(d); adjY = d; hGuide = b; } }
                }
                nx += adjX; ny += adjY;
            }
            double offX = nx - from.X, offY = ny - from.Y;
            foreach (var s in Sel) { var o = dragFrom[s.Id]; s.X = Lim(o.X + offX); s.Y = Lim(o.Y + offY); }
            InvalidateVisual(); return;
        }
        if (resizing && Sel.Count == 1 && Sel[0] == resized) {
            if (!moved && Math.Abs(pos.X - start.X) + Math.Abs(pos.Y - start.Y) < 2) return;
            if (!moved) { Remember(); moved = true; }
            double dx = (pos.X - start.X) / Zoom, dy = (pos.Y - start.Y) / Zoom;
            var r = startBounds; double l = r.Left, t = r.Top, rt = r.Right, bt = r.Bottom;
            double At(double v) => alt ? v : Math.Round(v / 8) * 8;
            if (handle == 0 || handle == 6 || handle == 7) l = Math.Clamp(At(l + dx), rt - 4000, rt - 56);
            if (handle == 2 || handle == 3 || handle == 4) rt = Math.Clamp(At(rt + dx), l + 56, l + 4000);
            if (handle == 0 || handle == 1 || handle == 2) t = Math.Clamp(At(t + dy), bt - 4000, bt - 36);
            if (handle == 4 || handle == 5 || handle == 6) bt = Math.Clamp(At(bt + dy), t + 36, t + 4000);
            var b = Sel[0]; b.X = Lim((l + rt) / 2); b.Y = Lim((t + bt) / 2); b.W = (float)(rt - l); b.H = (float)(bt - t);
            InvalidateVisual(); return;
        }
        if (rubber) {
            var p0 = World(new Point(Math.Min(start.X, pos.X), Math.Min(start.Y, pos.Y)));
            var p1 = World(new Point(Math.Max(start.X, pos.X), Math.Max(start.Y, pos.Y)));
            rubberRect = new Rect(p0, p1); InvalidateVisual();
        }
    }
    protected override void OnPointerReleased(PointerReleasedEventArgs e) {
        base.OnPointerReleased(e);
        StopHold();
        if (PinchReleased(e)) return;
        if ((dragging || resizing) && moved) Modified();
        if (rubber) {
            if (rubberRect.Width * Zoom > 3 && rubberRect.Height * Zoom > 3) {
                if (!e.KeyModifiers.HasFlag(KeyModifiers.Control)) Sel.Clear();
                foreach (var b in Doc.Boxes) if (rubberRect.Intersects(Shapes.R(b.Bounds())) && !Sel.Contains(b)) Sel.Add(b);
            }
            rubber = false; UpdateState();
        }
        dragging = panning = resizing = false; moved = false; handle = -1; vGuide = hGuide = double.NaN;
        e.Pointer.Capture(null); InvalidateVisual();
    }
    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e) {
        base.OnPointerCaptureLost(e);
        if (pinching) return;
        bool pending = (dragging || resizing) && moved;
        dragging = panning = resizing = rubber = moved = false; handle = -1; vGuide = hGuide = double.NaN;
        if (pending) Modified();
    }

    public override void Render(DrawingContext g) {
        var size = Bounds.Size;
        g.FillRectangle(Ui.Back(Shapes.C(Style.Canvas)), new Rect(size));
        if (ShowGrid) {
            double gap = 24 * Zoom; while (gap < 13) gap *= 2;
            var dot = new SolidColorBrush(Shapes.C(ThemeColors.Grid));
            double sx = ((ox % gap) + gap) % gap, sy = ((oy % gap) + gap) % gap;
            for (double x = sx; x < size.Width; x += gap) for (double y = sy; y < size.Height; y += gap) g.FillRectangle(dot, new Rect(x, y, 1.5, 1.5));
        }
        using (g.PushTransform(Matrix.CreateScale(Zoom, Zoom) * Matrix.CreateTranslation(ox, oy))) {
            DrawDoc(g, true);
            var guide = new Pen(new SolidColorBrush(Color.FromRgb(216, 74, 74)), 1.2 / Zoom);
            if (!double.IsNaN(vGuide)) g.DrawLine(guide, new Point(vGuide, -100000), new Point(vGuide, 100000));
            if (!double.IsNaN(hGuide)) g.DrawLine(guide, new Point(-100000, hGuide), new Point(100000, hGuide));
            if (Sel.Count == 1 && !Linking && !Erasing && !ReadOnly) {
                double s = 9 / Zoom; var pen = new Pen(new SolidColorBrush(Accent), 1.4 / Zoom);
                var fill = new SolidColorBrush(Shapes.C(ThemeColors.Handle));
                foreach (var p in HandlePoints()) g.DrawRectangle(fill, pen, new Rect(p.X - s / 2, p.Y - s / 2, s, s));
            }
            if (rubber && rubberRect.Width > 0) g.DrawRectangle(new SolidColorBrush(Color.FromArgb(30, Accent.R, Accent.G, Accent.B)), new Pen(new SolidColorBrush(Accent), 1 / Zoom, DashStyle.Dash), rubberRect);
        }
    }

    public void DrawDoc(DrawingContext g, bool interactive) {
        bool dark = interactive && ThemeColors.Dark;
        var map = Map(); var ink = new SolidColorBrush(Shapes.C(ThemeColors.Ink(dark)));
        var accent = Shapes.C(ThemeColors.Accent(dark));
        foreach (var e in Doc.Edges) {
            var pts = Shapes.Route(Doc, e, map); if (pts == null) continue;
            bool hot = interactive && (Wire == e || Traversed == e);
            var color = e.Stroke != -1 ? Shapes.C(ThemeColors.Line(System.Drawing.Color.FromArgb(e.Stroke), dark)) : hot ? accent : Shapes.C(ThemeColors.Wire(dark));
            double width = (e.Width > 0 ? e.Width : 2) * (hot ? 1.5 : 1);
            var brush = new SolidColorBrush(color);
            var pen = new Pen(brush, width, e.Dashed ? DashStyle.Dash : null);
            for (int i = 0; i + 1 < pts.Length; i++) {
                if (i + 2 == pts.Length) {
                    double dx = pts[i + 1].X - pts[i].X, dy = pts[i + 1].Y - pts[i].Y, len = Math.Sqrt(dx * dx + dy * dy);
                    if (len < 1) continue; dx /= len; dy /= len;
                    g.DrawLine(pen, pts[i], new Point(pts[i + 1].X - dx * 7, pts[i + 1].Y - dy * 7));
                    double hw = 5.2, hl = 11; var tip = pts[i + 1];
                    var head = new StreamGeometry();
                    using (var c = head.Open()) { c.BeginFigure(tip, true); c.LineTo(new Point(tip.X - hl * dx + hw * dy, tip.Y - hl * dy - hw * dx)); c.LineTo(new Point(tip.X - hl * dx - hw * dy, tip.Y - hl * dy + hw * dx)); c.EndFigure(true); }
                    g.DrawGeometry(brush, null, head);
                } else g.DrawLine(pen, pts[i], pts[i + 1]);
            }
            if (!string.IsNullOrEmpty(e.Label)) {
                var t = Shapes.Text(e.Label, 13, true, ink, 400, 0);
                double tw = t.WidthIncludingTrailingWhitespace + 10, th = t.Height + 4;
                var area = Shapes.LabelBounds(pts, new Size(tw, th));
                var drawn = Shapes.Text(e.Label, 13, true, ink, tw, 0);
                g.DrawText(drawn, new Point(area.X, area.Y + 2));
            }
        }
        foreach (var b in Doc.Boxes) {
            var r = Shapes.R(b.Bounds());
            var path = Shapes.Outline(b.Kind, r);
            var outline = new Pen(new SolidColorBrush(Shapes.LineOf(b, dark)), 1.6);
            g.DrawGeometry(new SolidColorBrush(Shapes.FillOf(b, dark)), outline, path);
            Shapes.Detail(g, outline, b.Kind, r);
            if (interactive && b.Breakpoint) g.DrawEllipse(Brushes.Firebrick, null, new Rect(r.Left - 5, r.Top - 5, 11, 11));
            if (interactive && Fault == b) g.DrawGeometry(null, new Pen(new SolidColorBrush(Color.FromRgb(198, 52, 52)), 3, DashStyle.Dash), Shapes.Outline(b.Kind, r.Inflate(7)));
            if (interactive && Active == b) g.DrawGeometry(null, new Pen(new SolidColorBrush(Shapes.C(ThemeColors.Running(dark))), 4), Shapes.Outline(b.Kind, r.Inflate(5)));
            if (interactive && Sel.Count == 1 && Sel[0] == b) g.DrawGeometry(null, new Pen(new SolidColorBrush(accent), 2, DashStyle.Dash), Shapes.Outline(b.Kind, r.Inflate(5)));
            var area = Shapes.R(Style.TextRect(b.Kind, b.Bounds()));
            var text = Shapes.Fit(Shapes.Caption(b), b, area, ink);
            using (g.PushClip(r)) Shapes.DrawCentered(g, text, area);
        }
        if (interactive && Sel.Count > 1) {
            var u = Shapes.R(Sel[0].Bounds()); for (int i = 1; i < Sel.Count; i++) u = u.Union(Shapes.R(Sel[i].Bounds()));
            g.DrawRectangle(null, new Pen(new SolidColorBrush(accent), 1.6, DashStyle.Dash), u.Inflate(6));
        }
    }

    // A white PNG of the whole chart, at most 4096 px a side, as the Windows version exports it.
    public void ExportPng(System.IO.Stream stream) {
        var r = Shapes.R(Doc.Bounds());
        var map = Map();
        foreach (var e in Doc.Edges) {
            if (string.IsNullOrEmpty(e.Label)) continue; var pts = Shapes.Route(Doc, e, map); if (pts == null) continue;
            var t = Shapes.Text(e.Label, 13, true, Brushes.Black, 400, 0);
            r = r.Union(Shapes.LabelBounds(pts, new Size(t.WidthIncludingTrailingWhitespace + 10, t.Height + 4)));
        }
        r = r.Inflate(36);
        double scale = Math.Min(2, Math.Min(4096 / r.Width, 4096 / r.Height));
        var px = new PixelSize(Math.Max(1, (int)Math.Ceiling(r.Width * scale)), Math.Max(1, (int)Math.Ceiling(r.Height * scale)));
        using var bmp = new RenderTargetBitmap(px, new Vector(96, 96));
        using (var g = bmp.CreateDrawingContext()) {
            g.FillRectangle(Brushes.White, new Rect(0, 0, px.Width, px.Height));
            using (g.PushTransform(Matrix.CreateTranslation(-r.X, -r.Y) * Matrix.CreateScale(scale, scale))) DrawDoc(g, false);
        }
#pragma warning disable CS0618
        bmp.Save(stream);
#pragma warning restore CS0618
    }
}
