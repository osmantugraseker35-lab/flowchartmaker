using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Akis;

// .kdv is plain Python source (UTF-8, LF), as the separate program Kodevi saves it. KdvRead turns a small part of
// Python into a chart and KdvWrite turns a chart back into Python. Nothing is ever executed here.
static partial class Kdv {
    [Flags] enum T { None = 0, Int = 1, Float = 2, Str = 4, Bool = 8 }

    // Op: num, str, bool, var, neg, not, call, join, sum (engine rules only), and, or, comparisons, + - * / // % **
    const int MaxDepth = 300;
    sealed class TooDeep : Exception { }

    sealed class Ex {
        public string Op, Text;
        readonly List<Ex> children = new List<Ex>();
        public IReadOnlyList<Ex> A => children;
        // Nodes as a walk visits them: one used twice counts twice. Everything that walks a tree costs this much.
        public int Size { get; private set; } = 1;
        // every walk is recursive: a long enough x % x % x … would end the process with a stack overflow
        public int Depth { get; private set; } = 1;
        public Ex(string op, string text = null) { Op = op; Text = text; }
        public Ex(string op, Ex a) { Op = op; Add(a); }
        public Ex(string op, Ex a, Ex b) { Op = op; Add(a); Add(b); }
        // a child is complete before it is added
        public void Add(Ex child) {
            if (child.Depth >= MaxDepth) throw new TooDeep();
            children.Add(child);
            Size = Math.Min(Size + child.Size, 1000000);
            Depth = Math.Max(Depth, child.Depth + 1);
        }
        public void AddRange(IEnumerable<Ex> items) { foreach (var e in items) Add(e); }
        public static Ex Call(string name, params Ex[] args) { var e = new Ex("call", name); e.AddRange(args); return e; }
        public bool Same(Ex o) => Op == o.Op && Text == o.Text && A.Count == o.A.Count && A.Zip(o.A).All(p => p.First.Same(p.Second));
    }

    static bool IsCompare(string op) => op is "==" or "!=" or "<" or "<=" or ">" or ">=";

    // The functions exported code may need. The reader knows them only word for word.
    static readonly (string Name, string Code)[] Helpers = {
        ("_r", "def _r(x):\n    return float(format(x, \".15g\")) if isinstance(x, float) else x\n"),
        ("_sayi", "def _sayi(x):\n    if isinstance(x, str):\n        return x\n    if x != x:\n        return \"tanımsız\"\n    if x == int(x) and abs(x) <= 2 ** 53:\n        return str(int(x))\n    return format(x, \".15g\").replace(\".\", \",\").replace(\"e\", \"E\")\n"),
        ("_kalan", "def _kalan(a, b):\n    k = abs(a) % abs(b)\n    return -k if a < 0 else k\n"),
        ("_ondalik", "def _ondalik(soru=\"\"):\n    return float(input(soru).strip().replace(\",\", \".\"))\n"),
        ("_oku", "def _oku(soru=\"\"):\n    s = input(soru)\n    t = s.strip().replace(\",\", \".\")\n    u = t[1:] if t[:1] in (\"+\", \"-\") else t\n    if u.isascii() and u.replace(\".\", \"\", 1).isdigit():\n        return float(t) if \".\" in t else int(t)\n    return s\n"),
    };

    static readonly HashSet<string> Keywords = new HashSet<string>(StringComparer.Ordinal) {
        "False", "None", "True", "and", "as", "assert", "async", "await", "break", "class", "continue", "def", "del", "elif",
        "else", "except", "finally", "for", "from", "global", "if", "import", "in", "is", "lambda", "nonlocal", "not", "or",
        "pass", "raise", "return", "try", "while", "with", "yield" };
    static readonly HashSet<string> Taken = new HashSet<string>(
        Helpers.Select(h => h.Name).Concat(new[] { "__debug__", "abs", "float", "format", "input", "int", "isinstance", "len", "print", "range", "str" }), StringComparer.Ordinal);

    // a name both Python and the runner read as a variable
    static bool PlainName(string s) {
        if (s.Length == 0 || !(s[0] == '_' || IsLetter(s[0])) || !s.All(c => c == '_' || IsLetter(c) || (c >= '0' && c <= '9'))) return false;
        return s.IsNormalized(NormalizationForm.FormKC);
    }
    static bool IsLetter(char c) {
        var k = char.GetUnicodeCategory(c);
        return k is UnicodeCategory.UppercaseLetter or UnicodeCategory.LowercaseLetter or UnicodeCategory.TitlecaseLetter or UnicodeCategory.OtherLetter;
    }
    static string SafeName(string name, Func<string, bool> reserved, HashSet<string> used) {
        var sb = new StringBuilder(name.Normalize(NormalizationForm.FormKC));
        for (int i = 0; i < sb.Length; i++) if (!(sb[i] == '_' || IsLetter(sb[i]) || (sb[i] >= '0' && sb[i] <= '9'))) sb[i] = '_';
        if (sb.Length == 0 || (sb[0] >= '0' && sb[0] <= '9')) sb.Insert(0, '_');
        string stem = sb.ToString(), result = stem;
        for (int n = 1; reserved(result) || used.Contains(result); n++) result = stem + (n == 1 ? "_" : "_" + n);
        used.Add(result);
        return result;
    }
}
