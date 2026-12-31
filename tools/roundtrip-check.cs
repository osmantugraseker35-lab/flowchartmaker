using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace Akis;

static class RoundTripCheck {
    static Chart Make(string settings, string rule, string output, Shape kind = Shape.Process,
                      string action = "", string args = "") {
        var chart = new Chart();
        var previous = chart.Add(Shape.Start, 0, 0, "Başla");
        previous.Settings = settings;
        if (rule != null) {
            var step = chart.Add(kind, 0, 100, kind.ToString());
            step.Rule = rule;
            step.ActionId = action;
            step.Settings = args;
            chart.Link(previous, step, "");
            previous = step;
        }
        var display = chart.Add(Shape.Display, 0, 200, "Çıktı");
        display.Rule = output;
        chart.Link(previous, display, "");
        chart.Link(display, chart.Add(Shape.End, 0, 300, "Son"), "");
        return chart;
    }

    static string Execute(Chart chart, string input = "") {
        var problem = Engine.Problems(chart).FirstOrDefault(issue => !issue.Warning);
        if (problem != null) throw new InvalidDataException(problem.Text);
        var engine = new Engine(chart);
        while (!engine.Finished) {
            if (engine.Steps >= 5000) throw new Exception("Adım sınırı aşıldı.");
            engine.Step(engine.Input ? input : null);
        }
        return engine.LatestOutput;
    }

    static Chart Reload(Chart chart, string format) {
        using var stream = new MemoryStream();
        switch (format) {
            case ".akis": stream.Write(chart.ToBytes()); break;
            case ".json": Formats.WriteJson(chart, stream); break;
            case ".drawio": Formats.WriteDrawio(chart, stream); break;
            case ".fprg": stream.Write(Encoding.UTF8.GetBytes(Formats.FprgDocument(chart).ToString())); break;
            default: throw new ArgumentException(format);
        }
        stream.Position = 0;
        Chart copy = format switch {
            ".akis" => Chart.Read(stream),
            ".json" => Formats.ReadJson(stream),
            ".drawio" => Formats.ReadDrawio(stream),
            _ => Formats.ReadFprg(stream)
        };
        copy.Sanitize();
        copy.Validate();
        return copy;
    }

    static void Expect(string actual, string expected, string description) {
        if (actual != expected)
            throw new Exception($"{description} | beklenen [{expected}], sonuç [{actual}]");
    }

    static readonly string[] FormatsToCheck = { ".akis", ".json", ".drawio", ".fprg" };

    static void Compare(Chart chart, string expected, string description) {
        foreach (var format in FormatsToCheck) {
            try {
                Expect(Execute(Reload(chart, format)), expected, description);
            } catch (Exception ex) {
                throw new Exception($"{format} | {description}", ex);
            }
        }
    }

