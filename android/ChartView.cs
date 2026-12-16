using System;
using System.Collections.Generic;
using System.Linq;
using Android.Content;
using Android.Graphics;
using Android.Text;
using Android.Views;
using SD = System.Drawing;

namespace Akis {
// The chart on the phone screen: draws the shapes as the Windows editor does, moves them with a finger,
// pans with a finger on empty space and zooms with two fingers.
class ChartView : View {
    public Chart Doc = new Chart();
    public Box SelectedBox;
    public Edge SelectedEdge;
    public Box Active, Fault, ConnectFrom;
    public bool ReadOnly;
    public Action<Box> BoxTapped, BoxOpened;
    public Action<Edge> EdgeTapped;
    public Action<SD.PointF> EmptyTapped, EmptyHeld;
    public Action Moved, BeforeMove;

    float scale = 1, offsetX, offsetY;
    readonly float density;
    readonly ScaleGestureDetector pinch;
    readonly GestureDetector gestures;
    readonly Paint fill = new Paint(PaintFlags.AntiAlias), stroke = new Paint(PaintFlags.AntiAlias), line = new Paint(PaintFlags.AntiAlias);
    readonly TextPaint text = new TextPaint(PaintFlags.AntiAlias), small = new TextPaint(PaintFlags.AntiAlias);
    readonly Paint grid = new Paint(PaintFlags.AntiAlias);

    public ChartView(Context context) : base(context) {
        density = context.Resources.DisplayMetrics.Density;
        scale = density * 0.9f;
        stroke.SetStyle(Paint.Style.Stroke);
        line.SetStyle(Paint.Style.Stroke);
        line.StrokeCap = Paint.Cap.Round;
        text.Color = Color.Rgb(29, 40, 55);
        text.FakeBoldText = true;
        small.Color = Color.Rgb(52, 78, 78);
        grid.Color = Color.Rgb(222, 228, 224);
        pinch = new ScaleGestureDetector(context, new Pinch(this));
        gestures = new GestureDetector(context, new Taps(this));
        gestures.IsLongpressEnabled = true;
        SetBackgroundColor(Color.Rgb(249, 250, 248));
    }

    // ---- coordinates --------------------------------------------------------------------------
    public SD.PointF ToWorld(float x, float y) => new SD.PointF((x - offsetX) / scale, (y - offsetY) / scale);
    public SD.PointF Center() => ToWorld(Width / 2f, Height / 2f);

    public void Fit() {
        if (Width == 0 || Height == 0) { Post(Fit); return; }
        var r = Doc.Bounds();
        r.Inflate(40, 40);
        float s = Math.Min(Width / r.Width, Height / r.Height);
        scale = Math.Max(density * 0.25f, Math.Min(density * 1.2f, s));
        offsetX = Width / 2f - (r.X + r.Width / 2) * scale;
        offsetY = Height / 2f - (r.Y + r.Height / 2) * scale;
        if (r.Height * scale > Height) offsetY = 16 * density - r.Y * scale; // a tall chart starts at its top
        Invalidate();
    }

    // Scrolls just enough to keep a running shape on screen.
    public void KeepVisible(Box b) {
        if (b == null || Width == 0) return;
        var r = b.Bounds();
        float l = r.Left * scale + offsetX, t = r.Top * scale + offsetY, rr = r.Right * scale + offsetX, bb = r.Bottom * scale + offsetY, m = 24 * density;
        if (l < m) offsetX += m - l; else if (rr > Width - m) offsetX -= rr - (Width - m);
        if (t < m) offsetY += m - t; else if (bb > Height - m) offsetY -= bb - (Height - m);
        Invalidate();
    }

    // The run panel and the keyboard make the view smaller: the running shape stays in sight.
    protected override void OnSizeChanged(int w, int h, int oldw, int oldh) {
        base.OnSizeChanged(w, h, oldw, oldh);
        var keep = Fault ?? Active;
        if (keep != null && oldw > 0) Post(() => KeepVisible(keep));
    }

    public Box HitBox(SD.PointF p) {
        for (int i = Doc.Boxes.Count - 1; i >= 0; i--) {
            var r = Doc.Boxes[i].Bounds();
            r.Inflate(6, 6);
            if (r.Contains(p)) return Doc.Boxes[i];
        }
        return null;
    }

    public Edge HitEdge(SD.PointF p) {
        float limit = 18 * density / scale;
        Edge best = null; float bestDist = limit;
        foreach (var e in Doc.Edges) {
            var pts = Route(e); if (pts == null) continue;
            for (int i = 1; i < pts.Length; i++) {
                float d = Distance(p, pts[i - 1], pts[i]);
                if (d < bestDist) { bestDist = d; best = e; }
            }
        }
        return best;
    }

