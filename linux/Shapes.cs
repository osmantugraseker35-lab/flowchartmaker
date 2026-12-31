using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Avalonia;
using Avalonia.Media;
using SD = System.Drawing;

namespace Akis;

// Shape outlines, arrow routes and colours for the Linux version: the same geometry the Windows version draws with GDI+.
static class Shapes {
    public static readonly FontFamily Family = new("fonts:Inter#Inter, $Default");
    public static Typeface Face(bool bold) => new(Family, FontStyle.Normal, bold ? FontWeight.Bold : FontWeight.Normal);

    public static Color C(SD.Color c) => Color.FromArgb(c.A, c.R, c.G, c.B);
    public static Color C(int argb) => C(SD.Color.FromArgb(argb));
    public static Rect R(SD.RectangleF r) => new(r.X, r.Y, Math.Max(0, r.Width), Math.Max(0, r.Height));
    public static Point P(SD.PointF p) => new(p.X, p.Y);

    public static Color FillOf(Box b, bool dark) => C(ThemeColors.Fill((b.Fill != -1 || b.WhiteFill) ? SD.Color.FromArgb(b.Fill) : Style.Fill[(int)b.Kind], dark));
    public static Color LineOf(Box b, bool dark) => C(ThemeColors.Line(b.Stroke != -1 ? SD.Color.FromArgb(b.Stroke) : Style.Line[(int)b.Kind], dark));

    static Point Arc(double cx, double cy, double rx, double ry, double degrees) {
        double a = degrees * Math.PI / 180;
        return new Point(cx + rx * Math.Cos(a), cy + ry * Math.Sin(a));
    }
    // GDI+ AddArc(x, y, w, h, start, sweep) as a path segment that starts where the path already is.
    static void ArcTo(StreamGeometryContext g, double x, double y, double w, double h, double start, double sweep) {
        double cx = x + w / 2, cy = y + h / 2;
        g.ArcTo(Arc(cx, cy, w / 2, h / 2, start + sweep), new Size(w / 2, h / 2), 0, Math.Abs(sweep) > 180,
            sweep >= 0 ? SweepDirection.Clockwise : SweepDirection.CounterClockwise);
    }
    static Geometry Polygon(params Point[] pts) {
        var geo = new StreamGeometry();
        using (var g = geo.Open()) {
            g.BeginFigure(pts[0], true);
            foreach (var p in pts.Skip(1)) g.LineTo(p);
            g.EndFigure(true);
        }
        return geo;
    }

    public static Geometry Outline(Shape shape, Rect r) {
        double x = r.X, y = r.Y, w = r.Width, h = r.Height, right = r.Right, bottom = r.Bottom;
        if (!(w >= 0.01 && h >= 0.01)) return new RectangleGeometry(new Rect(x, y, Math.Max(w, .01), Math.Max(h, .01)));
        switch (shape) {
            case Shape.Decision: return Polygon(new(x + w / 2, y), new(right, y + h / 2), new(x + w / 2, bottom), new(x, y + h / 2));
            case Shape.Data: return Polygon(new(x + w * .14, y), new(right, y), new(right - w * .14, bottom), new(x, bottom));
            case Shape.Connector: return new EllipseGeometry(r);
            case Shape.ManualInput: return Polygon(new(x, y + h * .27), new(right, y), new(right, bottom), new(x, bottom));
            case Shape.Preparation: case Shape.Loop:
                return Polygon(new(x, y + h / 2), new(x + w * .12, y), new(right - w * .12, y), new(right, y + h / 2), new(right - w * .12, bottom), new(x + w * .12, bottom));
            case Shape.ManualWork: return Polygon(new(x, y), new(right, y), new(right - w * .15, bottom), new(x + w * .15, bottom));
            case Shape.OffPage: return Polygon(new(x, y), new(right, y), new(right, bottom - h * .26), new(x + w / 2, bottom), new(x, bottom - h * .26));
            case Shape.Subprocess: return new RectangleGeometry(r);
            case Shape.Note: { double f = Math.Min(18, h * .28); return Polygon(new(x, y), new(right - f, y), new(right, y + f), new(right, bottom), new(x, bottom)); }
        }
        var geo = new StreamGeometry();
        using (var g = geo.Open()) {
            if (shape == Shape.Database) {
                g.BeginFigure(new(x, y + h * .155), true);
                ArcTo(g, x, y, w, h * .31, 180, 180);
                g.LineTo(new(right, bottom - h * .155));
                ArcTo(g, x, bottom - h * .31, w, h * .31, 0, 180);
                g.EndFigure(true);
            } else if (shape == Shape.Document) {
                g.BeginFigure(new(x, bottom - h * .14), true);
                g.LineTo(new(x, y)); g.LineTo(new(right, y)); g.LineTo(new(right, bottom - h * .14));
                g.CubicBezierTo(new(x + w * .65, y + h * .48), new(x + w * .35, y + h * 1.21), new(x, bottom - h * .14));
                g.EndFigure(true);
            } else if (shape == Shape.Delay || shape == Shape.Display) {
                double cap = Math.Min(h, w * .8);
                if (shape == Shape.Delay) { g.BeginFigure(new(x, y), true); g.LineTo(new(x + w - cap / 2, y)); }
                else { g.BeginFigure(new(x, y + h / 2), true); g.LineTo(new(x + w * .12, y)); g.LineTo(new(right - cap / 2, y)); }
                ArcTo(g, right - cap, y, cap, h, 270, 180);
                g.LineTo(new(shape == Shape.Delay ? x : x + w * .12, bottom));
                g.EndFigure(true);
            } else {
                double d = (shape == Shape.Terminal || shape == Shape.Start || shape == Shape.End) ? Math.Min(w, h) : Math.Min(w, Math.Min(12, h * .3));
                g.BeginFigure(new(x, y + d / 2), true);
                ArcTo(g, x, y, d, d, 180, 90);
                g.LineTo(new(right - d / 2, y));
                ArcTo(g, right - d, y, d, d, 270, 90);
                g.LineTo(new(right, bottom - d / 2));
                ArcTo(g, right - d, bottom - d, d, d, 0, 90);
                g.LineTo(new(x + d / 2, bottom));
                ArcTo(g, x, bottom - d, d, d, 90, 90);
                g.EndFigure(true);
            }
        }
        return geo;
    }

