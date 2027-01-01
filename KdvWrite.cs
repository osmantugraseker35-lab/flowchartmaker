using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Akis;

static partial class Kdv {
    // far more than a chart drawn by hand holds; past these the export would take too long
    const int MaxField = 4000, MaxText = 500000, MaxActs = 2000;

    static void Measure(Chart chart) {
        long total = 0;
        foreach (var b in chart.Boxes) {
            foreach (var field in new[] { b.Rule, b.Custom, b.Settings })
                if (field?.Length > MaxField) throw Refuse(b, "içindeki yazı çok uzun.", "holds too long a text.");
            total += (b.Label?.Length ?? 0) + (b.Rule?.Length ?? 0) + (b.Custom?.Length ?? 0) + (b.Settings?.Length ?? 0);
        }
        // + 2: Start and End around a program of the largest size that can be opened
        if (chart.Boxes.Count > MaxShapes + 2 || chart.Edges.Count > 3 * MaxShapes || total > MaxText) throw Refuse("şema çok büyük.", "the chart is too large.");
    }

    public static void Write(Chart chart, Stream s) {
        Measure(chart);
        var bytes = new UTF8Encoding(false).GetBytes(new Writer(chart).Run());
        s.Write(bytes, 0, bytes.Length);
    }

    static InvalidDataException Refuse(string tr, string en) =>
        new InvalidDataException(Lang.Pick("Python'a aktarılamadı: " + tr, "Could not export to Python: " + en));
    static InvalidDataException Refuse(Box b, string tr, string en) {
        string name = "\"" + Engine.Name(b) + "\"";
        return Refuse(name + " " + tr, name + " " + en);
    }

    // ------------------------------------------------------------------ the runner's expressions
    sealed class RuleParser {
        static readonly Regex Token = new Regex(@"\G\s*(?:(?<d>\d+(?:[.,]\d+)*\.?)|(?<n>[\p{L}_][\p{L}\p{Nd}_]*)|(?<s>""[^""]*""|'[^']*')|(?<o>\|\||&&|==|!=|<>|>=|<=|[-+*/%^&!<>=(),\[\]]))");
        readonly List<(char Kind, string Text)> toks = new List<(char, string)>();
        readonly Box box;
        int pos, depth;

        RuleParser(string text, Box b) {
            box = b;
            int at = 0, inCall = 0;
            var calls = new Stack<bool>();
            text = text.Trim();
            while (at < text.Length) {
                var m = Token.Match(text, at);
                if (!m.Success) throw Unreadable();
                if (m.Groups["d"].Success) {
                    // 3,5 is a number, except between the arguments of a function
                    string d = m.Groups["d"].Value;
                    int comma = inCall > 0 ? d.IndexOf(',') : -1;
                    if (comma >= 0) d = d.Substring(0, comma);
                    toks.Add(('d', d));
                    at = m.Groups["d"].Index + d.Length;
                    continue;
                }
                char kind = m.Groups["n"].Success ? 'n' : m.Groups["s"].Success ? 's' : 'o';
                string value = m.Groups[kind.ToString()].Value;
                if (value == "(") { bool call = toks.Count > 0 && toks[^1].Kind == 'n'; calls.Push(call); if (call) inCall++; }
                if (value == ")" && calls.Count > 0 && calls.Pop()) inCall--;
                toks.Add((kind, value));
                at = m.Index + m.Length;
                if (toks.Count > 600) throw Unreadable();
            }
        }
        InvalidDataException Unreadable() => Refuse(box, "içindeki ifade çevrilemiyor.", "holds an expression that cannot be translated.");