    static float Distance(SD.PointF p, SD.PointF a, SD.PointF b) {
        float dx = b.X - a.X, dy = b.Y - a.Y, len = dx * dx + dy * dy;
        float t = len < 0.0001f ? 0 : Math.Max(0, Math.Min(1, ((p.X - a.X) * dx + (p.Y - a.Y) * dy) / len));
        float x = a.X + t * dx - p.X, y = a.Y + t * dy - p.Y;
        return (float)Math.Sqrt(x * x + y * y);
    }

    // ---- arrows: the same routes the Windows editor draws (Board.RouteFor) ------------------
    public SD.PointF[] Route(Edge e) {
        Box a = Doc.ById(e.From), b = Doc.ById(e.To);
        if (a == null || b == null) return null;
        SD.RectangleF ra = a.Bounds(), rb = b.Bounds();
        if (a == b) { // an arrow back to itself: a small loop on the right
            return new[] { new SD.PointF(ra.Right, ra.Y + ra.Height * .35f), new SD.PointF(ra.Right + 30, ra.Y + ra.Height * .35f),
                new SD.PointF(ra.Right + 30, ra.Y + ra.Height * .65f), new SD.PointF(ra.Right, ra.Y + ra.Height * .65f) };
        }
        if (!(Doc.OrthogonalArrows ?? e.Ortho)) return new[] { Boundary(a.Kind, ra, rb), Boundary(b.Kind, rb, ra) };
        float acx = ra.X + ra.Width / 2, acy = ra.Y + ra.Height / 2, bcx = rb.X + rb.Width / 2, bcy = rb.Y + rb.Height / 2;
        bool gapX = rb.Left >= ra.Right + 8 || ra.Left >= rb.Right + 8;
        bool gapY = rb.Top >= ra.Bottom + 8 || ra.Top >= rb.Bottom + 8;
        bool vertical = gapY && !gapX ? true : gapX && !gapY ? false : Math.Abs(bcy - acy) >= Math.Abs(bcx - acx);
        if (vertical) {
            float sy = bcy > acy ? ra.Bottom : ra.Top, ey = bcy > acy ? rb.Top : rb.Bottom, my = (sy + ey) / 2;
            return new[] { new SD.PointF(acx, sy), new SD.PointF(acx, my), new SD.PointF(bcx, my), new SD.PointF(bcx, ey) };
        } else {
            float sx = bcx > acx ? ra.Right : ra.Left, ex = bcx > acx ? rb.Left : rb.Right, mx = (sx + ex) / 2;
            return new[] { new SD.PointF(sx, acy), new SD.PointF(mx, acy), new SD.PointF(mx, bcy), new SD.PointF(ex, bcy) };
        }
    }

    // Where the line from the shape's centre towards the other shape leaves the shape.
    static SD.PointF Boundary(Shape kind, SD.RectangleF from, SD.RectangleF to) {
        float cx = from.X + from.Width / 2, cy = from.Y + from.Height / 2;
        float dx = to.X + to.Width / 2 - cx, dy = to.Y + to.Height / 2 - cy;
        float dist = (float)Math.Sqrt(dx * dx + dy * dy);
        if (dist < .001f) return new SD.PointF(cx, cy);
        dx /= dist; dy /= dist;
        float hw = from.Width / 2, hh = from.Height / 2, t;
        if (kind == Shape.Decision) t = 1 / (Math.Abs(dx) / hw + Math.Abs(dy) / hh);
        else if (kind == Shape.Connector) t = 1 / (float)Math.Sqrt(dx * dx / (hw * hw) + dy * dy / (hh * hh));
        else t = Math.Min(Math.Abs(dx) < 1e-4f ? float.MaxValue : hw / Math.Abs(dx), Math.Abs(dy) < 1e-4f ? float.MaxValue : hh / Math.Abs(dy));
        return new SD.PointF(cx + dx * t, cy + dy * t);
    }