    // The extra lines inside some shapes: the double sides of a subprocess, the title bar of a window...
    public static void Detail(DrawingContext g, IPen pen, Shape shape, Rect r) {
        double pad = r.Width * .085;
        if (shape == Shape.Subprocess || shape == Shape.Function) {
            g.DrawLine(pen, new(r.X + pad, r.Y), new(r.X + pad, r.Bottom));
            g.DrawLine(pen, new(r.Right - pad, r.Y), new(r.Right - pad, r.Bottom));
        }
        if (shape == Shape.Window) { double header = Math.Min(r.Height * .22, 14); g.DrawLine(pen, new(r.X, r.Y + header), new(r.Right, r.Y + header)); }
        if (shape == Shape.Database) {
            var geo = new StreamGeometry();
            using (var c = geo.Open()) { c.BeginFigure(new(r.Right, r.Y + r.Height * .155), false); ArcTo(c, r.X, r.Y, r.Width, r.Height * .31, 0, 180); c.EndFigure(false); }
            g.DrawGeometry(null, pen, geo);
        }
        if (shape == Shape.Note) {
            double f = Math.Min(18, r.Height * .28);
            g.DrawLine(pen, new(r.Right - f, r.Y), new(r.Right - f, r.Y + f));
            g.DrawLine(pen, new(r.Right - f, r.Y + f), new(r.Right, r.Y + f));
        }
    }

    public static FormattedText Text(string text, double size, bool bold, IBrush brush, double width, double height) {
        var t = new FormattedText(text ?? "", CultureInfo.GetCultureInfo("tr-TR"), FlowDirection.LeftToRight, Face(bold), size, brush) {
            TextAlignment = TextAlignment.Center, MaxTextWidth = Math.Max(8, width), Trimming = TextTrimming.CharacterEllipsis
        };
        if (height > 0) t.MaxTextHeight = Math.Max(size * 1.4, height);
        return t;
    }
    // The largest size from the shape's own down to 9 that fits the text area, as the Windows version does.
    public static FormattedText Fit(string text, Box b, Rect area, IBrush brush) {
        double size = b.FontSize > 0 ? b.FontSize : Style.BaseFont(b.Kind), limit = b.FontSize > 0 ? Math.Min(9, b.FontSize) : 9;
        bool bold = b.Kind != Shape.Note;
        for (double s = size; s >= limit; s -= .5) {
            var t = Text(text, s, bold, brush, area.Width, 0);
            if (t.Height <= area.Height && t.WidthIncludingTrailingWhitespace <= area.Width + 1) return Text(text, s, bold, brush, area.Width, area.Height);
        }
        return Text(text, limit, bold, brush, area.Width, area.Height);
    }
    public static void DrawCentered(DrawingContext g, FormattedText t, Rect area) {
        g.DrawText(t, new Point(area.X + (area.Width - t.MaxTextWidth) / 2, area.Y + (area.Height - t.Height) / 2));
    }

    public static string Caption(Box b) => b.Kind == Shape.Delay ? b.Label + "\n" + Engine.Number(b.DelaySeconds) + Lang.Pick(" sn", " s") : b.Label;

