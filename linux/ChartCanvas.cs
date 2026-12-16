using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using SD = System.Drawing;

namespace Akis {
// The chart on a Linux desktop: draws the shapes as the Windows editor does (Style.Path in Model.cs),
// moves them with the mouse, pans on empty space and zooms with the wheel.
class ChartCanvas : Control {
    public Chart Doc = new Chart();
    public Box SelectedBox, Active, Fault, ConnectFrom;
    public Edge SelectedEdge;
    public bool ReadOnly;
    public Action<Box> BoxClicked, BoxOpened;
    public Action<Edge> EdgeClicked, EdgeOpened;
    public Action<SD.PointF> EmptyClicked;
    public Action<SD.PointF, Box, Edge> MenuAt;
    public Action Moved, BeforeMove;

    double scale = 1, offsetX, offsetY;
    static readonly Typeface Bold = new Typeface("Inter", FontStyle.Normal, FontWeight.SemiBold), Regular = new Typeface("Inter");

    public ChartCanvas() { Focusable = true; ClipToBounds = true; }

    // ---- coordinates ------------------------------------------------------------------------------
    public SD.PointF ToWorld(Point p) => new SD.PointF((float)((p.X - offsetX) / scale), (float)((p.Y - offsetY) / scale));
    public SD.PointF Center() => ToWorld(new Point(Bounds.Width / 2, Bounds.Height / 2));

    public void Fit() {
        if (Bounds.Width < 1 || Bounds.Height < 1) { Avalonia.Threading.Dispatcher.UIThread.Post(Fit, Avalonia.Threading.DispatcherPriority.Loaded); return; }
        var r = Doc.Bounds(); r.Inflate(40, 40);
        scale = Math.Max(0.25, Math.Min(1.3, Math.Min(Bounds.Width / r.Width, Bounds.Height / r.Height)));
        offsetX = Bounds.Width / 2 - (r.X + r.Width / 2) * scale;
        offsetY = Bounds.Height / 2 - (r.Y + r.Height / 2) * scale;
        if (r.Height * scale > Bounds.Height) offsetY = 16 - r.Y * scale;
        InvalidateVisual();
    }
    // For PNG export: the whole chart at twice its size, from the top-left of r.
    public void Fit2x(System.Drawing.RectangleF r) { scale = 2; offsetX = -r.X * 2; offsetY = -r.Y * 2; }
    public void Zoom(double factor) { ZoomAt(new Point(Bounds.Width / 2, Bounds.Height / 2), factor); }
    void ZoomAt(Point at, double factor) {
        double next = Math.Max(0.15, Math.Min(4, scale * factor)), f = next / scale;
        offsetX = at.X - (at.X - offsetX) * f; offsetY = at.Y - (at.Y - offsetY) * f; scale = next;
        InvalidateVisual();
    }

    public void KeepVisible(Box b) {
        if (b == null || Bounds.Width < 1) return;
        var r = b.Bounds();
        double l = r.Left * scale + offsetX, t = r.Top * scale + offsetY, rr = r.Right * scale + offsetX, bb = r.Bottom * scale + offsetY, m = 24;
        if (l < m) offsetX += m - l; else if (rr > Bounds.Width - m) offsetX -= rr - (Bounds.Width - m);
        if (t < m) offsetY += m - t; else if (bb > Bounds.Height - m) offsetY -= bb - (Bounds.Height - m);
        InvalidateVisual();
    }
    protected override void OnSizeChanged(SizeChangedEventArgs e) {
        base.OnSizeChanged(e);
        var keep = Fault ?? Active;
        if (keep != null) KeepVisible(keep);
    }

    public Box HitBox(SD.PointF p) {
        for (int i = Doc.Boxes.Count - 1; i >= 0; i--) {
            var r = Doc.Boxes[i].Bounds(); r.Inflate(3, 3);
            if (r.Contains(p)) return Doc.Boxes[i];
        }
        return null;
    }
    public Edge HitEdge(SD.PointF p) {
        double limit = 8 / scale; Edge best = null;
        foreach (var e in Doc.Edges) {
            var pts = Route(e); if (pts == null) continue;
            for (int i = 1; i < pts.Length; i++) { double d = Distance(p, pts[i - 1], pts[i]); if (d < limit) { limit = d; best = e; } }
        }
        return best;
    }
    static double Distance(SD.PointF p, SD.PointF a, SD.PointF b) {
        double dx = b.X - a.X, dy = b.Y - a.Y, len = dx * dx + dy * dy;
        double t = len < 1e-6 ? 0 : Math.Max(0, Math.Min(1, ((p.X - a.X) * dx + (p.Y - a.Y) * dy) / len));
        double x = a.X + t * dx - p.X, y = a.Y + t * dy - p.Y;
        return Math.Sqrt(x * x + y * y);
    }

