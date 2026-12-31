using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace Akis {
// Windows drawing (GDI+) of the shapes; sizes, colours and names are in Model.cs, shared with the Linux version.
static partial class Style {
    public static Font Font(float size, bool bold = false) {
        return new Font("Segoe UI", size, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);
    }

    public static GraphicsPath Path(Shape shape, RectangleF r) {
        var p = new GraphicsPath(); float x = r.X, y = r.Y, w = r.Width, h = r.Height;
        if (!(w >= 0.01f && h >= 0.01f)) { p.AddRectangle(new RectangleF(x, y, Math.Max(w, 0.01f), Math.Max(h, 0.01f))); return p; } // an arc this small (or NaN) throws in GDI+: a dot instead
        if (shape == Shape.Decision) p.AddPolygon(new[] { new PointF(x + w / 2, y), new PointF(r.Right, y + h / 2), new PointF(x + w / 2, r.Bottom), new PointF(x, y + h / 2) });
        else if (shape == Shape.Data) p.AddPolygon(new[] { new PointF(x + w * .14f, y), new PointF(r.Right, y), new PointF(r.Right - w * .14f, r.Bottom), new PointF(x, r.Bottom) });
        else if (shape == Shape.Connector) p.AddEllipse(r);
        else if (shape == Shape.Database) {
            p.AddArc(x, y, w, h * .31f, 180, 180);
            p.AddLine(r.Right, y + h * .155f, r.Right, r.Bottom - h * .155f);
            p.AddArc(x, r.Bottom - h * .31f, w, h * .31f, 0, 180);
            p.CloseFigure();
        } else if (shape == Shape.Document) {
            p.AddLines(new[] { new PointF(x, r.Bottom - h * .14f), new PointF(x, y), new PointF(r.Right, y), new PointF(r.Right, r.Bottom - h * .14f) });
            p.AddBezier(r.Right, r.Bottom - h * .14f, x + w * .65f, y + h * .48f, x + w * .35f, y + h * 1.21f, x, r.Bottom - h * .14f);
            p.CloseFigure();
        } else if (shape == Shape.Delay) {
            float cap=Math.Min(h,w*.8f);
            p.AddLine(x, y, x + w - cap / 2, y);
            p.AddArc(r.Right - Math.Min(h,w*.8f), y, Math.Min(h,w*.8f), h, 270, 180);
            p.AddLine(r.Right - Math.Min(h,w*.8f)/2, r.Bottom, x, r.Bottom);
            p.CloseFigure();
        } else if (shape == Shape.ManualInput) p.AddPolygon(new[] { new PointF(x, y + h * .27f), new PointF(r.Right, y), new PointF(r.Right, r.Bottom), new PointF(x, r.Bottom) });
        else if (shape == Shape.Display) {
            p.AddLines(new[] { new PointF(x, y + h / 2), new PointF(x + w * .12f, y), new PointF(r.Right - Math.Min(h,w*.8f)/2, y) });
            p.AddArc(r.Right - Math.Min(h,w*.8f), y, Math.Min(h,w*.8f), h, 270, 180);
            p.AddLine(r.Right - Math.Min(h,w*.8f)/2, r.Bottom, x + w * .12f, r.Bottom);
            p.CloseFigure();
        } else if (shape == Shape.Preparation || shape == Shape.Loop) p.AddPolygon(new[] { new PointF(x, y + h / 2), new PointF(x + w * .12f, y), new PointF(r.Right - w * .12f, y), new PointF(r.Right, y + h / 2), new PointF(r.Right - w * .12f, r.Bottom), new PointF(x + w * .12f, r.Bottom) });
        else if (shape == Shape.ManualWork) p.AddPolygon(new[] { new PointF(x, y), new PointF(r.Right, y), new PointF(r.Right - w * .15f, r.Bottom), new PointF(x + w * .15f, r.Bottom) });
        else if (shape == Shape.OffPage) p.AddPolygon(new[] { new PointF(x, y), new PointF(r.Right, y), new PointF(r.Right, r.Bottom - h * .26f), new PointF(x + w / 2, r.Bottom), new PointF(x, r.Bottom - h * .26f) });
        else if (shape == Shape.Note) {
            float f = Math.Min(18, h * .28f);
            p.AddPolygon(new[] { new PointF(x, y), new PointF(r.Right - f, y), new PointF(r.Right, y + f), new PointF(r.Right, r.Bottom), new PointF(x, r.Bottom) });
        } else if (shape == Shape.Subprocess) p.AddRectangle(r);
        else {
            float d = (shape == Shape.Terminal || shape == Shape.Start || shape == Shape.End) ? Math.Min(w,h) : Math.Min(w, Math.Min(12, h * .3f));
            p.AddArc(x, y, d, d, 180, 90); p.AddArc(r.Right - d, y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(x, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
        }
        return p;
    }

    public static void Detail(Graphics g, Pen pen, Shape shape, RectangleF r) {
        float pad = r.Width * .085f;
        if (shape == Shape.Subprocess) { g.DrawLine(pen, r.X + pad, r.Y, r.X + pad, r.Bottom); g.DrawLine(pen, r.Right - pad, r.Y, r.Right - pad, r.Bottom); }
        if (shape == Shape.Function) { g.DrawLine(pen,r.X+pad,r.Y,r.X+pad,r.Bottom); g.DrawLine(pen,r.Right-pad,r.Y,r.Right-pad,r.Bottom); }
        if (shape == Shape.Window) { float header=Math.Min(r.Height*.22f,14);g.DrawLine(pen,r.X,r.Y+header,r.Right,r.Y+header); }
        if (shape == Shape.Database) g.DrawArc(pen, r.X, r.Y, r.Width, r.Height * .31f, 0, 180);
        if (shape == Shape.Note) { float f = Math.Min(18, r.Height * .28f); g.DrawLine(pen, r.Right - f, r.Y, r.Right - f, r.Y + f); g.DrawLine(pen, r.Right - f, r.Y + f, r.Right, r.Y + f); }
    }


    public static Font Fit(Graphics g, string text, Shape k, RectangleF area, float overrideSize) {
        float size = overrideSize > 0 ? overrideSize : BaseFont(k);
        bool bold = k != Shape.Note;
        float limit = overrideSize > 0 ? Math.Min(9, overrideSize) : 9;
        for (float s = size; s >= limit; s -= .5f) {
            using (var f = Font(s, bold)) {
                SizeF m = g.MeasureString(text, f, new SizeF(Math.Max(8, area.Width), 4000));
                if (m.Height <= area.Height && m.Width <= area.Width + 1) return Font(s, bold);
            }
        }
        return Font(limit, bold);
    }


    public static StringFormat Center() {
        return new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter };
    }
}
}