        public static Ex Parse(string text, Box b) {
            var p = new RuleParser(text, b);
            var e = p.Or();
            if (p.pos != p.toks.Count) throw p.Unreadable();
            return e;
        }
        bool Take(string o) {
            if (pos >= toks.Count || toks[pos].Kind != 'o' || toks[pos].Text != o) return false;
            pos++; return true;
        }
        Ex Or() {
            if (++depth > 40) throw Unreadable();
            var e = And();
            while (Take("||")) e = new Ex("or", e, And());
            depth--;
            return e;
        }
        Ex And() {
            var e = Not();
            while (Take("&&")) e = new Ex("and", e, Not());
            return e;
        }
        Ex Not() {
            if (!Take("!")) return Comparison();
            if (++depth > 40) throw Unreadable();
            var e = new Ex("not", Not());
            depth--;
            return e;
        }
        Ex Comparison() {
            var e = Join();
            foreach (var op in new[] { "==", "!=", "<>", ">=", "<=", ">", "<", "=" })
                if (Take(op)) return new Ex(op == "=" ? "==" : op == "<>" ? "!=" : op, e, Join());
            return e;
        }
        Ex Join() {
            var e = Sum();
            if (!Take("&")) return e;
            var join = new Ex("join");
            join.Add(e);
            do join.Add(Sum()); while (Take("&"));
            return join;
        }
        // kept flat: with a text among them the runner joins the parts between the + signs
        Ex Sum() {
            var sum = new Ex("sum", "+");
            sum.Add(Product());
            while (true) {
                if (Take("+")) sum.Text += "+"; else if (Take("-")) sum.Text += "-"; else break;
                sum.Add(Product());
            }
            return sum.A.Count == 1 ? sum.A[0] : sum;
        }
        Ex Product() {
            var e = Power();
            while (true) {
                if (Take("*")) e = new Ex("*", e, Power());
                else if (Take("/")) e = new Ex("/", e, Power());
                else if (Take("%")) e = new Ex("%", e, Power());
                else return e;
            }
        }
        Ex Power() {
            var e = Unary();
            if (!Take("^")) return e;
            if (++depth > 40) throw Unreadable();
            e = new Ex("**", e, Power());
            depth--;
            return e;
        }
        Ex Unary() {
            if (++depth > 40) throw Unreadable();
            Ex e = Take("-") ? new Ex("neg", Unary()) : Take("+") ? Unary() : Atom();
            depth--;
            return e;
        }
        Ex Atom() {
            if (Take("(")) {
                var inner = Or();
                if (!Take(")")) throw Unreadable();
                return inner;
            }
            if (pos >= toks.Count) throw Unreadable();
            var (kind, text) = toks[pos++];
            if (kind == 's') return new Ex("str", text.Substring(1, text.Length - 2));
            if (kind == 'd') {
                if (!double.TryParse(text.Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out double v)) throw Unreadable();
                return Literal(Arithmetic.R(v));
            }
            if (kind != 'n') throw Unreadable();
            if (Take("(")) {
                var call = new Ex("call", text.ToLowerInvariant());
                if (!Take(")")) {
                    do call.Add(Or()); while (Take(","));
                    if (!Take(")")) throw Unreadable();
                }
                return call;
            }
            if (Take("[")) throw Refuse(box, "dizi kullanıyor; diziler çevrilmiyor.", "uses an array; arrays are not translated.");
            if (Engine.ReadBoolean(text, out bool flag)) return new Ex("bool", flag ? "True" : "False");
            return new Ex("var", text);
        }
        Ex Literal(double v) {
            if (!double.IsFinite(v)) throw Unreadable();
            string plain = v.ToString("0.##############################", CultureInfo.InvariantCulture);
            if (double.Parse(plain, CultureInfo.InvariantCulture) != v) throw Unreadable();
            return new Ex("num", plain);
        }
    }

    // ------------------------------------------------------------------ what each shape does
    sealed class Act {
        public string Kind;        // assign, input, print, comment
        public string Name, Op, Mode, Text;   // Text: comment or prompt
        public Ex E;
        public List<Ex> Parts;     // print: "str" parts are literal, "hole" wraps a value
        public bool NoNewline;
        public Box Box;
    }

    sealed class Py {
        public string Line;                 // a statement, or the condition of an if / while
        public string Block;                // null, "if" or "while"
        public List<Py> Body = new List<Py>(), Else = new List<Py>();
    }

