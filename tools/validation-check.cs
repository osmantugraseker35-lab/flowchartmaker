using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.IO.Compression;

namespace Akis;
static class ValidationCheck {
    static int passed;
    static void Check(bool ok, string test) {
        if (!ok) throw new Exception(test);
        passed++;
    }
    static void Reject<T>(Action action, string message) where T : Exception {
        try { action(); }
        catch (T ex) { Check(ex.Message.Contains(message), ex.Message); return; }
        throw new Exception("Beklenen hata oluşmadı: " + message);
    }
    static Chart Sample(Shape kind, string id = "", string input = "") {
        var c = new Chart();
        var start = c.Add(Shape.Start, 0, 0, "Başla");
        var b = c.Add(kind, 0, 100, "Adım");
        b.ActionId = id;
        b.Settings = input;
        b.Rule = kind == Shape.Function ? "sonuc" : input;
        c.Link(start, b, "");
        c.Link(b, c.Add(Shape.End, 0, 200, "Bitir"), "");
        return c;
    }
    static Chart Read(string xml, bool draw = false) {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(xml));
        return draw ? Formats.ReadDrawio(stream) : Formats.ReadFprg(stream);
    }
    static Chart Flow(string body) => Read("<flowgorithm><main>" + body + "</main></flowgorithm>");
    static Chart Draw(string extra) => Read("<mxGraphModel><root><mxCell id='a' vertex='1'><mxGeometry width='100' height='60'/></mxCell>" + extra + "</root></mxGraphModel>", true);
    static string Export(string id, string input) => Formats.FprgDocument(Sample(Shape.Function, id, input)).ToString();

    [STAThread]
    static void Main() {
        Check(Export("11", "'42'").Contains("ToReal(&quot;42&quot;)"), "ToReal");
        Check(Export("4", "'izmir'").Contains("ToChar("), "Büyük harf");
        Reject<InvalidDataException>(() => Export("3", ""), "tarih");
        Reject<InvalidDataException>(() => Formats.FprgDocument(Sample(Shape.Process, "", "not an assignment")), "Geçersiz işlem");
        Reject<InvalidDataException>(() => Flow("<unknown/>"), "unknown");
        Reject<InvalidDataException>(() => Flow("<call expression='Missing()'/>"), "Missing");
        Reject<InvalidDataException>(() => Formats.FprgDocument(Sample(Shape.Delay)), "gecikmesi");

        var c = Sample(Shape.Process, "", "x = 1");
        c.Link(c.Boxes[1], c.Boxes[0], "");
        Check(Engine.Problems(c).Any(i => !i.Warning && i.Text.Contains("ok gelmemeli")), "Başlangıç");
        Reject<FormatException>(() => new Engine(c), "ok gelmemeli");
        Reject<InvalidDataException>(() => Formats.FprgDocument(c), "ok gelmemeli");

        const string helper = "<function name='Helper'><body><comment text='helper'/></body></function>";
        const string legacy = "<main><comment text='legacy'/></main>";
        const string main = "<function name='Main'><body><comment text='modern'/></body></function>";
        foreach (var (xml, expected) in new[] { (helper, "helper"), (helper + legacy, "legacy"), (helper + legacy + main, "modern") })
            Check(Read("<flowgorithm>" + xml + "</flowgorithm>").Boxes.Single(b => b.Kind == Shape.Note).Label == expected, expected);
        var callChart = Read("<flowgorithm>" +
            "<function name='Helper' type='None' variable=''><parameters/><body><comment text='called'/></body></function>" +
            "<function name='Main' type='None' variable=''><parameters/><body><call expression='Helper()'/></body></function>" +
            "</flowgorithm>");
        Check(callChart.Boxes.Any(b => b.Kind == Shape.Note && b.Label == "called"), "standalone user-function call");

        Check(Draw("").Boxes.Count == 1, "draw.io");
        Reject<InvalidDataException>(() => Draw("<mxCell id='a'/>"), "yinelenen");
        foreach (var ends in new[] { "source='a' target='a'", "source='a' target='b'", "target='a'", "source='a'" })
            Reject<InvalidDataException>(() => Draw("<mxCell id='e' edge='1' " + ends + "/>"), "geçersiz ok");
        string deep = "<mxGraphModel>" + string.Concat(Enumerable.Repeat("<x>", 401)) + "v" + string.Concat(Enumerable.Repeat("</x>", 401)) + "</mxGraphModel>";
        using (var compressed = new MemoryStream()) {
            using (var deflate = new DeflateStream(compressed, CompressionMode.Compress, true)) {
                byte[] bytes = Encoding.UTF8.GetBytes(Uri.EscapeDataString(deep)); deflate.Write(bytes, 0, bytes.Length);
            }
            Reject<InvalidDataException>(() => Draw("<diagram>" + Convert.ToBase64String(compressed.ToArray()) + "</diagram>"), "400 düzey");
        }

        var nums = new Dictionary<string, double>();
        var texts = new Dictionary<string, string>();
        foreach (var (s, expected) in new[] { ("DOĞRU", true), ("Doğru", true), ("YANLIŞ", false) }) {
            Check(Engine.ReadBoolean(s, out var result) && result == expected, s);
            Check(Arithmetic.Compare(s, nums) == expected, s);
            Check(Arithmetic.Value(s, nums) == (expected ? 1 : 0), s);
        }
        void Run(string id, string input) => LessonExamples.Function(Sample(Shape.Function, id, input).Boxes[1], nums, texts);
        Run("4", "'izmir'");
        Check(texts["sonuc"] == "İZMİR", "Tek tırnak");
        Run("5", "''");
        Check(nums["sonuc"] == 0, "Boş metin");
        foreach (var id in new[] { "4", "5", "11" }) {
            Reject<FormatException>(() => Run(id, " "), "girdileri eksik");
            Reject<InvalidDataException>(() => Export(id, " "), "girdileri eksik");
        }
        var array = Sample(Shape.Function, "5", "ad[0]");
        array.Boxes[0].Settings = "ad[2]=\"\"";
        Check(Formats.FprgDocument(array).ToString().Contains("Len(ad[0])"), "Len(ad[0])");
        Console.WriteLine("PASS " + passed);
        EditorCheck.Run();
        RoundTripCheck.Run();
    }
}