    static void Regressions() {
        foreach (var raw in new[] { "9007199254740991", "-9007199254740991", "1000000000000001" })
            Expect(Execute(Chart.Example(), raw), Lang.Pick("Tek", "Odd"), raw);
        Expect(Execute(Chart.Example(), "9007199254740990"), Lang.Pick("Çift", "Even"), "Çift sayı");
        foreach (var raw in new[] { "9007199254740992", "-9007199254740992", "1,00000000000000001" }) {
            try { Execute(Chart.Example(), raw); }
            catch (FormatException ex) when (ex.Message.Contains(Engine.IntegerInputHint)) { continue; }
            throw new Exception("Geçersiz tam sayı kabul edildi: " + raw);
        }

        var freeInput = Make("", "x", "{x}", Shape.Data, "number");
        string largest = "17976931348623157" + new string('0', 292);
        Expect(Execute(freeInput, largest), "1,7976931348623157E+308", "Sonlu sayı");
        if (Engine.ReadNumber(new string('9', 309), out _)) throw new Exception("Sayı aralığı aşıldı.");

        void Test(Chart chart, string expected) {
            Expect(Execute(chart), expected, chart.Boxes[^2].Rule);
            Compare(chart, expected, chart.Boxes[^2].Rule);
        }
        Test(Make("Liste[2]", "liste[0]=3", "{Size(Liste)}"), "2");
        Test(Make("sayi=42;kayit=\"eski\"", "", "{kayit}", Shape.Database, "store"), "42");
        Test(Make("", "a[100]=9", "{a[100]}"), "9");
        Test(Make("ad=\"Ada\"", "r", "{r}", Shape.Function, "8", "Len(ad);1;2"), "1; 2; 3");
        Test(Make("", "s=\"Sonuç: \" & true", "{s}"), "Sonuç: true");
        Test(Make("", "s=\"Model \" + '24\"'", "{s}"), "Model 24\"");
        Test(Make("", "s=ToString(doğru)", "{s}"), "true");
        Test(Make("", "s=\"Size(liste)\"", "{s}"), "Size(liste)");
        Test(Make("ad=\"Ada\"", null, "Ad = {(ad)} - {1}"), "Ad = Ada - 1");

        Chart Flow(string body) {
            using var data = new MemoryStream(Encoding.UTF8.GetBytes("<flowgorithm><main>" + body + "</main></flowgorithm>"));
            return Formats.ReadFprg(data);
        }
        Test(Make("", "x=2^53-1", "{x}"), "9007199254740991");
        Test(Make("", "x=-(2^53)+1", "{x}"), "-9007199254740991");
        Test(Make("", null, "{(true)} / {((false))}"), "true / false");
        Test(Make("", "s=ToString(((doğru)))", "{s}"), "true");
        Test(Make("ok:Boolean=true", null, "D = {(ok)} * 2"), "D = true * 2");
        Test(Make("x=3", null, "D = {(ToFixed(x,2))} * 2"), "D = 3,00 * 2");
        var nested = Flow("<if expression='True'><then><declare name='x' type='Integer' array='False' size=''/>" +
                          "<assign variable='x' expression='5/2'/><output expression='x' newline='True'/></then><else/></if>");
        Test(nested, "2");
        foreach (var n in new[] { "3", "0" }) {
            var array = Flow("<declare name='n' type='Integer' array='False' size=''/>" +
                             $"<assign variable='n' expression='{n}'/><declare name='a' type='Integer' array='True' size='n'/>" +
                             "<output expression='Size(a)' newline='True'/>");
            Test(array, n);
        }

        var example = Chart.Example();
        foreach (var edge in example.Out(example.Boxes.Single(box => box.Kind == Shape.Decision)))
            edge.Label = edge.Label == Lang.Pick("Evet", "Yes") ? "DOĞRU" : "YANLIŞ";
        foreach (var format in new[] { ".json", ".drawio" }) {
            var copy = Reload(example, format);
            Expect(Execute(copy, "3"), Lang.Pick("Tek", "Odd"), format);
            Expect(Execute(copy, "4"), Lang.Pick("Çift", "Even"), format);
        }

        var loop = new Chart();
        var start = loop.Add(Shape.Start, 0, 0, "Başla");
        start.Settings = "i=0";
        var terminal = loop.Add(Shape.Terminal, 0, 100, "Başla / Bitir");
        var step = loop.Add(Shape.Process, 0, 200, "Artır");
        step.Rule = "i++";
        loop.Link(start, terminal, "");
        loop.Link(terminal, step, "");
        loop.Link(step, terminal, "");
        if (!Engine.Problems(loop).Any(issue => issue.Warning && issue.Text.Contains("döngü")))
            throw new Exception("Çıkışı olmayan döngü için uyarı verilmedi.");
        Console.WriteLine("PASS #5 input, execution and conversion checks");
    }