    // ---- shapes: the outlines of Style.Path in Model.cs -----------------------------------------
    static Path Outline(Shape shape, SD.RectangleF r) {
        var p = new Path(); float x = r.X, y = r.Y, w = r.Width, h = r.Height, right = r.Right, bottom = r.Bottom;
        void Poly(params float[] xy) { p.MoveTo(xy[0], xy[1]); for (int i = 2; i < xy.Length; i += 2) p.LineTo(xy[i], xy[i + 1]); p.Close(); }
        switch (shape) {
            case Shape.Decision: Poly(x + w / 2, y, right, y + h / 2, x + w / 2, bottom, x, y + h / 2); break;
            case Shape.Data: Poly(x + w * .14f, y, right, y, right - w * .14f, bottom, x, bottom); break;
            case Shape.Connector: p.AddOval(new RectF(x, y, right, bottom), Path.Direction.Cw); break;
            case Shape.ManualInput: Poly(x, y + h * .27f, right, y, right, bottom, x, bottom); break;
            case Shape.Preparation: case Shape.Loop: Poly(x, y + h / 2, x + w * .12f, y, right - w * .12f, y, right, y + h / 2, right - w * .12f, bottom, x + w * .12f, bottom); break;
            case Shape.ManualWork: Poly(x, y, right, y, right - w * .15f, bottom, x + w * .15f, bottom); break;
            case Shape.OffPage: Poly(x, y, right, y, right, bottom - h * .26f, x + w / 2, bottom, x, bottom - h * .26f); break;
            case Shape.Note: { float f = Math.Min(18, h * .28f); Poly(x, y, right - f, y, right, y + f, right, bottom, x, bottom); break; }
            case Shape.Subprocess: p.AddRect(x, y, right, bottom, Path.Direction.Cw); break;
            case Shape.Database:
                p.MoveTo(x, y + h * .155f);
                p.ArcTo(new RectF(x, y, right, y + h * .31f), 180, 180, false);
                p.LineTo(right, bottom - h * .155f);
                p.ArcTo(new RectF(x, bottom - h * .31f, right, bottom), 0, 180, false);
                p.Close(); break;
            case Shape.Document:
                p.MoveTo(x, bottom - h * .14f); p.LineTo(x, y); p.LineTo(right, y); p.LineTo(right, bottom - h * .14f);
                p.CubicTo(x + w * .65f, y + h * .48f, x + w * .35f, y + h * 1.21f, x, bottom - h * .14f); p.Close(); break;
            case Shape.Delay: {
                float cap = Math.Min(h, w * .8f);
                p.MoveTo(x, y); p.LineTo(right - cap / 2, y);
                p.ArcTo(new RectF(right - cap, y, right, bottom), 270, 180, false);
                p.LineTo(x, bottom); p.Close(); break;
            }
            case Shape.Display: {
                float cap = Math.Min(h, w * .8f);
                p.MoveTo(x, y + h / 2); p.LineTo(x + w * .12f, y); p.LineTo(right - cap / 2, y);
                p.ArcTo(new RectF(right - cap, y, right, bottom), 270, 180, false);
                p.LineTo(x + w * .12f, bottom); p.Close(); break;
            }
            default: {
                float d = (shape == Shape.Terminal || shape == Shape.Start || shape == Shape.End) ? Math.Min(w, h) : Math.Min(w, Math.Min(12, h * .3f));
                p.AddRoundRect(new RectF(x, y, right, bottom), d / 2, d / 2, Path.Direction.Cw); break;
            }
        }
        return p;
    }

    static void Detail(Canvas c, Paint pen, Shape shape, SD.RectangleF r) {
        float pad = r.Width * .085f;
        if (shape == Shape.Subprocess || shape == Shape.Function) { c.DrawLine(r.X + pad, r.Y, r.X + pad, r.Bottom, pen); c.DrawLine(r.Right - pad, r.Y, r.Right - pad, r.Bottom, pen); }
        if (shape == Shape.Window) { float header = Math.Min(r.Height * .22f, 14); c.DrawLine(r.X, r.Y + header, r.Right, r.Y + header, pen); }
        if (shape == Shape.Database) c.DrawArc(new RectF(r.X, r.Y, r.Right, r.Y + r.Height * .31f), 0, 180, false, pen);
        if (shape == Shape.Note) { float f = Math.Min(18, r.Height * .28f); c.DrawLine(r.Right - f, r.Y, r.Right - f, r.Y + f, pen); c.DrawLine(r.Right - f, r.Y + f, r.Right, r.Y + f, pen); }
    }

    static Color Argb(int argb) => new Color(argb);
    static Color Of(SD.Color c) => Color.Argb(c.A, c.R, c.G, c.B);

    // ---- drawing --------------------------------------------------------------------------------
    protected override void OnDraw(Canvas canvas) {
        base.OnDraw(canvas);
        // dot grid, as on paper
        float step = 40 * scale;
        if (step > 12 * density) {
            grid.StrokeWidth = Math.Max(1.5f, 2 * scale);
            for (float gx = offsetX % step; gx < Width; gx += step)
                for (float gy = offsetY % step; gy < Height; gy += step) canvas.DrawPoint(gx, gy, grid);
        }
        canvas.Save();
        canvas.Translate(offsetX, offsetY);
        canvas.Scale(scale, scale);
        foreach (var e in Doc.Edges) DrawEdge(canvas, e);
        foreach (var b in Doc.Boxes) DrawBox(canvas, b);
        canvas.Restore();
    }