    sealed class Writer {
        readonly Chart chart;
        readonly Dictionary<Box, List<Act>> acts = new Dictionary<Box, List<Act>>();
        readonly Dictionary<Box, Ex> conditions = new Dictionary<Box, Ex>();
        readonly Dictionary<string, T> types = new Dictionary<string, T>(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<string, string> names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        readonly HashSet<string> used = new HashSet<string>(StringComparer.OrdinalIgnoreCase), whole = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        readonly HashSet<string> helpers = new HashSet<string>(StringComparer.Ordinal);
        Box at;
        int count;

        public Writer(Chart c) { chart = c; }

        public string Run() {
            var problem = Engine.Problems(chart).FirstOrDefault(p => !p.Warning);
            if (problem != null) {
                string text = (problem.Box == null ? "" : "\"" + Engine.Name(problem.Box) + "\": ") + Lang.T(problem.Text);
                throw Refuse(text, text);
            }
            var flow = new Flow(chart, this);
            List<Py> code;
            try {
                foreach (var b in flow.Boxes) { at = b; Collect(b); }
                Infer();
                code = flow.Run();
            } catch (TooDeep) {
                throw Refuse(at, "içindeki ifade çok uzun.", "holds too long an expression.");
            }

            var sb = new StringBuilder();
            var body = new StringBuilder();
            Print(code, 0, body);
            foreach (var (name, text) in Helpers) if (helpers.Contains(name)) sb.Append(text).Append("\n\n");
            if (body.Length == 0) body.Append("pass\n");
            return sb.Append(body).ToString();
        }

        static void Print(List<Py> list, int indent, StringBuilder sb) {
            if (indent > 18) throw Refuse("şema Python için fazla iç içe.", "the chart is nested too deeply for Python.");
            string pad = new string(' ', 4 * indent);
            void Body(List<Py> body) {
                Print(body, indent + 1, sb);
                if (body.All(p => p.Block == null && p.Line.StartsWith("#"))) sb.Append(pad).Append("    pass\n");
            }
            foreach (var p in list) {
                if (p.Block == null) { sb.Append(pad).Append(p.Line).Append('\n'); continue; }
                sb.Append(pad).Append(p.Block).Append(' ').Append(p.Line).Append(":\n");
                Body(p.Body);
                var other = p.Else;
                while (other.Count == 1 && other[0].Block == "if") {
                    sb.Append(pad).Append("elif ").Append(other[0].Line).Append(":\n");
                    Body(other[0].Body);
                    other = other[0].Else;
                }
                if (other.Count > 0) { sb.Append(pad).Append("else:\n"); Body(other); }
            }
        }

        // -------------------------------------------------------- reading the shapes
        void Collect(Box b) {
            var list = acts[b] = new List<Act>();
            void Add(Act a) {
                if (++count > MaxActs) throw Refuse("şemada çok fazla işlem var.", "the chart has too many operations.");
                a.Box = b; list.Add(a);
            }
            void Comment(string text) => Add(new Act { Kind = "comment", Text = text });
            void Output(List<Ex> parts, bool noNewline = false) => Add(new Act { Kind = "print", Parts = parts, NoNewline = noNewline });
            void Assign(string name, string op, Ex e) {
                if (name.Contains('[')) throw Refuse(b, "dizi kullanıyor; diziler çevrilmiyor.", "uses an array; arrays are not translated.");
                Add(new Act { Kind = "assign", Name = name, Op = op, E = e });
            }
            void Rules(string rules) {
                foreach (var raw in Engine.Statements(rules)) {
                    string statement = raw.Trim();
                    var inc = Engine.Increment.Match(statement);
                    if (inc.Success) {
                        bool up = (inc.Groups["pre"].Success ? inc.Groups["pre"].Value : inc.Groups["post"].Value) == "++";
                        Assign(inc.Groups["first"].Success ? inc.Groups["first"].Value : inc.Groups["second"].Value, up ? "+=" : "-=", new Ex("num", "1"));
                        continue;
                    }
                    var m = Engine.Assignment.Match(statement);
                    if (!m.Success) throw Refuse(b, "içindeki işlem anlaşılamadı.", "holds an operation that could not be understood.");
                    string op = m.Groups["op"].Value;
                    if (op is not ("=" or "+=" or "-=" or "*=" or "/=" or "%=")) throw Refuse(b, op + " işlemini kullanıyor; çevrilmiyor.", "uses " + op + ", which is not translated.");
                    Assign(m.Groups["name"].Value, op, RuleParser.Parse(m.Groups["expr"].Value, b));
                }
            }
            string rule = (b.Rule ?? "").Trim();

            switch (b.ActionId) {
                case "message": Output(new List<Ex> { new Ex("str", b.Label ?? "") }); break;
                case "zero": Assign("sayi", "=", new Ex("num", "0")); break;
                case "store": Assign("kayit", "=", new Ex("var", "sayi")); break;
                case "read": Assign("sayi", "=", new Ex("var", "kayit")); break;
                case "arraySize": throw Refuse(b, "dizi kullanıyor; diziler çevrilmiyor.", "uses an array; arrays are not translated.");
                case "customMessage": Output(Holes(b.Rule ?? "", b)); break;
                case "customRule": Rules(rule); break;
                case "comment" when b.Kind == Shape.Note: Comment(b.Label); break;
            }
            if (!string.IsNullOrWhiteSpace(b.Custom) && b.Kind != Shape.Function) Rules(b.Custom.Trim());
            if (b.Kind == Shape.End) return;
            if (Engine.IsBranch(b.Kind)) { conditions[b] = RuleParser.Parse(rule.Length == 0 ? b.Label ?? "" : rule, b); return; }
            if (b.Kind == Shape.Start && !string.IsNullOrWhiteSpace(b.Settings)) Settings(b, Assign);
            if (b.Kind == Shape.Function) throw Refuse(b, "bir fonksiyon şekli; çevrilmiyor.", "is a function shape, which is not translated.");

            bool input = b.Kind == Shape.Window || (b.Kind == Shape.ManualInput || (b.Kind == Shape.Data && !b.DataOutput));
            if (Engine.HasPreset(b)) {
                bool number = Engine.PresetValue(b, out double v, out string words);
                Assign(rule.Length == 0 ? "sayi" : rule, "=", number ? RuleParser.Parse(Arithmetic.R(v).ToString("0.##############################", CultureInfo.InvariantCulture), b) : new Ex("str", words));
            } else if (input) {
                string name = rule.Length > 0 ? rule : Engine.ReadsText(b) ? "metin" : "sayi";
                if (name.Contains('[')) throw Refuse(b, "dizi kullanıyor; diziler çevrilmiyor.", "uses an array; arrays are not translated.");
                string mode = b.ActionId is "text" or "auto" or "integer" ? b.ActionId : "";
                // the shape's own text is the question, unless it only names the shape or the variable
                string label = (b.Label ?? "").Trim();
                bool plain = label.Length == 0 || label == rule || label == Style.Bilingual(b.Kind) || label == Style.Names[(int)b.Kind] || label == Style.English[(int)b.Kind];
                Add(new Act { Kind = "input", Name = name, Mode = mode, Text = plain ? "" : b.Label });
            } else if (b.Kind == Shape.Delay) Comment(Lang.Pick("bekleme: ", "wait: ") + b.DelaySeconds.ToString(CultureInfo.InvariantCulture) + Lang.Pick(" saniye", " s"));
            else if (b.Kind == Shape.Display || (b.Kind == Shape.Data && b.DataOutput)) {
                string text = rule.Length == 0 ? (string.IsNullOrEmpty(b.Rule) ? b.Label ?? "" : b.Rule) : rule;
                list.RemoveAll(x => x.Kind == "print");   // one step shows only what it wrote last
                Output(Display(text, b), b.ActionId == "noNewline");
            } else if (b.Kind is Shape.Process or Shape.Preparation or Shape.Subprocess or Shape.ManualWork && rule.Length > 0 && b.ActionId != "customRule") Rules(rule);
        }

        void Settings(Box b, Action<string, string, Ex> assign) {
            foreach (string item in Engine.SettingItems(b.Settings)) {
                var kv = item.Split('=', 2);
                string name = kv[0].Trim(), type = null;
                int colon = name.IndexOf(':');
                if (colon > 0) { type = name.Substring(colon + 1).Trim(); name = name.Substring(0, colon).Trim(); }
                if (name.Contains('[')) throw Refuse(b, "dizi kullanıyor; diziler çevrilmiyor.", "uses an array; arrays are not translated.");
                if (string.Equals(type, "Boolean", StringComparison.OrdinalIgnoreCase)) throw Refuse(b, "Boolean türü kullanıyor; çevrilmiyor.", "uses the Boolean type, which is not translated.");
                if (string.Equals(type, "Integer", StringComparison.OrdinalIgnoreCase)) whole.Add(name);
                if (kv.Length == 1) { assign(name, "=", string.Equals(type, "String", StringComparison.OrdinalIgnoreCase) ? new Ex("str", "") : new Ex("num", "0")); continue; }
                string v = kv[1].Trim();
                assign(name, "=", Engine.StartText(v) ? new Ex("str", v.Substring(1, v.Length - 2)) : RuleParser.Parse(v, b));
            }
        }

        // an output text, read the way the runner renders it
        static List<Ex> Display(string text, Box b) {
            if (Engine.SplitCalculation(text, _ => false, out string head, out string expr) && Engine.Calculates(text.Substring(head.Length))) {
                var parts = Holes(head, b);
                parts.Add(new Ex("hole", RuleParser.Parse(expr, b)));
                return parts;
            }
            return Holes(text, b);
        }
        static List<Ex> Holes(string text, Box b) {
            string s = Engine.HideEscapes(text);
            var parts = new List<Ex>();
            int pos = 0;
            void Literal(int end) { if (end > pos) parts.Add(new Ex("str", Engine.ShowEscapes(s.Substring(pos, end - pos)))); }
            foreach (Match m in Regex.Matches(s, @"\{([^{}]+)\}")) {
                // each becomes one more + in a chain that is walked recursively
                if (parts.Count > 600) throw Refuse(b, "yazısında çok fazla { } var.", "has too many { } in its text.");
                Literal(m.Index);
                parts.Add(new Ex("hole", RuleParser.Parse(m.Groups[1].Value, b)));
                pos = m.Index + m.Length;
            }
            Literal(s.Length);
            return parts;
        }

        // -------------------------------------------------------- types
        void Infer() {
            var all = acts.Values.SelectMany(a => a).ToList();
            foreach (var a in all.Where(a => a.Name != null)) Named(a.Name);
            for (bool changed = true; changed;) {
                changed = false;
                foreach (var a in all) {
                    T t = a.Kind == "input" ? (a.Mode == "integer" ? T.Int : a.Mode == "" ? T.Float : a.Mode == "text" ? T.Str : T.Str | T.Int | T.Float)
                        : a.Kind == "assign" ? Assigned(a) : T.None;
                    if (a.Name != null && whole.Contains(a.Name) && t != T.None) t = T.Int;
                    if (t == T.None) continue;
                    types.TryGetValue(a.Name, out var old);
                    if ((old | t) != old) { types[a.Name] = old | t; changed = true; }
                }
            }
        }
        T Assigned(Act a) {
            var t = a.Op == "=" ? Type(a.E) : a.Op == "+=" ? Plus(Type(new Ex("var", a.Name)), Type(a.E)) : a.Op == "/=" ? T.Float : Numeric(Type(new Ex("var", a.Name)) | Type(a.E));
            return t == T.Bool ? T.Int : t;     // a comparison is stored as 1 or 0
        }
        static T Numeric(T t) => t == T.None ? T.None : t.HasFlag(T.Float) ? T.Float : T.Int;
        static T Plus(T a, T b) => a == T.Str || b == T.Str ? T.Str : (a | b).HasFlag(T.Str) ? a | b : Numeric(a | b);
        T Type(Ex e) {
            switch (e.Op) {
                case "num": return e.Text.Contains('.') ? T.Float : T.Int;
                case "str": case "join": return T.Str;
                case "bool": case "not": case "and": case "or": return T.Bool;
                case "var": return types.TryGetValue(e.Text, out var t) ? t : e.Text.Equals("pi", StringComparison.OrdinalIgnoreCase) ? T.Float : T.None;
                case "neg": return Numeric(Type(e.A[0]));
                case "sum": return e.A.Select(Type).Aggregate(Plus);
                case "/": return T.Float;
                case "**": return Numeric(Type(e.A[0]) | Type(e.A[1])) == T.Int && e.A[1].Op == "num" ? T.Int : T.Float;
                case "call":
                    switch (e.Text) {
                        case "tostring": case "tochar": return T.Str;
                        case "toreal": return T.Float;
                        case "tekmi": case "ciftmi": return T.Bool;
                        case "abs": return e.A.Count == 1 ? Numeric(Type(e.A[0])) : T.Int;
                        default: return T.Int;
                    }
                default: return IsCompare(e.Op) ? T.Bool : Numeric(Type(e.A[0]) | Type(e.A[1]));
            }
        }

        // -------------------------------------------------------- runner → Python
        string Named(string name) {
            if (names.TryGetValue(name, out var n)) return n;
            if (names.Count >= MaxNames) throw Refuse("şemada çok fazla değişken var.", "the chart has too many variables.");
            return names[name] = SafeName(name, s => Keywords.Contains(s) || Taken.Contains(s) || !PlainName(s), used);
        }
        public string Fresh(string stem) => SafeName(stem, s => Keywords.Contains(s) || Taken.Contains(s) || names.ContainsKey(s), used);

        Ex Helper(string name, params Ex[] args) { helpers.Add(name); return Ex.Call(name, args); }
        InvalidDataException Mixed() => Refuse(at, "metinle sayıyı Python'da olmayan bir biçimde karıştırıyor.", "mixes text and numbers in a way Python does not.");
        Ex Rounded(Ex e, T t) => t.HasFlag(T.Float) ? Helper("_r", e) : e;

        // the value as text, as the runner writes it
        Ex Text(Ex e) {
            var t = Type(e);
            if (t == T.Bool) throw Refuse(at, "doğru/yanlış değerini yazıyor; çevrilmiyor.", "writes a true/false value, which is not translated.");
            return t == T.Str ? Value(e) : t == T.Int ? Ex.Call("str", Value(e)) : Helper("_sayi", Value(e));
        }
        Ex Concat(IEnumerable<Ex> parts) => parts.Select(Text).Aggregate((a, b) => new Ex("+", a, b));
        Ex Number(Ex e) { if (Type(e) == T.Str) throw Mixed(); return Value(e); }

        Ex Value(Ex e) {
            switch (e.Op) {
                case "num": case "str": case "bool": return e;
                case "var":
                    if (!types.ContainsKey(e.Text) && e.Text.Equals("pi", StringComparison.OrdinalIgnoreCase)) return new Ex("num", "3.14159265358979");
                    return new Ex("var", Named(e.Text));
                case "neg": return new Ex("neg", Number(e.A[0]));
                case "not": case "and": case "or": return Condition(e);
                case "join": return Concat(e.A);
                case "sum": return Sum(e);
                case "call": return Call(e);
            }
            if (IsCompare(e.Op)) return Compare(e);
            var type = Type(e);
            if (e.Op == "%") {
                // ((a % b + b) % b) is how Python's own % comes in
                if (e.A[0].Op == "sum" && e.A[0].Text == "++" && e.A[0].A[1].Same(e.A[1]) && e.A[0].A[0].Op == "%" && e.A[0].A[0].A[1].Same(e.A[1]))
                    return Rounded(new Ex("%", Number(e.A[0].A[0].A[0]), Number(e.A[1])), type);
                Ex a = Number(e.A[0]), b = Number(e.A[1]);
                return Rounded(e.A[0].Op == "num" && e.A[1].Op == "num" ? new Ex("%", a, b) : Helper("_kalan", a, b), type);
            }
            return Rounded(new Ex(e.Op, Number(e.A[0]), Number(e.A[1])), type);
        }
        Ex Sum(Ex e) {
            if (e.A.Any(a => Type(a) == T.Str)) {
                // the runner joins the parts between the + signs; a − stays inside its part
                var parts = new List<Ex>();
                for (int i = 0; i < e.A.Count; i++) {
                    if (i == 0 || e.Text[i] == '+') { parts.Add(e.A[i]); continue; }
                    var last = parts[^1];
                    if (last.Op != "sum") { var s = new Ex("sum", "+"); s.Add(last); parts[^1] = last = s; }
                    last.Text += "-"; last.Add(e.A[i]);
                }
                return Concat(parts);
            }
            Ex result = Number(e.A[0]);
            var type = Type(e.A[0]);
            for (int i = 1; i < e.A.Count; i++) {
                type = Plus(type, Type(e.A[i]));
                result = Rounded(new Ex(e.Text[i].ToString(), result, Number(e.A[i])), type);
            }
            return result;
        }
        Ex Call(Ex e) {
            string name = e.Text;
            int count = e.A.Count;
            if (name == "floor" && count == 1 && e.A[0].Op == "/" && Numeric(Type(e.A[0].A[0]) | Type(e.A[0].A[1])) == T.Int)
                return new Ex("//", Number(e.A[0].A[0]), Number(e.A[0].A[1]));
            if (count == 1) {
                var x = e.A[0];
                switch (name) {
                    case "abs": return Ex.Call("abs", Number(x));
                    case "int": return Ex.Call("int", Number(x));
                    case "toint": case "tointeger": return Ex.Call("int", Value(x));
                    case "toreal": return Ex.Call("float", Value(x));
                    case "tostring": return Text(x);
                    case "tochar" when x.Op == "num" && int.TryParse(x.Text, out int code) && code <= 0xFFFF && !char.IsSurrogate((char)code): return new Ex("str", ((char)code).ToString());
                    case "len" when Type(x) == T.Str: return Ex.Call("len", Value(x));
                    case "ciftmi": case "tekmi": return new Ex("==", new Ex("%", Number(x), new Ex("num", "2")), new Ex("num", name == "tekmi" ? "1" : "0"));
                }
            }
            throw Refuse(at, e.Text + "() fonksiyonunu kullanıyor; çevrilmiyor.", "uses " + e.Text + "(), which is not translated.");
        }
        Ex Compare(Ex e) {
            T a = Type(e.A[0]), b = Type(e.A[1]);
            if (a == T.Str || b == T.Str) {
                if ((a != T.Str && !a.HasFlag(T.Str)) || (b != T.Str && !b.HasFlag(T.Str))) throw Mixed();
                if (e.Op is not ("==" or "!=")) throw Refuse(at, "metinleri sıraya göre karşılaştırıyor; Python başka sıralar.", "compares texts by order, which Python sorts differently.");
            }
            // against 0 the sign of a remainder makes no difference
            if (e.Op is "==" or "!=" && e.A[0].Op == "%" && e.A[1].Op == "num" && e.A[1].Text == "0")
                return new Ex(e.Op, new Ex("%", Number(e.A[0].A[0]), Number(e.A[0].A[1])), e.A[1]);
            return new Ex(e.Op, Value(e.A[0]), Value(e.A[1]));
        }
        // strict: the result is stored, so and / or must give True or False, not one of their operands
        Ex Condition(Ex e, bool strict = true) {
            if (e.Op is "and" or "or") return new Ex(e.Op, Condition(e.A[0]), Condition(e.A[1]));
            if (e.Op == "not") return new Ex("not", Condition(e.A[0], false));
            if (e.Op == "bool" || IsCompare(e.Op) || Type(e) == T.Bool) return Value(e);
            if (!strict && e.Op == "var") return Value(e);
            return new Ex("!=", Number(e), new Ex("num", "0"));
        }

        // -------------------------------------------------------- statements
        public string ConditionText(Box b, bool negate) {
            at = b;
            var c = Condition(conditions[b], false);
            return PyText(negate ? new Ex("not", c) : c);
        }

        public void Statements(Box b, List<Py> into) {
            foreach (var a in acts[b]) {
                at = b;
                if (a.Kind == "comment") { Comment(a.Text, into); continue; }
                string line;
                if (a.Kind == "input") line = Input(a);
                else if (a.Kind == "print") {
                    var parts = a.Parts.Select(p => p.Op == "str" ? p : p.A[0]).ToList();
                    string args = "";
                    if (parts.Count == 1) {
                        var t = Type(parts[0]);
                        if (t == T.Bool) Text(parts[0]);
                        args = PyText(t == T.Str || t == T.Int ? Value(parts[0]) : Helper("_sayi", Value(parts[0])));
                    } else if (parts.Count > 1) args = PyText(Concat(parts));
                    line = "print(" + args + (a.NoNewline ? (args.Length > 0 ? ", " : "") + "end=\"\"" : "") + ")";
                } else line = Assignment(a);
                into.Add(new Py { Line = line });
                if (a.Kind == "input" && whole.Contains(a.Name) && a.Mode != "integer") into.Add(new Py { Line = Named(a.Name) + " = int(" + Named(a.Name) + ")" });
            }
        }

        string Input(Act a) {
            string prompt = string.IsNullOrEmpty(a.Text) ? "" : PyString(a.Text);
            string call = a.Mode switch {
                "integer" => "int(input(" + prompt + "))",
                "text" => "input(" + prompt + ")",
                "auto" => "_oku(" + prompt + ")",
                _ => "_ondalik(" + prompt + ")" };
            if (a.Mode == "auto") helpers.Add("_oku");
            if (a.Mode == "") helpers.Add("_ondalik");
            return Named(a.Name) + " = " + call;
        }

        string Assignment(Act a) {
            string name = Named(a.Name);
            var target = new Ex("var", a.Name);
            var type = Type(target);
            Ex Whole(Ex v, T t) => whole.Contains(a.Name) && t != T.Int ? Ex.Call("int", v) : v;

            if (a.Op == "=") {
                var t = Type(a.E);
                var v = t == T.Bool ? Ex.Call("int", Condition(a.E)) : Whole(Value(a.E), t);
                return name + " = " + PyText(v);
            }
            var e = a.Op == "+=" ? new Ex("sum", "++") : new Ex(a.Op.Substring(0, 1));
            e.Add(target); e.Add(a.E);
            if (a.Op == "+=" && type == T.Str) return name + " += " + PyText(Text(a.E));
            var result = Value(e);
            bool keep = a.Op != "%=" && result.Op != "call" && result.A[0].Op == "var" && !(whole.Contains(a.Name) && (Type(a.E) != T.Int || a.Op == "/="));
            if (keep) return name + " " + a.Op + " " + PyText(result.A[1]);
            return name + " = " + PyText(Whole(result, Type(e)));
        }

        void Comment(string text, List<Py> into) {
            foreach (var raw in (text ?? "").Replace("\r\n", "\n").Split('\n', '\r', '\u2028', '\u2029', '\u0085')) {
                var line = new string(raw.Where(c => c == '\t' || (!char.IsControl(c) && !Bidi(c))).ToArray()).Trim();
                // Python reads "coding: x" in the first two lines as the file's encoding
                line = Regex.Replace(line, @"coding([:=])", "coding $1");
                if (line.Length > 0) into.Add(new Py { Line = "# " + line });
            }
        }
    }