    // ---- shape outlines: Style.Path of the Windows editor as point lists --------------------------
    static void Arc(List<SD.PointF> pts, float x, float y, float w, float h, float start, float sweep) {
        int n = Math.Max(6, (int)(Math.Abs(sweep) / 7));
        float cx = x + w / 2, cy = y + h / 2;
        for (int i = 0; i <= n; i++) {
            double a = (start + sweep * i / n) * Math.PI / 180;
            pts.Add(new SD.PointF(cx + (float)(w / 2 * Math.Cos(a)), cy + (float)(h / 2 * Math.Sin(a))));
        }
    }
    static void Bezier(List<SD.PointF> pts, SD.PointF p0, SD.PointF p1, SD.PointF p2, SD.PointF p3) {
        for (int i = 1; i <= 16; i++) {
            float t = i / 16f, u = 1 - t;
            pts.Add(new SD.PointF(u * u * u * p0.X + 3 * u * u * t * p1.X + 3 * u * t * t * p2.X + t * t * t * p3.X,
                                  u * u * u * p0.Y + 3 * u * u * t * p1.Y + 3 * u * t * t * p2.Y + t * t * t * p3.Y));
        }
    }
    public static List<SD.PointF> Outline(Shape shape, SD.RectangleF r) {
        var p = new List<SD.PointF>(); float x = r.X, y = r.Y, w = r.Width, h = r.Height, right = r.Right, bottom = r.Bottom;
        void Poly(params float[] xy) { for (int i = 0; i < xy.Length; i += 2) p.Add(new SD.PointF(xy[i], xy[i + 1])); }
        switch (shape) {
            case Shape.Decision: Poly(x + w / 2, y, right, y + h / 2, x + w / 2, bottom, x, y + h / 2); break;
            case Shape.Data: Poly(x + w * .14f, y, right, y, right - w * .14f, bottom, x, bottom); break;
            case Shape.Connector: Arc(p, x, y, w, h, 0, 360); break;
            case Shape.ManualInput: Poly(x, y + h * .27f, right, y, right, bottom, x, bottom); break;
            case Shape.Preparation: case Shape.Loop: Poly(x, y + h / 2, x + w * .12f, y, right - w * .12f, y, right, y + h / 2, right - w * .12f, bottom, x + w * .12f, bottom); break;
            case Shape.ManualWork: Poly(x, y, right, y, right - w * .15f, bottom, x + w * .15f, bottom); break;
            case Shape.OffPage: Poly(x, y, right, y, right, bottom - h * .26f, x + w / 2, bottom, x, bottom - h * .26f); break;
            case Shape.Note: { float f = Math.Min(18, h * .28f); Poly(x, y, right - f, y, right, y + f, right, bottom, x, bottom); break; }
            case Shape.Subprocess: Poly(x, y, right, y, right, bottom, x, bottom); break;
            case Shape.Database: Arc(p, x, y, w, h * .31f, 180, 180); Arc(p, x, bottom - h * .31f, w, h * .31f, 0, 180); break;
            case Shape.Document:
                Poly(x, bottom - h * .14f, x, y, right, y, right, bottom - h * .14f);
                Bezier(p, new SD.PointF(right, bottom - h * .14f), new SD.PointF(x + w * .65f, y + h * .48f), new SD.PointF(x + w * .35f, y + h * 1.21f), new SD.PointF(x, bottom - h * .14f)); break;
            case Shape.Delay: { float cap = Math.Min(h, w * .8f); Poly(x, y); Arc(p, right - cap, y, cap, h, 270, 180); Poly(x, bottom); break; }
            case Shape.Display: { float cap = Math.Min(h, w * .8f); Poly(x, y + h / 2, x + w * .12f, y); Arc(p, right - cap, y, cap, h, 270, 180); Poly(x + w * .12f, bottom); break; }
            default: {
                float d = (shape == Shape.Terminal || shape == Shape.Start || shape == Shape.End) ? Math.Min(w, h) : Math.Min(w, Math.Min(12, h * .3f));
                Arc(p, x, y, d, d, 180, 90); Arc(p, right - d, y, d, d, 270, 90); Arc(p, right - d, bottom - d, d, d, 0, 90); Arc(p, x, bottom - d, d, d, 90, 90); break;
            }
        }
        return p;
    }
    static bool Inside(List<SD.PointF> poly, float px, float py) {
        bool c = false;
        for (int i = 0, j = poly.Count - 1; i < poly.Count; j = i++)
            if ((poly[i].Y > py) != (poly[j].Y > py) && px < (poly[j].X - poly[i].X) * (py - poly[i].Y) / (poly[j].Y - poly[i].Y) + poly[i].X) c = !c;
        return c;
    }
    // Where the line from the shape's centre towards the other shape leaves the outline (Board.Boundary).
    static SD.PointF Boundary(Shape kind, SD.RectangleF from, SD.RectangleF to) {
        float cx = from.X + from.Width / 2, cy = from.Y + from.Height / 2, dx = to.X + to.Width / 2 - cx, dy = to.Y + to.Height / 2 - cy;
        float dist = (float)Math.Sqrt(dx * dx + dy * dy);
        if (dist < .001f) return new SD.PointF(cx, cy);
        dx /= dist; dy /= dist; float low = 0, high = Math.Max(from.Width, from.Height) * 1.4f;
        var poly = Outline(kind, from);
        for (int i = 0; i < 16; i++) { float m = (low + high) / 2; if (Inside(poly, cx + dx * m, cy + dy * m)) low = m; else high = m; }
        return new SD.PointF(cx + dx * low, cy + dy * low);
    }
    public SD.PointF[] Route(Edge e) {
        Box a = Doc.ById(e.From), b = Doc.ById(e.To);
        if (a == null || b == null) return null;
        SD.RectangleF ra = a.Bounds(), rb = b.Bounds();
        if (a == b) return new[] { new SD.PointF(ra.Right, ra.Y + ra.Height * .35f), new SD.PointF(ra.Right + 30, ra.Y + ra.Height * .35f), new SD.PointF(ra.Right + 30, ra.Y + ra.Height * .65f), new SD.PointF(ra.Right, ra.Y + ra.Height * .65f) };
        if (!(Doc.OrthogonalArrows ?? e.Ortho)) return new[] { Boundary(a.Kind, ra, rb), Boundary(b.Kind, rb, ra) };
        float acx = ra.X + ra.Width / 2, acy = ra.Y + ra.Height / 2, bcx = rb.X + rb.Width / 2, bcy = rb.Y + rb.Height / 2;
        bool gapX = rb.Left >= ra.Right + 8 || ra.Left >= rb.Right + 8, gapY = rb.Top >= ra.Bottom + 8 || ra.Top >= rb.Bottom + 8;
        bool vertical = gapY && !gapX ? true : gapX && !gapY ? false : Math.Abs(bcy - acy) >= Math.Abs(bcx - acx);
        if (vertical) { float sy = bcy > acy ? ra.Bottom : ra.Top, ey = bcy > acy ? rb.Top : rb.Bottom, my = (sy + ey) / 2;
            return new[] { new SD.PointF(acx, sy), new SD.PointF(acx, my), new SD.PointF(bcx, my), new SD.PointF(bcx, ey) }; }
        float sx = bcx > acx ? ra.Right : ra.Left, ex = bcx > acx ? rb.Left : rb.Right, mx = (sx + ex) / 2;
        return new[] { new SD.PointF(sx, acy), new SD.PointF(mx, acy), new SD.PointF(mx, bcy), new SD.PointF(ex, bcy) };
    }