    static void Matrix() {
        const string settings = "x=4;y=3;ad=\"Ada\";ok:Boolean=true;k[3]=2";
        var expressions = new List<string>();
        int groupCount = 0;
        void Check(string expression, bool display = false) {
            var chart = display ? Make(settings, null, expression) : Make(settings, "z=" + expression, "{z}");
            string native;
            // Some generated operand combinations are invalid before export.
            // Lock the exact sequence of valid inputs to the pre-fix baseline below.
            try { native = Execute(chart); }
            catch (FormatException) { return; }
            Compare(chart, native, expression);
            expressions.Add(expression);
            groupCount++;
        }
        void Count(string group, int expected) {
            if (groupCount != expected) throw new Exception($"{group}: {groupCount} / {expected}");
            Console.WriteLine($"PASS {group}: {groupCount} x {FormatsToCheck.Length}");
            groupCount = 0;
        }

        var rng = new Random(10554);
        string[] numeric = { "x", "y", "5", "2", "0.5", "k[1]", "(-2.75)", "-3", "0", "Len(ad)", "pi" };
        string[] unary = { "int", "floor", "ceiling", "sqrt", "abs", "log10", "ln", "round", "cos", "sign", "sin", "exp", "ToReal", "Sgn", "asin" };
        string[] binary = { "+", "-", "*", "/", "%", "^" };
        string Value(int depth) {
            if (depth == 0 || rng.Next(6) == 0) return numeric[rng.Next(numeric.Length)];
            return rng.Next(5) switch {
                0 => unary[rng.Next(unary.Length)] + "(" + Value(depth - 1) + ")",
                1 => "round(" + Value(depth - 1) + ", " + rng.Next(-1, 5) + ")",
                _ => "(" + Value(depth - 1) + " " + binary[rng.Next(binary.Length)] + " " + Value(depth - 1) + ")"
            };
        }
        for (int i = 0; i < 1550; i++) Check(Value(2));
        Count("Numeric", 1550);

        string[] words = { "x", "y", "0", "1", "ok", "true", "false", "doğru", "yanlış", "ciftmi(x)", "tekmi(y)",
                           "(x>y)", "(y>x)", "!ok", "(x==4)", "(y==9)", "k[0]", "Len(ad)", "(x>y && ok)" };
        foreach (string a in words)
            foreach (string b in words)
                foreach (string op in new[] { " == ", " != ", " && ", " || ", " < " }) Check(a + op + b);
        Count("Boolean", 1288);

        string[] text = { "\"a\"", "\"\"", "ad", "\" + \"", "\"a'b\"", "\"{}\"", "'a\"b'", "ToString(x)", "ToString(ok)",
                          "ToFixed(x,2)", "Char(ad,1)", "ToChar(65)", "(\"a\" & ad)", "(\"b\"+ad)", "(ad)", "k[1]",
                          "\"-\"", "3+4", "x", "y", "x*2", "true", "false", "ok", "Len(ad)", "ToString(5/2)" };
        foreach (string a in text)
            foreach (string b in text)
                foreach (string op in new[] { " & ", " + " }) Check(a + op + b);
        Count("Text", 1301);

        string[] templates = { "{#}", "Değer = {#} * 2", "Sonuç = {#} - {x}", "{#} + {x}", "Sayısı = {#} = {#}", "{#} TL",
                               "{#} \\+ {x}", "{#} / {x}", "{#} + {#} = {x} + 2", "{#} --", "a={#} {ok}", "{#} [ok]" };
        foreach (string value in text.Concat(words))
            foreach (string template in templates) Check(template.Replace("#", value), true);
        Count("Display", 540);

        var bytes = Encoding.UTF8.GetBytes(string.Join("\n", expressions));
        Expect(Convert.ToHexString(SHA256.HashData(bytes)),
               "F9083D5E97251633E6B2F1CA6B8A1B1C15AC5031FECD7863AFDD9C11CCFD9534", "Test girdileri");
        Console.WriteLine($"PASS {expressions.Count * FormatsToCheck.Length} round trips");
    }


    static void GroupedExpressions() {
        const string settings = "x=3;foo=\"Merhaba\";bar=\"5\";ok:Boolean=true;a[3]:Boolean=true";
        string[] operands = { "x", "x+1", "x*2", "x % 3", "x == 0", "(x == 0)", "true", "(true)", "(foo)", "(x)",
                              "(bar)", "(ok)", "!ok", "(a[0])", "Size(a)", "'Ada'", "('Ada')", "ToString(false)",
                              "ToString(ok)", "ToString(1==2)", "ok and ok", "(x < 4)", "(true and false)", "Size(a)+1",
                              "int(2.5)", "ToFixed(x,2)", "(ToFixed(x,2))", "\"Brace }\"", "'x{y}'", "x>1 && x<5", "(x>1 && x<5)" };
        string[] display = { "{#}", "D = {#} * 2", "D = {#} + {x}", "D = {#} - {x}", "{#} / {#}", "{#} → {#}",
                             "A = {#} = {ok}", "{#}  +  {ok}", "{#} & {foo}" };
        string[] assignment = { "\"test\" & #", "# & \"test\"", "\"test\" + #", "# + \"test\"", "# + #", "ToString(#)",
                                "ToString(#) & \"!\"", "(#) & (x)", "(#) + (foo)", "\"\" & # & \"X\"", "\"a;=\" & #",
                                "\"O'Neil\" + #", "(#) & (ok)", "(#) + (ok)", "#" };
        int count = 0;
        void Check(string value, bool output) {
            var chart = output ? Make(settings, null, value) : Make(settings, "out=" + value, "{out}");
            string result;
            try { result = Execute(chart); }
            catch (FormatException) { return; }
            Compare(chart, result, value);
            count++;
        }
        foreach (var operand in operands) {
            foreach (var template in display) Check(template.Replace("#", operand), true);
            foreach (var template in assignment) Check(template.Replace("#", operand), false);
        }
        if (count != 646) throw new Exception("Parantezli ifade sayısı: " + count);
        Console.WriteLine($"PASS grouped expressions: {count} x {FormatsToCheck.Length}");
    }

    public static void Run() {
        var culture = CultureInfo.CurrentCulture;
        try {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("tr-TR");
            Regressions();
            Matrix();
            GroupedExpressions();
        } finally {
            CultureInfo.CurrentCulture = culture;
        }
    }
}