    static bool Bidi(char c) => (c >= '\u202A' && c <= '\u202E') || (c >= '\u2066' && c <= '\u2069');

    static string PyString(string s) {
        var sb = new StringBuilder("\"");
        foreach (char c in s) {
            if (c == '\\' || c == '"') sb.Append('\\').Append(c);
            else if (c == '\n') sb.Append("\\n");
            else if (c == '\r') sb.Append("\\r");
            else if (c == '\t') sb.Append("\\t");
            else if (c < 0x20 || (c >= 0x7F && c <= 0x9F)) sb.Append("\\x").Append(((int)c).ToString("x2"));
            else if (c is '\u2028' or '\u2029' || Bidi(c)) sb.Append("\\u").Append(((int)c).ToString("x4"));
            else sb.Append(c);
        }
        return sb.Append('"').ToString();
    }

    static int PyLevel(Ex e) => e.Op switch {
        "or" => 1, "and" => 2, "not" => 3, "+" or "-" => 5, "*" or "/" or "//" or "%" => 6, "neg" => 7, "**" => 8,
        _ => IsCompare(e.Op) ? 4 : 9 };

    static string PyText(Ex e) {
        string Sub(Ex a, int least) { var s = PyText(a); return PyLevel(a) < least ? "(" + s + ")" : s; }
        switch (e.Op) {
            case "num": case "var": case "bool": return e.Text;
            case "str": return PyString(e.Text);
            case "neg": return "-" + Sub(e.A[0], 7);
            case "not": return "not " + Sub(e.A[0], 3);
            case "call": return e.Text + "(" + string.Join(", ", e.A.Select(PyText)) + ")";
            case "**": return Sub(e.A[0], 9) + " ** " + Sub(e.A[1], 7);
            default:
                int level = PyLevel(e);
                if (level == 4) return Sub(e.A[0], 5) + " " + e.Op + " " + Sub(e.A[1], 5);
                return Sub(e.A[0], level) + " " + e.Op + " " + Sub(e.A[1], level + 1);
        }
    }