    // ---- drawing --------------------------------------------------------------------------------
    static Color C(SD.Color c) => Color.FromArgb(c.A, c.R, c.G, c.B);
    static Color Argb(int v) => Color.FromUInt32(unchecked((uint)v));
    static Point P(SD.PointF p) => new Point(p.X, p.Y);
    static Geometry Poly(IList<SD.PointF> pts, bool closed) {
        var g = new StreamGeometry();
        using (var c = g.Open()) {
            c.BeginFigure(P(pts[0]), closed);
            for (int i = 1; i < pts.Count; i++) c.LineTo(P(pts[i]));
            c.EndFigure(closed);
        }
        return g;
    }

    public override void Render(DrawingContext ctx) {
        ctx.FillRectangle(new SolidColorBrush(Color.FromRgb(249, 250, 248)), new Rect(Bounds.Size));
        double step = 40 * scale;
        if (step > 12) {
            var dot = new SolidColorBrush(Color.FromRgb(214, 221, 217));
            for (double gx = offsetX % step; gx < Bounds.Width; gx += step)
                for (double gy = offsetY % step; gy < Bounds.Height; gy += step) ctx.FillRectangle(dot, new Rect(gx - 1, gy - 1, 2, 2));
        }
        using (ctx.PushTransform(Matrix.CreateScale(scale, scale) * Matrix.CreateTranslation(offsetX, offsetY))) {
            foreach (var e in Doc.Edges) DrawEdge(ctx, e);
            foreach (var b in Doc.Boxes) DrawBox(ctx, b);
        }
    }

