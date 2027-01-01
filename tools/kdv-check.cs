using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Akis;

// .kdv / .py in both directions, compared with a real Python 3. PYTHON names the interpreter (default "python");
// KDV_SAMPLES may name a folder of extra .py / .kdv programs to try.
static class KdvCheck {
    static int passed;
    static void Check(bool ok, string test) {
        if (!ok) throw new Exception(test);
        passed++;
    }

    static Chart Read(string code) => Kdv.Read(new MemoryStream(Encoding.UTF8.GetBytes(code)));
    static string Write(Chart c) {
        using var s = new MemoryStream();
        Kdv.Write(c, s);
        return Encoding.UTF8.GetString(s.ToArray());
    }

    static string Execute(Chart chart, string[] inputs) {
        var engine = new Engine(chart);
        var lines = new List<string>();
        var queue = new Queue<string>(inputs);
        bool open = false;
        while (!engine.Finished) {
            var box = engine.Current;
            engine.Step(engine.Input ? queue.Dequeue() : null);
            if (box.Kind != Shape.Display && !(box.Kind == Shape.Data && box.DataOutput) && box.ActionId != "message" && box.ActionId != "customMessage") continue;
            if (open) lines[^1] = engine.LatestOutput; else lines.Add(engine.LatestOutput);
            open = box.ActionId == "noNewline";
        }
        return string.Join("\n", lines).TrimEnd('\n');
    }

    const string Runner = @"
import builtins, contextlib, io, json, sys
results = []
for job in json.loads(sys.stdin.buffer.read().decode('utf-8')):
    inputs = iter(job['inputs'])
    builtins.input = lambda prompt='': next(inputs)
    out = io.StringIO()
    try:
        with contextlib.redirect_stdout(out):
            exec(compile(job['code'].encode('utf-8'), 'program', 'exec'), {})
        results.append(out.getvalue())
    except BaseException as e:
        results.append('PYTHON ERROR ' + type(e).__name__ + ': ' + str(e))
    if hasattr(builtins, 'PWNED'):
        sys.exit('code from the chart ran')
sys.stdout.buffer.write(json.dumps(results).encode('utf-8'))
";