    // ------------------------------------------------------------------ arrows → if and while
    sealed class Flow {
        readonly Writer writer;
        public readonly List<Box> Boxes = new List<Box>();
        readonly Dictionary<Box, List<Box>> next = new Dictionary<Box, List<Box>>();   // a branch: yes, then no
        readonly Dictionary<Box, List<Box>> latches = new Dictionary<Box, List<Box>>();
        readonly Dictionary<Box, Box> meet = new Dictionary<Box, Box>();               // where all paths from a shape join again
        readonly HashSet<Box> done = new HashSet<Box>(), open = new HashSet<Box>();

        public Flow(Chart chart, Writer w) {
            writer = w;
            var byId = chart.Boxes.ToDictionary(b => b.Id);
            var outs = chart.Edges.ToLookup(e => e.From);
            var entry = Engine.Entry(chart) ?? throw Refuse("tek bir başlangıç şekli bulunamadı.", "no single start shape was found.");
            var queue = new Queue<Box>();
            var seen = new HashSet<Box> { entry };
            queue.Enqueue(entry);
            while (queue.Count > 0) {
                var b = queue.Dequeue();
                Boxes.Add(b);
                if (Boxes.Count > MaxShapes) throw Refuse("şema çok büyük.", "the chart is too large.");
                var edges = outs[b.Id].ToList();
                if (Engine.IsBranch(b.Kind)) {
                    var yes = edges.Where(e => Engine.IsYes(e.Label)).ToList();
                    var no = edges.Where(e => Engine.IsNo(e.Label)).ToList();
                    if (edges.Count != 2 || yes.Count != 1 || no.Count != 1) throw Refuse(b, "kararından Evet ve Hayır olmak üzere iki ok çıkmalı.", "decision must have two arrows, Yes and No.");
                    next[b] = new List<Box> { byId[yes[0].To], byId[no[0].To] };
                } else {
                    if (edges.Count > 1) throw Refuse(b, "şeklinden birden fazla ok çıkıyor.", "has more than one arrow leaving it.");
                    next[b] = b.Kind == Shape.End ? new List<Box>() : edges.Select(e => byId[e.To]).ToList();
                }
                foreach (var t in next[b]) if (seen.Add(t)) queue.Enqueue(t);
            }
            BackArrows(entry);
            Meets();
        }