    void DrawEdge(DrawingContext ctx, Edge e) {
        var pts = Route(e); if (pts == null) return;
        bool sel = e == SelectedEdge;
        var color = sel ? Color.FromRgb(18, 107, 99) : e.Stroke != -1 ? Argb(e.Stroke) : Color.FromRgb(75, 88, 99);
        var brush = new SolidColorBrush(color);
        var pen = new Pen(brush, sel ? 3 : e.Width > 0 ? e.Width : 1.6, e.Dashed ? new DashStyle(new double[] { 4, 3 }, 0) : null);
        ctx.DrawGeometry(null, pen, Poly(pts, false));
        var end = pts[pts.Length - 1]; var before = pts[pts.Length - 2];
        float dx = end.X - before.X, dy = end.Y - before.Y, len = (float)Math.Sqrt(dx * dx + dy * dy);
        if (len > .01f) {
            dx /= len; dy /= len; float s = 10;
            ctx.DrawGeometry(brush, null, Poly(new[] { end, new SD.PointF(end.X - dx * s - dy * s * .5f, end.Y - dy * s + dx * s * .5f), new SD.PointF(end.X - dx * s + dy * s * .5f, end.Y - dy * s - dx * s * .5f) }, true));
        }
        if (!string.IsNullOrWhiteSpace(e.Label)) {
            int at = 1; float best = -1;
            for (int i = 1; i < pts.Length; i++) { float l = Math.Abs(pts[i].X - pts[i - 1].X) + Math.Abs(pts[i].Y - pts[i - 1].Y); if (l > best) { best = l; at = i; } }
            double mx = (pts[at].X + pts[at - 1].X) / 2, my = (pts[at].Y + pts[at - 1].Y) / 2;
            var ft = new FormattedText(e.Label.Replace('\n', ' '), CultureInfo.CurrentCulture, FlowDirection.LeftToRight, Bold, 12, new SolidColorBrush(Color.FromRgb(52, 78, 78)));
            ctx.DrawRectangle(new SolidColorBrush(Color.FromArgb(235, 255, 255, 255)), null, new Rect(mx - ft.Width / 2 - 4, my - ft.Height / 2 - 1, ft.Width + 8, ft.Height + 2), 4, 4);
            ctx.DrawText(ft, new Point(mx - ft.Width / 2, my - ft.Height / 2));
        }
    }

    void DrawBox(DrawingContext ctx, Box b) {
        var r = b.Bounds(); int k = (int)b.Kind;
        var fill = new SolidColorBrush(b.WhiteFill ? Colors.White : b.Fill != -1 ? Argb(b.Fill) : C(Style.Fill[k % Style.Fill.Length]));
        bool sel = b == SelectedBox, from = b == ConnectFrom;
        var line = b == Fault ? Color.FromRgb(198, 52, 52) : b == Active ? Color.FromRgb(230, 126, 34) : sel || from ? Color.FromRgb(18, 107, 99)
            : b.Stroke != -1 ? Argb(b.Stroke) : C(Style.Line[k % Style.Line.Length]);
        double width = b == Active || b == Fault ? 4 : sel || from ? 3 : 1.6;
        var pen = new Pen(new SolidColorBrush(line), width, from ? new DashStyle(new double[] { 3, 2 }, 0) : null);
        ctx.DrawGeometry(fill, pen, Poly(Outline(b.Kind, r), true));
        var thin = new Pen(new SolidColorBrush(line), 1.3);
        float pad = r.Width * .085f;
        if (b.Kind == Shape.Subprocess || b.Kind == Shape.Function) { ctx.DrawLine(thin, new Point(r.X + pad, r.Y), new Point(r.X + pad, r.Bottom)); ctx.DrawLine(thin, new Point(r.Right - pad, r.Y), new Point(r.Right - pad, r.Bottom)); }
        if (b.Kind == Shape.Window) { double hd = Math.Min(r.Height * .22f, 14); ctx.DrawLine(thin, new Point(r.X, r.Y + hd), new Point(r.Right, r.Y + hd)); }
        if (b.Kind == Shape.Database) { var arc = new List<SD.PointF>(); Arc(arc, r.X, r.Y, r.Width, r.Height * .31f, 0, 180); ctx.DrawGeometry(null, thin, Poly(arc, false)); }
        if (b.Kind == Shape.Note) { float f = Math.Min(18, r.Height * .28f); ctx.DrawGeometry(null, thin, Poly(new[] { new SD.PointF(r.Right - f, r.Y), new SD.PointF(r.Right - f, r.Y + f), new SD.PointF(r.Right, r.Y + f) }, false)); }
        if (b.Breakpoint) ctx.DrawEllipse(new SolidColorBrush(Color.FromRgb(198, 52, 52)), null, new Point(r.X + 6, r.Y + 6), 5, 5);
        DrawLabel(ctx, b, r);
    }