    static string interpreter;
    static bool FindPython() {
        interpreter = Environment.GetEnvironmentVariable("PYTHON") ?? "python";
        try {
            using var p = Process.Start(new ProcessStartInfo(interpreter, "-I -c \"import sys; sys.exit(sys.version_info[0] != 3)\"") { UseShellExecute = false, CreateNoWindow = true });
            p.WaitForExit();
            return p.ExitCode == 0;
        } catch (System.ComponentModel.Win32Exception) { return false; }
    }
    static string[] Python(List<(string Code, string[] Inputs)> jobs) {
        string script = Path.Combine(Path.GetTempPath(), "kdv-check-" + Guid.NewGuid().ToString("N") + ".py");
        File.WriteAllText(script, Runner);
        try {
            var info = new ProcessStartInfo(interpreter, "-I \"" + script + "\"") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true, StandardOutputEncoding = Encoding.UTF8 };
            using var p = Process.Start(info);
            var read = p.StandardOutput.ReadToEndAsync();
            var bytes = JsonSerializer.SerializeToUtf8Bytes(jobs.Select(j => new { code = j.Code, inputs = j.Inputs }));
            p.StandardInput.BaseStream.Write(bytes, 0, bytes.Length);
            p.StandardInput.Close();
            if (!p.WaitForExit(120000)) { p.Kill(); throw new Exception("Python did not finish."); }
            if (p.ExitCode != 0) throw new Exception("Python runner failed.");
            return JsonSerializer.Deserialize<string[]>(read.Result).Select(s => s.TrimEnd('\n')).ToArray();
        } finally { File.Delete(script); }
    }
    // Python writes 2.5 and 3.0 where the runner writes 2,5 and 3
    static string AsRunner(string s) => Regex.Replace(s, @"(?<![\d.])-?\d+\.\d+(e[-+]\d+)?", m => Engine.Number(Arithmetic.R(double.Parse(m.Value, CultureInfo.InvariantCulture))));

    // ------------------------------------------------------------------ charts
    // Start → steps → End; "?" rule makes a decision whose two sides meet again
    static Chart Line(params Box[] steps) {
        var c = new Chart();
        var previous = c.Add(Shape.Start, 0, 0, "Başla");
        int y = 0;
        foreach (var step in steps) {
            step.Y = y += 100;
            c.Boxes.Add(step);
            c.Link(previous, step, "");
            previous = step;
        }
        c.Link(previous, c.Add(Shape.End, 0, y + 100, "Son"), "");
        return c;
    }
    static Box Step(Shape kind, string rule, string action = "", string label = "", string settings = "") =>
        new Box { Kind = kind, Rule = rule, ActionId = action, Label = label, Settings = settings };
    static Box Do(string rule) => Step(Shape.Process, rule);
    static Box Show(string rule, string action = "") => Step(Shape.Display, rule, action);
    static Box Ask(string name, string action) => Step(Shape.Data, name, action);

    static Chart Graph(string[] shapes, params string[] arrows) {
        var c = new Chart();
        var boxes = new Dictionary<string, Box> { ["s"] = c.Add(Shape.Start, 0, 0, "Başla"), ["e"] = c.Add(Shape.End, 0, 900, "Son") };
        int y = 0;
        foreach (var shape in shapes) {
            var part = shape.Split('|');
            var b = c.Add(part[1][0] == '?' ? Shape.Decision : part[1][0] == '>' ? Shape.Display : Shape.Process, 0, y += 100, part[1].TrimStart('?', '>'));
            b.Rule = b.Label;
            boxes[part[0]] = b;
        }
        foreach (var arrow in arrows) {
            var part = arrow.Split(' ');
            c.Link(boxes[part[0]], boxes[part[1]], part.Length > 2 ? part[2] : "");
        }
        return c;
    }

    static readonly List<(string Name, Chart Chart, string[] Inputs)> charts = new();

    static void Charts() {
        foreach (var n in new[] { "7", "8", "-3", "0" }) charts.Add(("example " + n, Chart.Example(), new[] { n }));
        foreach (var n in new[] { "3", "2,5", "-4.25", "Ali", "" })
            charts.Add(("auto input " + n, Line(Ask("v", "auto"), Show("girilen: {v}"), Show("{v}")), new[] { n }));
        charts.Add(("number input", Line(Ask("a", ""), Ask("b", "integer"), Do("c = a / b; d = a * b - 0.1; e = c ^ 2"), Show("{c} {d} {e}"), Show("Sonuç = {a} * 2")), new[] { "7,5", "4" }));
        charts.Add(("text input", Line(Ask("ad", "text"), Do("s = \"Merhaba \" + ad & \"!\""), Do("s += 5; s += \" x\""), Do("n = len(s)"), Show("{s} ({n})")), new[] { "Ada \"B\"" }));
        charts.Add(("reserved names", Line(Do("print = 1; class = 2; int = print + class; None = int * 2; Print = print + 1; def_ = 3"), Show("{None} {int} {PRINT} {def_}")), new string[0]));
        charts.Add(("remainders", Line(Do("a = 0 - 7; b = a % 3; c = 7 % (0 - 3); d = a % (0 - 3); e = floor(a / 2); f = a % 2 == 1; g = tekmi(a); h = ciftmi(a)"), Show("{b} {c} {d} {e} {f} {g} {h}")), new string[0]));
        charts.Add(("rounding", Line(Do("a = 0.1 + 0.2; b = a == 0.3; c = 1 / 3 * 3; d = c == 1; e = 10 / 4; f = 6 / 2; g = 2 ^ 10; h = 2 ^ (0 - 2); i = int(7.9); j = abs(0 - 3)"),
            Show("{a} {b} {c} {d} {e} {f} {g} {h} {i} {j} {pi}")), new string[0]));
        charts.Add(("start values", Line(Do("t += ad; n += 1"), Show("{t} {n} {k}")) is var s && Settings(s, "ad=\"x;y\"; t:String; n:Integer=5/2; k=3,5") ? s : null, new string[0]));
        charts.Add(("same line", Line(Show("a", "noNewline"), Show(" b ", "noNewline"), Show("c"), Show("{\"\"}"), Show("d")), new string[0]));
        charts.Add(("literal output", Line(Do("x = 4"), Show("a = {x} - 1"), Show("Oran = 3/4"), Show("\\{x\\} = {x}"), Show("Tel = {x}\\-{x}"), Show("  boşluklu  ")), new string[0]));
        charts.Add(("message actions", Line(Step(Shape.Display, "", "zero"), Step(Shape.Process, "", "store"), Step(Shape.Process, "sayi += 2", "customRule"), Step(Shape.Process, "", "read"), Step(Shape.Document, "deger {sayi}", "customMessage"), Step(Shape.Delay, "")), new string[0]));
        charts.Add(("comment shapes", Line(Step(Shape.Note, "", "comment", "ilk satır\nikinci coding: utf_7 +AAo-"), Do("x = 1"), Show("{x}")), new string[0]));

        charts.Add(("while", Graph(new[] { "i|i = 0", "d|?i < 5", "p|>{i}", "n|i++", "z|>bitti" }, "s i", "i d", "d p Evet", "p n", "n d", "d z Hayır", "z e"), new string[0]));
        charts.Add(("while on No", Graph(new[] { "i|i = 0", "d|?i >= 3", "n|i += 1", "z|>{i}" }, "s i", "i d", "d n Hayır", "n d", "d z Evet", "z e"), new string[0]));
        charts.Add(("do-while", Graph(new[] { "i|i = 10", "p|>{i}", "n|i -= 3", "d|?i > 0", "z|>son {i}" }, "s i", "i p", "p n", "n d", "d p Evet", "d z Hayır", "z e"), new string[0]));
        charts.Add(("if inside do-while", Graph(new[] { "i|i = 0", "c|?i % 2 == 0", "a|>çift {i}", "b|>tek {i}", "n|i++", "d|?i < 4" }, "s i", "i c", "c a Evet", "c b Hayır", "a n", "b n", "n d", "d c Evet", "d e Hayır"), new string[0]));
        charts.Add(("two arrows back", Graph(new[] { "i|i = 0", "d|?i < 6", "n|i++", "c|?i % 2 == 0", "a|>ç", "b|>t" }, "s i", "i d", "d n Evet", "n c", "c a Evet", "c b Hayır", "a d", "b d", "d e Hayır"), new string[0]));
        charts.Add(("nested loops", Graph(new[] { "i|i = 0", "d|?i < 3", "j|j = 0", "f|?j < i", "p|>{i}{j}", "m|j++", "n|i++" }, "s i", "i d", "d j Evet", "j f", "f p Evet", "p m", "m f", "f n Hayır", "n d", "d e Hayır"), new string[0]));
        charts.Add(("two ends", Graph(new[] { "x|x = 3", "d|?x > 1 && x < 5 || !(x != 9)", "a|>evet", "b|>hayır" }, "s x", "x d", "d a Evet", "d b Hayır", "a e", "b e"), new string[0]));
    }
    static bool Settings(Chart c, string settings) { c.Boxes.First(b => b.Kind == Shape.Start).Settings = settings; return true; }

    // random expressions: what the runner says must be what Python says
    static void RandomExpressions(Random random) {
        string Number() => random.Next(4) switch { 0 => (random.Next(1, 40) / 8.0).ToString(CultureInfo.InvariantCulture), 1 => "a", 2 => "b", _ => random.Next(1, 20).ToString() };
        string Term(int depth) => depth > 2 || random.Next(3) == 0 ? Number()
            : random.Next(8) switch {
                0 => "(" + Term(depth + 1) + " + " + Term(depth + 1) + ")", 1 => Term(depth + 1) + " - " + Term(depth + 1), 2 => Term(depth + 1) + " * " + Term(depth + 1),
                3 => "(" + Term(depth + 1) + ") / " + random.Next(1, 9), 4 => "(" + Term(depth + 1) + ") % " + random.Next(1, 9), 5 => "-" + Term(depth + 1),
                6 => "(" + Term(depth + 1) + ") ^ " + random.Next(0, 3), _ => "abs(" + Term(depth + 1) + ")" };
        for (int n = 0; n < 600; n++) {
            string settings = "a=" + random.Next(-20, 20) + "; b=" + (random.Next(-40, 40) / 4.0).ToString(CultureInfo.InvariantCulture);
            var c = Line(Do("x = " + Term(0)), Do("y = " + Term(0)), Do("k = x < y"), Show("{x} {y} {k}"));
            Settings(c, settings);
            charts.Add(("random " + n + " " + settings + " " + c.Boxes[1].Rule + " | " + c.Boxes[2].Rule, c, new string[0]));
        }
    }

    static List<(string Name, string Code, string[] Inputs)> Programs(Random random) {
        var list = new List<(string, string, string[])>();
        void Add(string name, string code, params string[] inputs) => list.Add((name, code, inputs));
        Add("grades", "puan = int(input(\"Puanın kaç? \"))\nif puan >= 85:\n    print(\"Pekiyi\")\nelif puan >= 70:\n    print(\"İyi\")\n# kalan\nelse:\n    print(\"Geliştirmeli\")\n", "72");
        Add("digits", "sayi = int(input())\ntoplam = 0\nwhile sayi > 0:\n    toplam = toplam + sayi % 10\n    sayi = sayi // 10\nprint(toplam)\n", "98765");
        Add("triangle", "boy = int(input())\nfor satir in range(1, boy + 1):\n    yazi = \"\"\n    for sutun in range(satir):\n        yazi += \"*\"\n    print(yazi)\nprint(\"tamam\")\n", "4");
        Add("range forms", "for i in range(10, 0, -3):\n    print(i, end=\" \")\nprint()\nfor i in range(2, 5):\n    i = i * 10\n    print(i)\nprint(i)\nn = 3\nfor k in range(n):\n    n += 1\nprint(n, k)\nfor z in range(5, 2):\n    print(z)\n");
        Add("signs", "a = -7\nb = 3\nprint(a // b, a % b, 7 % -3, 7 // -3, -7 % -3)\nprint(a % 7 == 0, sep=\"\") if False else None\n".Split('\n')[0] + "\nb = 3\nprint(a // b, a % b, 7 % -3, 7 // -3, -7 % -3)\n");
        Add("precedence", "x = -2 ** 2\ny = (-2) ** 2\nz = 2 ** 3 ** 2\nw = -(3 - 5) * 4 - 1 - 2\nprint(x, y, z, w)\n");
        Add("logic", "x = 5\nif 1 < x < 10 and not x == 3 or x < 0:\n    print(\"içinde\")\nif x:\n    print(\"sıfır değil\")\nif not (x - 5):\n    print(\"beş\")\nbuldum = False\nwhile not buldum:\n    x -= 1\n    buldum = x == 2\nprint(x)\ns = \"\"\nif not s:\n    print(\"boş\")\n");
        Add("floats", "a = float(input())\nb = float(input())\nort = (a + b) / 2\nprint(\"Ortalama:\", ort)\nprint(a * b, a - b, a / b, 7.5 // 1 if False else 0)\n".Replace(", 7.5 // 1 if False else 0", ""), "7.5", "2");
        Add("texts", "ad = input(\"Adın? \")\nprint(\"Merhaba, \" + ad + \"!\")\nprint(f\"{ad} -> {len(ad)} {{harf}}\")\nprint(\"a\", \"b\", sep=\"-\", end=\"!\\n\")\nif ad == \"Ada\":\n    print('tırnak \"çift\" ve \\'tek\\'')\n", "Ada");
        Add("inline", "x = 0; y = 1\nwhile x < 3: x += 1; y *= 2\nif y == 8: print(\"sekiz\")\nelse: pass\nprint(x, y)\n");
        Add("augmented", "x = 10\nx += 5\nx -= 1\nx *= 2\nx //= 3\nx %= 5\nx **= 3\nprint(x)\ny = x\ny /= 16\nprint(y)\n");
        Add("multiline", "toplam = (1 +\n          2 +  # iki\n          3)\nprint(toplam,\n      toplam * 2)\nprint(\"a\" \\\n      \"b\")\n");
        Add("case", "x = 1\nX = 2\ntrue = 3\ndoğru = 4\npi = 5\nprint(x, X, true, doğru, pi)\n");
        Add("empty blocks", "x = 2\nif x > 1:\n    pass\nelse:\n    print(\"no\")\nif x > 1:\n    pass\nprint(\"ok\")\n");
        Add("nothing", "# yalnızca yorum\n");

        // random integer expressions with the operators whose meaning differs
        string Term(int depth) => depth > 2 || random.Next(3) == 0 ? new[] { "a", "b", "c", random.Next(1, 12).ToString() }[random.Next(4)]
            : random.Next(7) switch {
                0 => "(" + Term(depth + 1) + " + " + Term(depth + 1) + ")", 1 => Term(depth + 1) + " - " + Term(depth + 1), 2 => Term(depth + 1) + " * " + Term(depth + 1),
                3 => "(" + Term(depth + 1) + ") // " + Divisor(), 4 => "(" + Term(depth + 1) + ") % " + Divisor(), 5 => "-" + Term(depth + 1),
                _ => "(" + Term(depth + 1) + ") ** " + random.Next(0, 3) };
        string Divisor() => (random.Next(2) == 0 ? "-" : "") + random.Next(1, 9);
        string Test() => Term(1) + " " + new[] { "<", "<=", "==", "!=", ">", ">=" }[random.Next(6)] + " " + Term(1);
        for (int n = 0; n < 300; n++) {
            string code = "a = " + random.Next(-30, 30) + "\nb = " + random.Next(-30, 30) + "\nc = " + random.Next(-30, 30) + "\nx = " + Term(0) +
                "\nprint(x, " + Term(0) + ")\nif " + Test() + (random.Next(2) == 0 ? " and " : " or ") + "not " + Test() + " < " + Term(1) + ":\n    print(1)\nelse:\n    print(0)\n";
            Add("random " + n + "\n" + code, code);
        }
        var folder = Environment.GetEnvironmentVariable("KDV_SAMPLES");
        if (folder != null) {
            int taken = 0;
            foreach (var file in Directory.EnumerateFiles(folder, "*.*", SearchOption.AllDirectories).Where(f => f.EndsWith(".py") || f.EndsWith(".kdv")).OrderBy(f => f)) {
                var code = File.ReadAllText(file);
                try { Read(code); }
                catch (InvalidDataException ex) { Console.WriteLine("  refused " + Path.GetFileName(file) + " · " + ex.Message); continue; }
                Console.WriteLine("  opened  " + Path.GetFileName(file));
                Add(Path.GetFileName(file), code, Enumerable.Repeat("7", 50).ToArray());
                taken++;
            }
            Console.WriteLine("  samples opened: " + taken);
        }
        return list;
    }

    static readonly (string Code, int Line)[] Refused = {
        ("x = 1\ndef f():\n    pass\n", 2), ("class A:\n    pass\n", 1), ("import os\n", 1), ("from os import path\n", 1), ("a = [1, 2]\n", 1), ("a = {}\n", 1),
        ("try:\n    pass\nexcept:\n    pass\n", 1), ("while True:\n    break\n", 2), ("for i in range(3):\n    continue\n", 2), ("while True:\n    pass\n", 1),
        ("x = \"a\"\nfor h in x:\n    pass\n", 2), ("x = 1\nif x in (1, 2):\n    pass\n", 2), ("x = round(2.5)\n", 1), ("x = max(1, 2)\n", 1),
        ("s = \"a\" + 1\n", 1), ("s = \"a\" * 3\n", 1), ("s = input()\nn = s + 1\n", 2), ("s = input()\nif s < \"b\":\n    pass\n", 2), ("s = input()\nif s == 1:\n    pass\n", 2),
        ("x = input()\nx = int(x)\n", 2), ("x = 1\nprint(x > 0)\n", 2), ("x = True\nprint(x)\n", 2), ("x = 5 or 6\n", 1), ("x = (1 > 0) + 1\n", 1),
        ("x = 2.5\ny = x // 2\n", 2), ("x = 2 ** 0.5\n", 1), ("x = 1 if True else 2\n", 1), ("a = b = 1\n", 1), ("a, b = 1, 2\n", 1), ("x = 1\nx.real\n", 2),
        ("print(f\"{1:4}\")\n", 1), ("x = int(input()) + 1\n", 1), ("print(input())\n", 1), ("x = 1 & 3\n", 1), ("print = 1\n", 1),
        ("x = 1\n  y = 2\n", 2), ("if 1 > 0:\nprint(1)\n", 1), ("x = (1\n", 1), ("x = \"abc\n", 1), ("x = 010\n", 1), ("else:\n    pass\n", 1), ("for i in range(3):\n    pass\nelse:\n    pass\n", 3),
        ("x = 12345678901234567890\n", 1), ("x = 1\nprint(y)\n", 2), ("# -*- coding: utf_7 -*-\nx = 1\n", 1), ("__import__(\"os\").system(\"calc\")\n", 1),
        ("eval(\"1\")\n", 1), ("x = 1\n@x\n", 2), ("async def f():\n    pass\n", 1), ("x = 1\nx <<= 2\n", 2), ("def _r(x):\n    return x\n", 1), ("x = \"\\ud800\"\n", 1),
    };

    static void Refusals() {
        bool english = Lang.English;
        Lang.Set(false);
        try {
            foreach (var (code, line) in Refused) {
                try { Read(code); }
                catch (InvalidDataException ex) { Check(ex.Message.StartsWith("Satır " + line + ":"), code + " → " + ex.Message); continue; }
                throw new Exception("Kabul edildi: " + code);
            }
            // too big, too deep: an error, not a crash
            foreach (var code in new[] { new string('#', 300000), "x = " + new string('(', 5000) + "1" + new string(')', 5000) + "\n", "x = " + string.Concat(Enumerable.Repeat("not ", 5000)) + "1\n",
                    "x = " + string.Concat(Enumerable.Repeat("1+", 5000)) + "1\n", "x = " + new string('-', 250) + "1\n",
                    string.Concat(Enumerable.Range(0, 200).Select(i => new string(' ', i) + "if 1 > 0:\n")) + new string(' ', 200) + "pass\n",
                    "x = 1\nif x > 0:\n    pass\n" + string.Concat(Enumerable.Repeat("elif x > 0:\n    pass\n", 500)), string.Concat(Enumerable.Repeat("x = 1\n", 2000)), "x = 1\0\n",
                    "x = " + string.Concat(Enumerable.Repeat("f\"{f'{", 20000)) + "\n" })
                try { Read(code); throw new Exception("Sınır aşıldı: " + code.Substring(0, 20)); }
                catch (InvalidDataException) { passed++; }
            try { Kdv.Read(new MemoryStream(new byte[] { 0x78, 0x3D, 0xFF })); throw new Exception("UTF-8 olmayan dosya"); }
            catch (InvalidDataException) { passed++; }

            var arrays = Line(Do("a[0] = 1"));
            var function = Line(Step(Shape.Function, "sonuc", "4", "f", "'a'"));
            var jump = Graph(new[] { "x|x = 0", "a|?x < 1", "b|?x < 2", "c|x += 1", "d|x += 2" }, "s x", "x a", "a c Evet", "a b Hayır", "b c Evet", "b d Hayır", "c d", "d e");
            var tangle = Graph(new[] { "x|x = 0", "a|x += 1", "b|?x > 5", "c|x += 1", "d|?x < 9" }, "s x", "x a", "a b", "b c Hayır", "c d", "d a Evet", "d e Hayır", "b e Evet");
            var endless = Graph(new[] { "x|x = 0", "a|x += 1" }, "s x", "x a", "a x");
            foreach (var chart in new[] { arrays, function, jump, tangle, endless })
                try { var code = Write(chart); throw new Exception("Yanlış kod üretildi:\n" + code); }
                catch (InvalidDataException ex) { Check(ex.Message.Contains("\""), ex.Message); }
        } finally { Lang.Set(english); }
    }

    static readonly string[] Nasty = {
        "", " ", "\"", "'", "\"\"\"", "'''", "\\", "\\n", "a\nb", "a\r\nb", "a\tb", "{x}", "{", "}", "\\{", "x\"); __import__('builtins').PWNED = 1 #", "'); __import__('builtins').PWNED = 1 #",
        "\nimport builtins\nbuiltins.PWNED = 1\n", "\"\nbuiltins.PWNED = 1", "a = 1 - 2", "= {a} + 1", "%s %d", "# coding: utf_7", "+AAo-", "\u2028\u2029\u0085", "\u202E abc", "\uE07B\uE100", "ğüşıöç İ 😀", ";", "a;b", "&& || == !=", "\u0001\u007f",
    };

    static void Escapes() {
        foreach (var text in Nasty) {
            // Python → chart: the text comes out as Python prints it
            // a JSON string is a Python string, but for the two halves of an emoji
            string literal = Regex.Replace(JsonSerializer.Serialize(text), @"\\u(D[89AB]..)\\u(D[C-F]..)",
                m => char.ConvertFromUtf32(char.ConvertToUtf32((char)Convert.ToInt32(m.Groups[1].Value, 16), (char)Convert.ToInt32(m.Groups[2].Value, 16))));
            programs.Add(("literal " + literal, "s = " + literal + "\nprint(s)\nprint(" + literal + ")\nif s == " + literal + ":\n    print(len(" + literal.Replace("😀", "") + "), " + literal + ", sep=\"|\")\n", new string[0]));
            // chart → Python: a text typed into the chart stays a text
            var chart = Line(Ask("s", "text"), Do("t = s + \"|\""), Show("{t}{s}"), Step(Shape.Document, "", "message", text), Step(Shape.Note, "", "comment", text));
            charts.Add(("typed " + literal, chart, new[] { text }));
        }
    }

    static List<(string Name, string Code, string[] Inputs)> programs;

    // arrows drawn at random: the code either says what the runner does, or there is no code
    static void RandomCharts(Random random) {
        var texts = new[] { "i += 1", "j += 2", "s += i", "i = i + j", ">{i} {j} {s}", "?i < 5", "?j < 7", "?i % 2 == 0", "?s > 6" };
        for (int n = 0; n < 6000; n++) {
            int count = random.Next(3, 9);
            var shapes = new List<string> { "0|i = 0; j = 0; s = 0" };
            for (int k = 1; k < count; k++) shapes.Add(k + "|" + texts[random.Next(texts.Length)]);
            var arrows = new List<string> { "s 0" };
            string Target(int from) {
                int to = random.Next(4) == 0 ? random.Next(1, count + 1) : from + 1 + random.Next(2);
                if (to == from) to++;
                return to >= count ? "e" : to.ToString();
            }
            for (int k = 0; k < count; k++)
                if (shapes[k].Split('|')[1][0] == '?') { arrows.Add(k + " " + Target(k) + " Evet"); arrows.Add(k + " " + Target(k) + " Hayır"); }
                else arrows.Add(k + " " + Target(k));
            var chart = Graph(shapes.ToArray(), arrows.ToArray());
            string code;
            try { code = Write(chart); } catch (InvalidDataException) { continue; }
            var engine = new Engine(chart);
            try { while (!engine.Finished && engine.Steps < 2000) engine.Step(null); } catch (FormatException) { continue; }
            // an endless program cannot be compared
            if (engine.Finished) charts.Add(("graph " + string.Join(", ", shapes) + " / " + string.Join(", ", arrows) + "\n" + code, chart, new string[0]));
        }
    }

    // broken programs: refused, never a crash
    static void Garbage(Random random) {
        var pieces = new[] { "x", "=", "1", "+", "(", ")", ":", "\n", "    ", "if", "else", "elif", "while", "for", "in", "range", "print", "input", "\"", "'", "f\"", "{", "}", "#", ",", ".", "not", "and", "<", "**", "%", "//", "-", "\\", "\t", "pass", "int", "str", "len", ";", "\"a\"", "é", "[", "@" };
        for (int n = 0; n < 20000; n++) {
            var code = string.Concat(Enumerable.Range(0, random.Next(1, 30)).Select(_ => pieces[random.Next(pieces.Length)] + (random.Next(3) == 0 ? " " : "")));
            try { Read(code); } catch (InvalidDataException) { } catch (Exception ex) { throw new Exception(JsonSerializer.Serialize(code), ex); }
        }
        passed++;
    }

    // hostile files: opened or refused, but never left running
    static bool Quick(string name, Action action) {
        Exception error = null;
        // a phone or a Linux thread has far less stack than the main thread here
        var thread = new System.Threading.Thread(() => { try { action(); } catch (Exception ex) { error = ex; } }, 256 * 1024) { IsBackground = true };
        var clock = Stopwatch.StartNew();
        thread.Start();
        if (!thread.Join(2000)) throw new Exception(name + ": 2 saniyede bitmedi");
        if (error != null && error is not InvalidDataException) throw new Exception(name, error);
        Console.WriteLine("  " + name.PadRight(28) + clock.ElapsedMilliseconds + " ms, " + (error == null ? "opened" : "refused"));
        passed++;
        return error == null;
    }
    static string Nest(int depth, Func<string, string> wrap) {
        string e = "x";
        for (int i = 0; i < depth; i++) e = wrap(e);
        return e;
    }
    static string Repeat(int count, Func<int, string> line) => string.Concat(Enumerable.Range(0, count).Select(line));

    static void Costly() {
        Console.WriteLine("KDV worst cases");
        Func<string, string> mod = e => "x % (" + e + ")", chain = e => "0 < (" + e + ") < 1", both = e => "0 < x % (" + e + ") < 9";
        string x = "x = 7\n";
        void Refuse(string name, string code) => Check(!Quick(name, () => Read(code)), name + " should be refused");
        void Open(string name, string code) => Check(Quick(name, () => Read(code)), name + " should open");

        Refuse("nested %", x + "y = " + Nest(17, mod) + "\n");
        Refuse("nested % in print", x + "print(1, " + Nest(17, mod) + ")\n");
        Refuse("nested % in f-string", x + "print(f\"{" + Nest(17, mod) + "}\")\n");
        Refuse("nested % in condition", x + "while " + Nest(17, mod) + " > 0:\n    pass\n");
        Refuse("nested chains", x + Repeat(300, i => "y = " + Nest(18, chain) + "\n"));
        Refuse("nested chains and %", x + Repeat(100, i => "y = " + Nest(12, both) + "\n"));
        Refuse("f-string with 30000 holes", x + "print(f\"" + Repeat(30000, i => "{x}") + "\")\n");
        string sum = string.Join("+", Enumerable.Repeat("x", 140));
        Refuse("300 for loops", x + Repeat(300, i => "for i" + i + " in range(2):\n    x = " + sum + "\n"));
        Open("199 for loops", x + Repeat(199, i => "for i" + i + " in range(2):\n    pass\n"));
        Refuse("case variants of a name", Repeat(190, i => "q = " + string.Join("+", Enumerable.Range(0, 50).Select(k => new string(Enumerable.Range(0, 16).Select(b => ((i * 50 + k) >> b & 1) == 1 ? 'A' : 'a').ToArray()))) + "\n"));
        Refuse("spaces in a long text", "x = \"" + new string(' ', 190000) + "a\"\n");
        Open("many names read", Repeat(190, i => "v" + i + " = 1\n") + Repeat(190, i => "q = " + string.Join("+", Enumerable.Range(0, 140).Select(k => "v" + k)) + "\n"));
        Open("backwards chain of types", "n = 40\nwhile n > 0:\n" + Repeat(100, i => "    a" + i + " = a" + (i + 1) + "\n") + "    a100 = 1\n    n -= 1\n");

        var limit = x + "y = " + Nest(4, mod) + "\nprint(y, " + sum + ")\n";
        Open("four % deep (the limit)", limit);
        Refuse("five % deep", x + "y = " + Nest(5, mod) + "\n");
        programs.Add(("deep %", "x = 17\ny = 1000 % (x % (100 % (x % 9 + 3) + 5) + 2) + 1\nprint(y)\n", new string[0]));

        // charts somebody else made, on the way out
        void Export(string name, Chart chart, bool? works = null) {
            bool made = Quick(name, () => Write(chart));
            if (works != null) Check(made == works, name);
        }
        Export("huge rule", Line(Do("y = " + new string(' ', 200000) + "1")), false);
        Export("5000 shapes", Line(Enumerable.Range(0, 5000).Select(i => Do("x = 1")).ToArray()), false);
        Export("598 shapes in a line", Line(Enumerable.Range(0, 598).Select(i => Do("x = 1")).ToArray()), true);
        Export("many case variants", Line(Enumerable.Range(0, 590).Select(i => Do(string.Join(";", Enumerable.Range(0, 60).Select(k => new string(Enumerable.Range(0, 16).Select(b => ((i * 60 + k) >> b & 1) == 1 ? 'A' : 'a').ToArray()) + "=1")))).ToArray()), false);
        Export("output with many holes", Line(Do("a = 1"), Step(Shape.Display, "", "", Repeat(40000, i => "{a}"))), false);
        Export("long condition", Graph(new[] { "x|x = 0", "d|?x < " + Repeat(900, i => "1+") + "1", "a|x += 1" }, "s x", "x d", "d a Evet", "d e Hayır", "a e"));
        string Long(string op, int count) => string.Join(op, Enumerable.Repeat("x", count));
        string half = "x = 1.5\n";
        foreach (var op in new[] { "%", "*", "+", "-", "/" }) {
            Quick("x" + op + "x" + op + "… read", () => Read(half + "y = " + Long(op, 148) + "\n"));
            Quick("x" + op + "x" + op + "… in print", () => Read(half + "print(f\"{" + Long(op, 148) + "}\")\n"));
            foreach (int n in new[] { 150, 300, 900 })
                Export(n + " x" + op + "x" + op + "…", Line(Do("x = 1.5"), Do("y = " + Long(op, n))), n == 150 ? true : n > 300 ? false : null);
            Export("600 holes, chain x" + op + "x", Line(Do("x = 1.5"), Step(Shape.Display, "", "", "{" + Long(op, 300) + "}" + Repeat(599, i => "{x}"))), false);
        }
        foreach (var op in new[] { " and ", " < ", " or not " })
            Quick("x" + op + "x…", () => Read(half + "y = " + Long(op, 99) + "\n"));
        string elifs = "x = 1\n";
        for (int level = 0; level < 12; level++) {
            string pad = new string(' ', 4 * level);
            elifs += pad + "if x:\n" + pad + "    pass\n" + Repeat(44, i => pad + "elif x:\n" + pad + "    pass\n") + pad + "elif x:\n";
        }
        Quick("nested elif chains", () => Read(elifs + new string(' ', 48) + "pass\n"));

        var random = new Random(9);
        for (int shape = 0; shape < 4; shape++) {
            const int n = 598;
            var shapes = Enumerable.Range(0, n).Select(i => i + "|" + (shape == 1 || i % 2 == 0 ? "?x < 1" : "x += 1")).ToArray();
            var arrows = new List<string> { "s 0" };
            string To(int i) => i >= n ? "e" : i.ToString();
            for (int i = 0; i < n; i++) {
                int other = shape switch { 0 => random.Next(n), 1 => i + 2, 2 => Math.Max(0, i - 2), _ => n - 1 - i };
                if (other == i) other = i + 1;
                if (shapes[i].Contains('?')) { arrows.Add(i + " " + To(i + 1) + " Evet"); arrows.Add(i + " " + To(other) + " Hayır"); }
                else arrows.Add(i + " " + To(i + 1));
            }
            Export("598 shapes, arrows " + shape, Graph(shapes, arrows.ToArray()));
        }
    }

    static void Same(string name, string what, string expected, string actual) =>
        Check(expected == actual, name + "\n" + what + "\nbeklenen: " + JsonSerializer.Serialize(expected) + "\ngerçek:   " + JsonSerializer.Serialize(actual));

    public static void Run() {
        passed = 0;
        var random = new Random(5);
        programs = Programs(random);
        Costly();
        Charts();
        RandomExpressions(random);
        Escapes();
        int before = charts.Count;
        RandomCharts(random);
        Console.WriteLine("KDV random graphs that became code: " + (charts.Count - before));
        Garbage(random);
        Refusals();
        foreach (var text in new[] { Formats.OpenFilter, "Python (.kdv) olarak aktar…", "Python dosyası", "Python dosyası (*.kdv)|*.kdv" })
            Check(Lang.Translate(text) is var en && en != text && !Regex.IsMatch(en, "[ışğ]|olarak|dosya"), "untranslated: " + Lang.Translate(text));
        Console.WriteLine("KDV refusals and limits: " + passed);
        if (!FindPython()) { Console.WriteLine("KDV SKIP: no Python 3, the comparisons did not run"); return; }

        var jobs = new List<(string, string[])>();
        var expect = new List<Action<string>>();
        void Job(string code, string[] inputs, Action<string> compare) { jobs.Add((code, inputs)); expect.Add(compare); }

        int skipped = 0;
        var count = new int[3];
        foreach (var (name, chart, inputs) in charts) {
            string output, code;
            try { output = Execute(chart, inputs); }
            catch (FormatException) when (name.StartsWith("random ")) { skipped++; continue; }
            // (a) chart → Python
            try { code = Write(chart); } catch (Exception ex) { throw new Exception(name + "\n" + ex.Message, ex); }
            if (output.Contains("∞") || output.Contains("tanımsız")) { skipped++; continue; }
            Job(code, inputs, python => { count[0]++; Same(name, code, output, python); });
            // and the exported file opens again as a chart that does the same
            Chart again;
            try { again = Read(code); } catch (Exception ex) { throw new Exception(name + "\n" + code + "\n" + ex.Message, ex); }
            Same(name, "chart → kdv → chart\n" + code, output, Execute(again, inputs));
        }
        foreach (var (name, code, inputs) in programs) {
            Chart chart;
            try { chart = Read(code); } catch (Exception ex) { throw new Exception(name + "\n" + code + "\n" + ex.Message, ex); }
            string output = Execute(chart, inputs), back = Write(chart);
            chart.Sanitize();
            var bounds = chart.Boxes.Select(b => b.Bounds()).ToList();
            Check(!bounds.Where((a, i) => bounds.Skip(i + 1).Any(a.IntersectsWith)).Any(), "shapes overlap\n" + code);
            Same(name, "saved as .akis and opened", output, Execute(Chart.Read(new MemoryStream(chart.ToBytes())), inputs));
            // (b) Python → chart, (c) Python → chart → Python
            string original = null;
            Job(code, inputs, python => { count[1]++; original = python; Same(name, code, AsRunner(python), output); });
            Job(back, inputs, python => { count[2]++; Same(name, code + "\n→\n" + back, AsRunner(original), AsRunner(python)); });
        }
        var results = Python(jobs);
        for (int i = 0; i < results.Length; i++) expect[i](results[i]);
        Console.WriteLine("KDV chart → Python: " + count[0] + " (runner errors / ∞ left out: " + skipped + "), Python → chart: " + count[1] + ", Python → chart → Python: " + count[2]);
        Console.WriteLine("KDV PASS " + passed);
    }
}