        void BackArrows(Box entry) {
            var state = new Dictionary<Box, int> { [entry] = 1 };
            var stack = new Stack<(Box Box, int Next)>();
            stack.Push((entry, 0));
            while (stack.Count > 0) {
                var (b, i) = stack.Pop();
                if (i >= next[b].Count) { state[b] = 2; continue; }
                stack.Push((b, i + 1));
                var to = next[b][i];
                state.TryGetValue(to, out int s);
                if (s == 1) {
                    if (!latches.TryGetValue(to, out var list)) latches[to] = list = new List<Box>();
                    list.Add(b);
                } else if (s == 0) { state[to] = 1; stack.Push((to, 0)); }
            }
        }

        void Meets() {
            int n = Boxes.Count;
            var index = new Dictionary<Box, int>();
            for (int i = 0; i < n; i++) index[Boxes[i]] = i;
            var ends = new HashSet<Box>(Boxes.Where(b => next[b].Count == 0));
            for (bool grew = true; grew;) {
                grew = false;
                foreach (var b in Boxes) if (!ends.Contains(b) && next[b].Any(ends.Contains)) grew = ends.Add(b);
            }
            var trapped = Boxes.FirstOrDefault(b => !ends.Contains(b));
            if (trapped != null) throw Refuse(trapped, "çıkışı olmayan bir döngüde.", "is in a loop with no way out.");

            // post-dominators; position n stands for "the program has ended"
            var post = new BitArray[n + 1];
            for (int i = 0; i <= n; i++) post[i] = new BitArray(n + 1, i < n);
            post[n][n] = true;
            for (bool changed = true; changed;) {
                changed = false;
                for (int i = n - 1; i >= 0; i--) {
                    var to = next[Boxes[i]];
                    var set = new BitArray(post[to.Count == 0 ? n : index[to[0]]]);
                    if (to.Count > 1) set.And(post[index[to[1]]]);
                    set[i] = true;
                    for (int k = 0; k <= n; k++) if (set[k] != post[i][k]) { post[i] = set; changed = true; break; }
                }
            }
            var size = post.Select(p => p.Cast<bool>().Count(x => x)).ToArray();
            for (int i = 0; i < n; i++) {
                int best = n;
                for (int k = 0; k < n; k++) if (k != i && post[i][k] && size[k] > size[best]) best = k;
                meet[Boxes[i]] = best == n ? null : Boxes[best];
            }
        }