    void DrawEdge(Canvas c, Edge e) {
        var pts = Route(e); if (pts == null) return;
        bool sel = e == SelectedEdge;
        line.Color = sel ? Color.Rgb(18, 107, 99) : e.Stroke != -1 ? Argb(e.Stroke) : Color.Rgb(75, 88, 99);
        line.StrokeWidth = sel ? 3.5f : e.Width > 0 ? e.Width : 2f;
        line.SetPathEffect(e.Dashed ? new DashPathEffect(new[] { 8f, 6f }, 0) : null);
        var path = new Path();
        path.MoveTo(pts[0].X, pts[0].Y);
        for (int i = 1; i < pts.Length; i++) path.LineTo(pts[i].X, pts[i].Y);
        c.DrawPath(path, line);
        line.SetPathEffect(null);
        // arrow head
        var end = pts[pts.Length - 1]; var before = pts[pts.Length - 2];
        float dx = end.X - before.X, dy = end.Y - before.Y, len = (float)Math.Sqrt(dx * dx + dy * dy);
        if (len > 0.01f) {
            dx /= len; dy /= len; float size = 11;
            var head = new Path();
            head.MoveTo(end.X, end.Y);
            head.LineTo(end.X - dx * size - dy * size * .55f, end.Y - dy * size + dx * size * .55f);
            head.LineTo(end.X - dx * size + dy * size * .55f, end.Y - dy * size - dx * size * .55f);
            head.Close();
            fill.Color = line.Color; fill.SetStyle(Paint.Style.Fill);
            c.DrawPath(head, fill);
        }
        if (!string.IsNullOrWhiteSpace(e.Label)) {
            // the label sits in the middle of the longest piece of the route
            int at = 1; float best = -1;
            for (int i = 1; i < pts.Length; i++) { float l = Math.Abs(pts[i].X - pts[i - 1].X) + Math.Abs(pts[i].Y - pts[i - 1].Y); if (l > best) { best = l; at = i; } }
            float mx = (pts[at].X + pts[at - 1].X) / 2, my = (pts[at].Y + pts[at - 1].Y) / 2;
            small.TextSize = 13; small.FakeBoldText = true;
            string label = e.Label.Replace('\n', ' ');
            float w = small.MeasureText(label);
            fill.Color = Color.Argb(235, 255, 255, 255);
            c.DrawRoundRect(new RectF(mx - w / 2 - 5, my - 11, mx + w / 2 + 5, my + 8), 5, 5, fill);
            c.DrawText(label, mx - w / 2, my + 3, small);
        }
    }

    void DrawBox(Canvas c, Box b) {
        var r = b.Bounds();
        var path = Outline(b.Kind, r);
        int k = (int)b.Kind;
        fill.SetStyle(Paint.Style.Fill);
        fill.Color = b.WhiteFill ? Color.White : b.Fill != -1 ? Argb(b.Fill) : Of(Style.Fill[k % Style.Fill.Length]);
        c.DrawPath(path, fill);
        bool sel = b == SelectedBox, from = b == ConnectFrom;
        stroke.Color = b == Fault ? Color.Rgb(198, 52, 52) : b == Active ? Color.Rgb(230, 126, 34) : sel || from ? Color.Rgb(18, 107, 99)
            : b.Stroke != -1 ? Argb(b.Stroke) : Of(Style.Line[k % Style.Line.Length]);
        stroke.StrokeWidth = b == Active || b == Fault ? 5 : sel || from ? 4 : 2;
        if (from) stroke.SetPathEffect(new DashPathEffect(new[] { 9f, 6f }, 0));
        c.DrawPath(path, stroke);
        stroke.SetPathEffect(null);
        stroke.StrokeWidth = 1.6f;
        Detail(c, stroke, b.Kind, r);
        if (b.Breakpoint) { fill.Color = Color.Rgb(198, 52, 52); c.DrawCircle(r.X + 6, r.Y + 6, 6, fill); }
        DrawText(c, b, r);
    }