    // ---- arrows: the same routes as the Windows version
    public static Point Boundary(Shape kind, Rect from, Rect to) {
        double cx = from.Center.X, cy = from.Center.Y, dx = to.Center.X - cx, dy = to.Center.Y - cy;
        double dist = Math.Sqrt(dx * dx + dy * dy);
        if (dist < .001) return new Point(cx, cy);
        dx /= dist; dy /= dist; double low = 0, high = Math.Max(from.Width, from.Height) * 1.4;
        var p = Outline(kind, from);
        for (int i = 0; i < 16; i++) { double m = (low + high) / 2; if (p.FillContains(new Point(cx + dx * m, cy + dy * m))) low = m; else high = m; }
        return new Point(cx + dx * low, cy + dy * low);
    }
    public static Point[] Route(Chart doc, Edge e, Dictionary<string, Box> map) {
        if (!map.TryGetValue(e.From ?? "", out var a) || !map.TryGetValue(e.To ?? "", out var b)) return null;
        Rect ra = R(a.Bounds()), rb = R(b.Bounds());
        if (!(doc.OrthogonalArrows ?? e.Ortho)) return new[] { Boundary(a.Kind, ra, rb), Boundary(b.Kind, rb, ra) };
        double acx = ra.Center.X, acy = ra.Center.Y, bcx = rb.Center.X, bcy = rb.Center.Y;
        bool gapX = rb.Left >= ra.Right + 8 || ra.Left >= rb.Right + 8, gapY = rb.Top >= ra.Bottom + 8 || ra.Top >= rb.Bottom + 8;
        bool vertical = gapY && !gapX ? true : gapX && !gapY ? false : Math.Abs(bcy - acy) >= Math.Abs(bcx - acx);
        Point[] pts;
        if (vertical) {
            double sy = bcy > acy ? ra.Bottom : ra.Top, ey = bcy > acy ? rb.Top : rb.Bottom, my = (sy + ey) / 2;
            pts = new Point[] { new(acx, sy), new(acx, my), new(bcx, my), new(bcx, ey) };
        } else {
            double sx = bcx > acx ? ra.Right : ra.Left, ex = bcx > acx ? rb.Left : rb.Right, mx = (sx + ex) / 2;
            pts = new Point[] { new(sx, acy), new(mx, acy), new(mx, bcy), new(ex, bcy) };
        }
        var route = pts.Where((p, i) => i == 0 || p != pts[i - 1]).ToArray();
        return route.Length > 1 ? route : null;
    }
    public static double Distance(Point p, Point a, Point b) {
        double dx = b.X - a.X, dy = b.Y - a.Y, d = dx * dx + dy * dy;
        double t = d == 0 ? 0 : Math.Max(0, Math.Min(1, ((p.X - a.X) * dx + (p.Y - a.Y) * dy) / d));
        double x = p.X - a.X - t * dx, y = p.Y - a.Y - t * dy; return Math.Sqrt(x * x + y * y);
    }
    public static double Distance(Point p, Point[] pts) {
        double best = double.MaxValue;
        for (int i = 0; i + 1 < pts.Length; i++) best = Math.Min(best, Distance(p, pts[i], pts[i + 1]));
        return best;
    }
    static Point LabelAnchor(Point[] pts) {
        double total = 0; for (int i = 0; i + 1 < pts.Length; i++) total += Point.Distance(pts[i], pts[i + 1]);
        double walk = 0;
        for (int i = 0; i + 1 < pts.Length; i++) {
            double len = Point.Distance(pts[i], pts[i + 1]);
            if (walk + len >= total / 2 && len > 0) { double t = (total / 2 - walk) / len; return pts[i] + (pts[i + 1] - pts[i]) * t; }
            walk += len;
        }
        return pts[^1];
    }
    public static Rect LabelBounds(Point[] points, Size size) {
        var anchor = LabelAnchor(points);
        int segment = 0; double nearest = double.MaxValue;
        for (int i = 0; i < points.Length - 1; i++) { double d = Distance(anchor, points[i], points[i + 1]); if (d < nearest) { nearest = d; segment = i; } }
        double dx = points[segment + 1].X - points[segment].X, dy = points[segment + 1].Y - points[segment].Y, length = Math.Sqrt(dx * dx + dy * dy);
        double nx = length < .001 ? 0 : -dy / length, ny = length < .001 ? -1 : dx / length;
        if (ny > 0 || (Math.Abs(ny) < .001 && nx < 0)) { nx = -nx; ny = -ny; }
        double offset = Math.Abs(nx) * size.Width / 2 + Math.Abs(ny) * size.Height / 2 + 7;
        return new Rect(anchor.X + nx * offset - size.Width / 2, anchor.Y + ny * offset - size.Height / 2, size.Width, size.Height);
    }
}