        public List<Py> Run() {
            var list = new List<Py>();
            Sequence(Boxes[0], null, true, 0, list);
            return list;
        }

        bool Reaches(Box from, List<Box> targets, Box avoid) {
            var seen = new HashSet<Box> { avoid };
            var queue = new Queue<Box>();
            if (seen.Add(from)) queue.Enqueue(from);
            while (queue.Count > 0) {
                var b = queue.Dequeue();
                if (targets.Contains(b)) return true;
                foreach (var t in next[b]) if (seen.Add(t)) queue.Enqueue(t);
            }
            return false;
        }

        static InvalidDataException Tangled(Box b) =>
            Refuse(b, "şekli yüzünden akış if / while yapısına çevrilemiyor.", "makes the flow impossible to write as if / while blocks.");

        // tail: nothing runs after this sequence, so it may end the program
        void Sequence(Box cur, Box stop, bool tail, int depth, List<Py> list) {
            if (depth > 60) throw Refuse("şema çok iç içe.", "the chart is nested too deeply.");
            while (cur != null && cur != stop) {
                if (open.Contains(cur)) throw Tangled(cur);
                bool branch = Engine.IsBranch(cur.Kind);
                if (latches.TryGetValue(cur, out var back) && !done.Contains(cur)) {
                    bool yes = branch && Reaches(next[cur][0], back, cur), no = branch && Reaches(next[cur][1], back, cur);
                    if (yes != no) {
                        done.Add(cur); open.Add(cur);
                        var loop = new Py { Block = "while" };
                        writer.Statements(cur, list);
                        loop.Line = writer.ConditionText(cur, no);
                        Sequence(next[cur][yes ? 0 : 1], cur, false, depth + 1, loop.Body);
                        writer.Statements(cur, loop.Body);
                        open.Remove(cur);
                        list.Add(loop);
                        cur = next[cur][yes ? 1 : 0];
                    } else cur = DoWhile(cur, back, depth, list);
                    continue;
                }
                if (!done.Add(cur)) throw Tangled(cur);
                writer.Statements(cur, list);
                if (branch) {
                    var join = meet[cur];
                    if (join == null && !tail) throw Tangled(cur);
                    var choice = new Py { Block = "if", Line = writer.ConditionText(cur, false) };
                    Sequence(next[cur][0], join, tail && join == null, depth + 1, choice.Body);
                    Sequence(next[cur][1], join, tail && join == null, depth + 1, choice.Else);
                    // "if c: pass / else: …" reads better turned round
                    if (choice.Body.Count == 0 && choice.Else.Count > 0) { choice.Line = writer.ConditionText(cur, true); choice.Body = choice.Else; choice.Else = new List<Py>(); }
                    list.Add(choice);
                    cur = join;
                    continue;
                }
                if (next[cur].Count == 0) {
                    if (!tail) throw Refuse(cur, "programı bir döngünün ya da kararın ortasında bitiriyor.", "ends the program in the middle of a loop or a decision.");
                    return;
                }
                cur = next[cur][0];
            }
        }

        Box DoWhile(Box first, List<Box> back, int depth, List<Py> list) {
            var latch = back[0];
            if (back.Count != 1 || !Engine.IsBranch(latch.Kind) || latch == first) throw Tangled(first);
            bool yes = next[latch][0] == first;
            var after = next[latch][yes ? 1 : 0];
            string again = writer.Fresh(Lang.Pick("tekrar", "again"));
            var loop = new Py { Block = "while", Line = again };
            open.Add(latch);
            latches.Remove(first);
            Sequence(first, latch, false, depth + 1, loop.Body);
            open.Remove(latch);
            if (!done.Add(latch)) throw Tangled(latch);
            writer.Statements(latch, loop.Body);
            loop.Body.Add(new Py { Line = again + " = " + writer.ConditionText(latch, !yes) });
            list.Add(new Py { Line = again + " = True" });
            list.Add(loop);
            return after;
        }
    }
}
