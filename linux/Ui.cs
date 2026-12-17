using System;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace Akis;

// Small building blocks for the Linux windows: captions, buttons, a dialog shell and message boxes.
static class Ui {
    public static readonly Color Dark = Color.FromRgb(28, 49, 51), Light = Color.FromRgb(239, 242, 252), Mint = Color.FromRgb(133, 239, 208), Slate = Color.FromRgb(52, 78, 78);
    public static readonly IBrush InkBrush = new SolidColorBrush(Shapes.C(Style.Ink)), MutedBrush = new SolidColorBrush(Shapes.C(Style.Muted)), ErrorBrush = new SolidColorBrush(Color.FromRgb(178, 34, 34));

    public static TextBlock Caption(string text, double size = 13, bool bold = true, IBrush brush = null) =>
        new() { Text = text, FontSize = size, FontWeight = bold ? FontWeight.Bold : FontWeight.Normal, Foreground = brush ?? MutedBrush, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 3) };
    public static Button Btn(string text, Action click, Color? bg = null, Color? fg = null, string tip = null) {
        var b = new Button { Content = text, Background = new SolidColorBrush(bg ?? Light), Foreground = new SolidColorBrush(fg ?? Shapes.C(Style.Ink)), Padding = new Thickness(12, 6), Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center, Cursor = new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.Hand) };
        if (tip != null) ToolTip.SetTip(b, tip);
        if (click != null) b.Click += (_, _) => click();
        return b;
    }
    public static TextBox Field(string text, bool multiline = false, double height = 0) {
        var t = new TextBox { Text = text ?? "", FontSize = 14, AcceptsReturn = multiline, TextWrapping = multiline ? TextWrapping.Wrap : TextWrapping.NoWrap };
        if (height > 0) t.Height = height;
        return t;
    }
    public static string Same(string s) => (s ?? "").Replace("\r\n", "\n");

    // A fixed-width dialog: a scrolling body and a right-aligned button row.
    public static Window Dialog(string title, Control body, StackPanel buttons, double width = 470) {
        var shell = new DockPanel { Margin = new Thickness(16) };
        buttons.Orientation = Orientation.Horizontal; buttons.HorizontalAlignment = HorizontalAlignment.Right; buttons.Margin = new Thickness(0, 12, 0, 0);
        DockPanel.SetDock(buttons, Dock.Bottom); shell.Children.Add(buttons);
        shell.Children.Add(new ScrollViewer { Content = body, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled });
        return new Window { Title = title, Width = width, SizeToContent = SizeToContent.Height, MaxHeight = 760, CanResize = false, WindowStartupLocation = WindowStartupLocation.CenterOwner, Background = Brushes.White, Content = shell, ShowInTaskbar = false };
    }

    public static async Task Message(Window owner, string text, string title = "flowchartmakerots") {
        var ok = Btn("Tamam", null, Mint, Dark);
        var w = Dialog(title, new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, FontSize = 14, Foreground = InkBrush }, new StackPanel { Children = { ok } }, 420);
        ok.Click += (_, _) => w.Close();
        ok.IsDefault = true;
        await w.ShowDialog(owner);
    }
    // Returns true (Evet), false (Hayır) or null (Vazgeç).
    public static async Task<bool?> Ask(Window owner, string text, string title = "flowchartmakerots") {
        bool? result = null;
        var yes = Btn("Evet", null, Mint, Dark); var no = Btn("Hayır", null); var cancel = Btn("Vazgeç", null);
        var w = Dialog(title, new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, FontSize = 14, Foreground = InkBrush }, new StackPanel { Children = { yes, no, cancel } }, 420);
        yes.Click += (_, _) => { result = true; w.Close(); }; no.Click += (_, _) => { result = false; w.Close(); }; cancel.Click += (_, _) => w.Close();
        yes.IsDefault = true; cancel.IsCancel = true;
        await w.ShowDialog(owner);
        return result;
    }
}

// A small picture of a shape for the palette.
class Glyph : Control {
    readonly Shape kind;
    public Glyph(Shape k) { kind = k; Width = 34; Height = 24; }
    public override void Render(DrawingContext g) {
        var r = new Rect(2, 3, 30, 18);
        if (kind == Shape.Connector) r = new Rect(8, 2, 20, 20);
        if (kind == Shape.Decision) r = new Rect(2, 1, 30, 22);
        var pen = new Pen(new SolidColorBrush(Shapes.C(Style.Line[(int)kind])), 1.4);
        g.DrawGeometry(new SolidColorBrush(Shapes.C(Style.Fill[(int)kind])), pen, Shapes.Outline(kind, r));
        Shapes.Detail(g, pen, kind, r);
    }
}