    void DrawLabel(DrawingContext ctx, Box b, SD.RectangleF r) {
        string s = (b.Label ?? "").Trim();
        if (s.Length == 0) return;
        if (s.Length > 400) s = s.Substring(0, 400) + "…";
        var area = Style.TextRect(b.Kind, r);
        double size = b.FontSize > 0 ? b.FontSize : Style.BaseFont(b.Kind);
        var ink = new SolidColorBrush(Color.FromRgb(29, 40, 55));
        FormattedText ft = null;
        for (double fs = size; fs >= 8; fs -= .5) {
            ft = new FormattedText(s, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, b.Kind == Shape.Note ? Regular : Bold, fs, ink)
                { MaxTextWidth = Math.Max(10, area.Width), TextAlignment = TextAlignment.Center };
            if (ft.Height <= area.Height) break;
        }
        using (ctx.PushClip(new Rect(area.X - 2, area.Y - 2, area.Width + 4, area.Height + 4)))
            ctx.DrawText(ft, new Point(area.X, area.Y + Math.Max(0, (area.Height - ft.Height) / 2)));
    }

    // ---- mouse ----------------------------------------------------------------------------------
    Box dragging; Point last, down; bool moved, panning, notified;
    protected override void OnPointerPressed(PointerPressedEventArgs e) {
        base.OnPointerPressed(e);
        Focus();
        var pos = e.GetPosition(this); var world = ToWorld(pos);
        var props = e.GetCurrentPoint(this).Properties;
        var box = HitBox(world); var edge = box == null ? HitEdge(world) : null;
        if (props.IsRightButtonPressed) { MenuAt?.Invoke(world, box, edge); e.Handled = true; return; }
        if (props.IsMiddleButtonPressed) { panning = true; last = down = pos; e.Pointer.Capture(this); return; }
        if (!props.IsLeftButtonPressed) return;
        if (e.ClickCount >= 2) {
            if (box != null) BoxOpened?.Invoke(box); else if (edge != null) EdgeOpened?.Invoke(edge);
            e.Handled = true; return;
        }
        last = down = pos; moved = false; notified = false;
        if (box != null) { BoxClicked?.Invoke(box); dragging = ReadOnly || ConnectFrom != null ? null : box; panning = false; }
        else if (edge != null) { EdgeClicked?.Invoke(edge); dragging = null; panning = false; }
        else { EmptyClicked?.Invoke(world); dragging = null; panning = true; }
        e.Pointer.Capture(this);
        e.Handled = true;
    }
    protected override void OnPointerMoved(PointerEventArgs e) {
        base.OnPointerMoved(e);
        if (dragging == null && !panning) { Cursor = HitBox(ToWorld(e.GetPosition(this))) != null && !ReadOnly ? new Cursor(StandardCursorType.Hand) : Cursor.Default; return; }
        var pos = e.GetPosition(this);
        if (!moved && Math.Abs(pos.X - down.X) + Math.Abs(pos.Y - down.Y) < 4) return;
        moved = true;
        double dx = pos.X - last.X, dy = pos.Y - last.Y; last = pos;
        if (dragging != null) {
            if (!notified) { BeforeMove?.Invoke(); notified = true; }
            dragging.X += (float)(dx / scale); dragging.Y += (float)(dy / scale);
        } else { offsetX += dx; offsetY += dy; }
        InvalidateVisual();
    }
    protected override void OnPointerReleased(PointerReleasedEventArgs e) {
        base.OnPointerReleased(e);
        if (dragging != null && moved) { dragging.X = (float)Math.Round(dragging.X / 2) * 2; dragging.Y = (float)Math.Round(dragging.Y / 2) * 2; Moved?.Invoke(); }
        dragging = null; panning = false; e.Pointer.Capture(null); InvalidateVisual();
    }
    protected override void OnPointerWheelChanged(PointerWheelEventArgs e) {
        base.OnPointerWheelChanged(e);
        if (e.KeyModifiers.HasFlag(KeyModifiers.Shift)) { offsetX += e.Delta.Y * 40; InvalidateVisual(); }
        else ZoomAt(e.GetPosition(this), e.Delta.Y > 0 ? 1.12 : 1 / 1.12);
        e.Handled = true;
    }
}
}
