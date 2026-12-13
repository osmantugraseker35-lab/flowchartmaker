using System;
using System.Drawing;
using System.Windows.Forms;

namespace Akis;

static class EditorCheck {
    sealed class Canvas : Board {
        public void Press(int x, int y) => OnMouseDown(new MouseEventArgs(MouseButtons.Left, 1, x, y, 0));
        public void Drag(int x, int y) => OnMouseMove(new MouseEventArgs(MouseButtons.Left, 0, x, y, 0));
        public void Release(int x, int y) => OnMouseUp(new MouseEventArgs(MouseButtons.Left, 1, x, y, 0));
        public void ClickAt(int x, int y) { Press(x, y); Release(x, y); }
    }

    public static void Run() {
        using var board = new Canvas { Size = new Size(800, 600), Snap = false };
        board.CreateControl();
        var chart = new Chart();
        var start = chart.Add(Shape.Start, -150, 0, "Kaynak");
        var end = chart.Add(Shape.End, 150, 0, "Hedef");
        start.W = end.W = 160;
        start.H = end.H = 64;
        board.Reset(chart);
        board.ZoomTo(1);
        board.LinkMode(true);
        board.ClickAt(250, 300);
        board.ClickAt(550, 300);
        if (board.Wire == null || chart.Edges.Count != 1) throw new Exception("Ok seçilmedi.");
        board.Remove();
        if (chart.Boxes.Count != 2 || chart.Edges.Count != 0 || board.Wire != null)
            throw new Exception("Delete yalnızca yeni oku silmeli.");
        board.History(true);
        if (board.Doc.Boxes.Count != 2 || board.Doc.Edges.Count != 1)
            throw new Exception("Geri alma oku geri getirmeli.");

        chart = new Chart();
        var box = chart.Add(Shape.Process, 0, 0, "İşlem");
        box.W = 160;
        box.H = 80;
        board.Reset(chart);
        board.ZoomTo(1);
        board.ClickAt(400, 300);
        float right = box.Bounds().Right;
        board.Press(320, 300);
        board.Drag(445, 300);
        board.Release(445, 300);
        if (box.Bounds().Right != right || box.Bounds().Width != 56)
            throw new Exception("Sol kenar sürüklenirken sağ kenar sabit kalmalı.");

        chart = new Chart();
        var edge = chart.Link(chart.Add(Shape.Start, 0, 0, "Başla"), chart.Add(Shape.End, 0, 180, "Bitir"),
                              "Bu işlem başarıyla tamamlandıysa sonraki aşamaya devam et");
        board.Reset(chart);
        var route = board.RouteFor(edge);
        using var bitmap = new Bitmap(1, 1);
        using var graphics = Graphics.FromImage(bitmap);
        using var font = Style.Font(13, true);
        var size = graphics.MeasureString(edge.Label, font);
        var label = Board.EdgeLabelBounds(route, new SizeF(size.Width + 10, size.Height + 4));
        if (!board.DrawingBounds().Contains(label) || !board.DrawingBounds(true).Contains(Svg.LabelRect(route, edge.Label)))
            throw new Exception("Ok etiketi dışa aktarılan alanın dışında kalıyor.");

        chart = new Chart();
        chart.Add(Shape.Process, 0, 0, "Test");
        board.Reset(chart);
        board.SelectAll();
        for (int i = 0; i < 80; i++) board.Nudge(1, 0);
        board.Nudge(0, 0);
        int count = 0;
        while (board.CanUndo) { board.History(true); count++; }
        if (count != 80 || board.Doc.Boxes[0].X != 0)
            throw new Exception("Değişiklik yapmayan işlem geri alma geçmişini daralttı.");
        Console.WriteLine("PASS #5 editor checks");
    }
}