    void DrawText(Canvas c, Box b, SD.RectangleF r) {
        string s = (b.Label ?? "").Trim();
        if (s.Length == 0) return;
        if (s.Length > 400) s = s.Substring(0, 400) + "…";
        var area = Style.TextRect(b.Kind, r);
        int width = Math.Max(10, (int)area.Width);
        float size = b.FontSize > 0 ? b.FontSize : Style.BaseFont(b.Kind);
        text.FakeBoldText = b.Kind != Shape.Note;
        StaticLayout layout = null;
        for (float fs = size; fs >= 8; fs -= 1) {
            text.TextSize = fs;
            layout = StaticLayout.Builder.Obtain(s, 0, s.Length, text, width).SetAlignment(Android.Text.Layout.Alignment.AlignCenter).SetIncludePad(false).Build();
            if (layout.Height <= area.Height) break;
        }
        c.Save();
        c.ClipRect(area.X - 2, area.Y - 2, area.Right + 2, area.Bottom + 2);
        c.Translate(area.X, area.Y + Math.Max(0, (area.Height - layout.Height) / 2));
        layout.Draw(c);
        c.Restore();
    }

    // ---- touch ----------------------------------------------------------------------------------
    Box dragging; float lastX, lastY, downX, downY; bool moved, panning, dragNotified;
    public override bool OnTouchEvent(MotionEvent e) {
        pinch.OnTouchEvent(e);
        gestures.OnTouchEvent(e);
        switch (e.ActionMasked) {
            case MotionEventActions.Down:
                lastX = downX = e.GetX(); lastY = downY = e.GetY(); moved = false; dragNotified = false;
                var hit = HitBox(ToWorld(lastX, lastY));
                dragging = !ReadOnly && hit != null && hit == SelectedBox ? hit : null; // only a selected shape moves, so the chart can be panned over shapes
                panning = dragging == null;
                break;
            case MotionEventActions.PointerDown:
                dragging = null; panning = false; break;
            case MotionEventActions.Move:
                if (pinch.IsInProgress || e.PointerCount > 1) { lastX = e.GetX(); lastY = e.GetY(); break; }
                float dx = e.GetX() - lastX, dy = e.GetY() - lastY;
                if (!moved && Math.Abs(e.GetX() - downX) + Math.Abs(e.GetY() - downY) < 10 * density) break;
                moved = true;
                if (dragging != null) {
                    if (!dragNotified) { BeforeMove?.Invoke(); dragNotified = true; }
                    dragging.X += dx / scale; dragging.Y += dy / scale;
                } else if (panning) { offsetX += dx; offsetY += dy; }
                lastX = e.GetX(); lastY = e.GetY();
                Invalidate();
                break;
            case MotionEventActions.Up:
            case MotionEventActions.Cancel:
                if (dragging != null && moved) {
                    dragging.X = (float)Math.Round(dragging.X / 2) * 2; dragging.Y = (float)Math.Round(dragging.Y / 2) * 2;
                    Moved?.Invoke();
                }
                dragging = null; panning = false; Invalidate();
                break;
        }
        return true;
    }

    class Pinch : ScaleGestureDetector.SimpleOnScaleGestureListener {
        readonly ChartView v;
        public Pinch(ChartView view) { v = view; }
        public override bool OnScale(ScaleGestureDetector d) {
            float next = Math.Max(v.density * 0.15f, Math.Min(v.density * 4f, v.scale * d.ScaleFactor));
            float f = next / v.scale;
            v.offsetX = d.FocusX - (d.FocusX - v.offsetX) * f;
            v.offsetY = d.FocusY - (d.FocusY - v.offsetY) * f;
            v.scale = next; v.Invalidate();
            return true;
        }
    }

    class Taps : GestureDetector.SimpleOnGestureListener {
        readonly ChartView v;
        public Taps(ChartView view) { v = view; }
        public override bool OnDown(MotionEvent e) => true;
        public override bool OnSingleTapConfirmed(MotionEvent e) {
            var p = v.ToWorld(e.GetX(), e.GetY());
            var box = v.HitBox(p);
            if (box != null) { v.BoxTapped?.Invoke(box); return true; }
            var edge = v.HitEdge(p);
            if (edge != null) { v.EdgeTapped?.Invoke(edge); return true; }
            v.EmptyTapped?.Invoke(p);
            return true;
        }
        public override bool OnDoubleTap(MotionEvent e) {
            var p = v.ToWorld(e.GetX(), e.GetY());
            var box = v.HitBox(p);
            if (box != null) v.BoxOpened?.Invoke(box);
            else { var edge = v.HitEdge(p); if (edge != null) v.EdgeTapped?.Invoke(edge); }
            return true;
        }
        public override void OnLongPress(MotionEvent e) {
            if (v.moved) return;
            var p = v.ToWorld(e.GetX(), e.GetY());
            var box = v.HitBox(p);
            if (box != null) v.BoxOpened?.Invoke(box); else v.EmptyHeld?.Invoke(p);
        }
    }
}
}
