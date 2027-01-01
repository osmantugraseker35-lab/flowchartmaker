using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Akis;

static partial class Kdv {
    const int MaxBytes = 200000, MaxLines = 3000, MaxTokens = 300, MaxBlocks = 15, MaxElif = 50, MaxShapes = 600, MaxParens = 24;
    // one expression as the runner gets it, the text of one shape and the variables of a program
    const int MaxNodes = 600, MaxRule = 2000, MaxNames = 200;

    static InvalidDataException Fail(int line, string tr, string en) =>
        new InvalidDataException(Lang.Pick("Satır " + line + ": " + tr, "Line " + line + ": " + en));
    static InvalidDataException TooBig(int line) => Fail(line, "ifade çok büyük.", "the expression is too large.");
    static InvalidDataException Unsupported(int line, string what) =>
        Fail(line, what + " desteklenmiyor.", what + " is not supported.");

    public static Chart Read(Stream stream) {
        var bytes = new byte[MaxBytes + 1];
        int size = 0, n;
        while (size < bytes.Length && (n = stream.Read(bytes, size, bytes.Length - size)) > 0) size += n;
        if (size > MaxBytes) throw new InvalidDataException(Lang.Pick("Python dosyası çok büyük (en fazla 200 KB).", "The Python file is too large (200 KB at most)."));
        string text;
        try { text = new UTF8Encoding(false, true).GetString(bytes, 0, size); }
        catch (DecoderFallbackException) { throw new InvalidDataException(Lang.Pick("Dosya UTF-8 değil.", "The file is not UTF-8.")); }
        return Parse(text);
    }

    // ------------------------------------------------------------------ lines and tokens
    sealed class Tok {
        public char Kind;               // n name, d number, s string, f f-string, o operator
        public string Text;
        public List<Tok[]> Holes;       // f-string: tokens of each {…}; Parts has one more item than Holes
        public List<string> Parts;
    }
    sealed class Line {
        public int No, Wide, Narrow;    // indentation with tabs as 8 and as 1
        public List<Tok> Toks = new List<Tok>();
        public List<string> Comments = new List<string>();
    }

    static readonly string[] Operators = {
        "**=", "//=", "<<=", ">>=", "!=", "==", "<=", ">=", "->", "+=", "-=", "*=", "/=", "%=", "&=", "|=", "^=", "@=", ":=", "**", "//", "<<", ">>",
        "+", "-", "*", "/", "%", "=", "<", ">", "(", ")", "[", "]", "{", "}", ",", ":", ".", ";", "@", "&", "|", "^", "~" };

    sealed class Lexer {
        readonly string s;
        int i, no = 1;
        public readonly List<Line> Lines = new List<Line>();
        public readonly List<string> Rest = new List<string>();   // comments after the last statement
        public Lexer(string source) { s = source; }

        char Peek(int k = 0) => i + k < s.Length ? s[i + k] : '\0';

        public void Run() {
            var comments = new List<string>();
            while (i < s.Length) {
                int wide = 0, narrow = 0;
                for (; Peek() is ' ' or '\t'; i++) { wide = Peek() == '\t' ? (wide / 8 + 1) * 8 : wide + 1; narrow++; }
                if (Peek() == '#') comments.Add(Comment());
                if (i >= s.Length) break;
                if (s[i] == '\n') { i++; no++; continue; }
                var line = new Line { No = no, Wide = wide, Narrow = narrow, Comments = comments };
                comments = new List<string>();
                int depth = 0;
                while (i < s.Length && !(s[i] == '\n' && depth == 0)) {
                    char c = s[i];
                    if (c is ' ' or '\t') i++;
                    else if (c == '\n') { i++; no++; }
                    else if (c == '#') line.Comments.Add(Comment());
                    else if (c == '\\' && Peek(1) == '\n') { i += 2; no++; }
                    else {
                        var t = Token();
                        if (t.Kind == 'o') { if (t.Text is "(" or "[" or "{") depth++; else if (t.Text is ")" or "]" or "}") depth--; }
                        line.Toks.Add(t);
                        if (line.Toks.Count > MaxTokens) throw Fail(line.No, "satır çok uzun.", "the line is too long.");
                    }
                }
                if (depth > 0) throw Fail(line.No, "kapanmamış parantez.", "unclosed bracket.");
                i++; no++;
                if (line.Toks.Count == 0) { comments = line.Comments; continue; }   // a lone backslash
                Lines.Add(line);
                if (Lines.Count > MaxLines) throw Fail(line.No, "dosyada çok fazla satır var.", "the file has too many lines.");
            }
            Rest.AddRange(comments);
        }

        string Comment() {
            int start = ++i;
            while (i < s.Length && s[i] != '\n') i++;
            return s.Substring(start, i - start).Trim();
        }

        Tok Token() {
            char c = s[i];
            if (c == '_' || char.IsLetter(c)) {
                int start = i;
                while (i < s.Length && (s[i] == '_' || char.IsLetterOrDigit(s[i]) || char.GetUnicodeCategory(s[i]) is UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark)) i++;
                string word = s.Substring(start, i - start);
                if (Peek() is '"' or '\'') {
                    string prefix = word.ToLowerInvariant();
                    if (prefix is "f") return Text(false, true);
                    if (prefix is "r" or "u") return Text(prefix == "r", false);
                    throw Unsupported(no, word + "\"…\"");
                }
                return new Tok { Kind = 'n', Text = word };
            }
            if (char.IsDigit(c) || (c == '.' && char.IsDigit(Peek(1)))) {
                int start = i;
                while (i < s.Length && (char.IsLetterOrDigit(s[i]) || s[i] == '.' || s[i] == '_' || ((s[i] == '+' || s[i] == '-') && s[i - 1] is 'e' or 'E'))) i++;
                return new Tok { Kind = 'd', Text = s.Substring(start, i - start) };
            }
            if (c is '"' or '\'') return Text(false, false);
            foreach (var op in Operators)
                if (string.CompareOrdinal(s, i, op, 0, op.Length) == 0) { i += op.Length; return new Tok { Kind = 'o', Text = op }; }
            throw Fail(no, "anlaşılmayan karakter (U+" + ((int)c).ToString("X4") + ").", "unexpected character (U+" + ((int)c).ToString("X4") + ").");
        }

        Tok Text(bool raw, bool format) {
            char q = s[i];
            bool triple = Peek(1) == q && Peek(2) == q;
            i += triple ? 3 : 1;
            var sb = new StringBuilder();
            var tok = new Tok { Kind = format ? 'f' : 's', Parts = new List<string>(), Holes = new List<Tok[]>() };
            while (true) {
                if (i >= s.Length || (s[i] == '\n' && !triple)) throw Fail(no, "metnin tırnağı kapanmamış.", "unterminated string.");
                char c = s[i];
                if (c == q && (!triple || (Peek(1) == q && Peek(2) == q))) { i += triple ? 3 : 1; break; }
                if (c == '\n') no++;
                if (c == '\\' && i + 1 < s.Length) {
                    if (raw) { sb.Append(c).Append(s[i + 1]); if (s[i + 1] == '\n') no++; i += 2; }
                    else Escape(sb);
                } else if (format && (c == '{' || c == '}')) {
                    if (Peek(1) == c) { sb.Append(c); i += 2; continue; }
                    if (c == '}') throw Fail(no, "f-metninde tek '}'.", "single '}' in an f-string.");
                    i++;
                    tok.Parts.Add(sb.ToString()); sb.Clear();
                    tok.Holes.Add(Hole(q));
                } else { sb.Append(c); i++; }
            }
            tok.Text = sb.ToString(); tok.Parts.Add(tok.Text);
            return tok;
        }

        Tok[] Hole(char quote) {
            var toks = new List<Tok>();
            int depth = 0;
            while (true) {
                while (Peek() == ' ') i++;
                char c = Peek();
                if (c == '\0' || c == '\n' || c == quote || c == '#' || c == '\\') throw Fail(no, "f-metnindeki { } okunamadı.", "the { } in the f-string could not be read.");
                if (c == '}' && depth == 0) { i++; break; }
                if (depth == 0 && (c == ':' || (c == '!' && Peek(1) != '='))) throw Unsupported(no, Lang.Pick("f-metninde biçim belirtimi", "a format spec in an f-string"));
                if (c is '"' or '\'') toks.Add(Text(false, false));
                else if (c is 'f' or 'F' && Peek(1) is '"' or '\'') throw Unsupported(no, Lang.Pick("iç içe f-metni", "a nested f-string"));
                else {
                    var t = Token();
                    if (t.Text is "(" or "[" or "{") depth++; else if (t.Text is ")" or "]" or "}") depth--;
                    if (t.Text == "=" && depth == 0) throw Unsupported(no, "f\"{x=}\"");
                    toks.Add(t);
                }
                if (toks.Count > MaxTokens) throw Fail(no, "satır çok uzun.", "the line is too long.");
            }
            return toks.ToArray();
        }

        void Escape(StringBuilder sb) {
            char e = s[i + 1]; i += 2;
            switch (e) {
                case '\n': no++; return;
                case '\\': case '\'': case '"': sb.Append(e); return;
                case 'a': sb.Append('\a'); return;
                case 'b': sb.Append('\b'); return;
                case 'f': sb.Append('\f'); return;
                case 'n': sb.Append('\n'); return;
                case 'r': sb.Append('\r'); return;
                case 't': sb.Append('\t'); return;
                case 'v': sb.Append('\v'); return;
                case 'N': throw Unsupported(no, "\\N{…}");
            }
            if (e >= '0' && e <= '7') {
                int v = e - '0';
                for (int k = 0; k < 2 && Peek() >= '0' && Peek() <= '7'; k++) v = v * 8 + (s[i++] - '0');
                sb.Append((char)v); return;
            }
            int digits = e == 'x' ? 2 : e == 'u' ? 4 : e == 'U' ? 8 : 0;
            if (digits == 0) { sb.Append('\\').Append(e); return; }   // as Python keeps an unknown escape
            if (i + digits > s.Length || !int.TryParse(s.AsSpan(i, digits), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out int code) ||
                code < 0 || code > 0x10FFFF || (code >= 0xD800 && code <= 0xDFFF))
                throw Fail(no, "geçersiz \\" + e + " kaçışı.", "invalid \\" + e + " escape.");
            i += digits;
            sb.Append(char.ConvertFromUtf32(code));
        }
    }

    // ------------------------------------------------------------------ statements
    sealed class St {
        public string Kind;             // comment, assign, input, print, if, while, for
        public int No;
        public string Name, Op, Mode, Text;   // Text: comment, prompt or print's end
        public Ex E, Stop, Step;
        public bool Seen;               // for: the variable is read outside the loop
        public List<Ex> Parts;          // print
        public List<St> Body = new List<St>(), Else = new List<St>();
    }

    sealed class Reader {
        readonly List<Line> lines;
        int at, blocks, elifs, count;
        Tok[] toks; int pos, no, depth;
        public Reader(List<Line> l) { lines = l; }

        public List<St> Program() {
            if (lines.Count > 0 && lines[0].Wide > 0) throw Fail(lines[0].No, "beklenmeyen girinti.", "unexpected indent.");
            var list = Block(0, 0);
            if (at < lines.Count) throw Fail(lines[at].No, "beklenmeyen girinti.", "unexpected indent.");
            return list;
        }

        List<St> Block(int wide, int narrow) {
            var list = new List<St>();
            while (at < lines.Count) {
                var l = lines[at];
                if (l.Wide < wide) break;
                if (l.Wide != wide || l.Narrow != narrow) throw Fail(l.No, "girinti tutarsız.", "inconsistent indentation.");
                at++;
                Comments(l, list);
                try { Statement(l, list); }
                catch (TooDeep) { throw TooBig(l.No); }
            }
            return list;
        }

        static void Comments(Line l, List<St> list) {
            foreach (var c in l.Comments) if (c.Length > 0) list.Add(new St { Kind = "comment", No = l.No, Text = c });
            l.Comments = new List<string>();
        }

        bool Is(string text) => pos < toks.Length && toks[pos].Kind != 's' && toks[pos].Kind != 'f' && toks[pos].Text == text;
        bool Take(string text) { if (!Is(text)) return false; pos++; return true; }
        void Need(string text) { if (!Take(text)) throw Fail(no, "'" + text + "' bekleniyordu.", "'" + text + "' was expected."); }
        void Count() { if (++count > MaxShapes) throw Fail(no, "program çok uzun (en fazla " + MaxShapes + " adım).", "the program is too long (" + MaxShapes + " steps at most)."); }

        void Statement(Line l, List<St> list) {
            toks = l.Toks.ToArray(); pos = 0; no = l.No;
            var head = toks[0].Kind == 'n' ? toks[0].Text : "";
            if (head == "if") { pos++; list.Add(If(l)); }
            else if (head == "while") {
                pos++; Count();
                var st = new St { Kind = "while", No = no, E = Expression() };
                st.Body = Body(l);
                NoElse(l);
                list.Add(st);
            } else if (head == "for") {
                pos++; Count();
                var st = new St { Kind = "for", No = no, Name = Target() };
                if (!Take("in") || !Take("range") || !Take("(")) throw Fail(no, "for yalnızca range(...) ile desteklenir.", "for is supported with range(...) only.");
                var args = new List<Ex>();
                while (!Take(")")) { args.Add(Expression()); if (!Take(",")) { Need(")"); break; } }
                if (args.Count < 1 || args.Count > 3) throw Fail(no, "range 1–3 değer alır.", "range takes 1 to 3 values.");
                st.E = args.Count == 1 ? new Ex("num", "0") : args[0];
                st.Stop = args.Count == 1 ? args[0] : args[1];
                st.Step = args.Count == 3 ? args[2] : new Ex("num", "1");
                st.Body = Body(l);
                NoElse(l);
                list.Add(st);
            } else if (head is "elif" or "else") throw Fail(no, "eşi olmayan " + head + ".", head + " without a matching if.");
            else if (head is "def" or "class" or "import" or "from" or "try" or "except" or "finally" or "break" or "continue" or "return" or "with" or
                     "raise" or "global" or "nonlocal" or "del" or "assert" or "lambda" or "yield" or "async" or "await") throw Unsupported(no, head);
            else if (toks[0].Text == "@") throw Unsupported(no, "@");
            else Simple(list);
        }

        void NoElse(Line l) {
            if (at < lines.Count && lines[at].Wide == l.Wide && lines[at].Toks[0].Text == "else") throw Unsupported(lines[at].No, Lang.Pick("döngüde else", "else on a loop"));
        }

        St If(Line l) {
            Count();
            var st = new St { Kind = "if", No = no, E = Expression() };
            st.Body = Body(l);
            if (at < lines.Count && lines[at].Wide == l.Wide && lines[at].Narrow == l.Narrow && lines[at].Toks[0].Kind == 'n' && lines[at].Toks[0].Text is "elif" or "else") {
                var next = lines[at++];
                var moved = new List<St>();
                Comments(next, moved);
                toks = next.Toks.ToArray(); pos = 1; no = next.No;
                if (toks[0].Text == "elif") {
                    if (++elifs > MaxElif) throw Fail(no, "çok uzun elif zinciri.", "the elif chain is too long.");
                    st.Else.AddRange(moved);
                    st.Else.Add(If(next));
                    elifs--;
                } else {
                    st.Else = Body(next);
                    st.Else.InsertRange(0, moved);
                }
            }
            return st;
        }

        // what follows the ':' of a header line
        List<St> Body(Line header) {
            Need(":");
            var list = new List<St>();
            if (pos < toks.Length) { Simple(list); return list; }
            if (at >= lines.Count || lines[at].Wide <= header.Wide || lines[at].Narrow <= header.Narrow) throw Fail(no, "girintili blok bekleniyordu.", "an indented block was expected.");
            if (++blocks > MaxBlocks) throw Fail(no, "bloklar çok iç içe.", "the blocks are nested too deeply.");
            list = Block(lines[at].Wide, lines[at].Narrow);
            blocks--;
            return list;
        }

        // one or more small statements separated by ';', up to the end of the line
        void Simple(List<St> list) {
            do {
                if (pos >= toks.Length) break;
                if (Take("pass")) continue;
                if (toks[pos].Kind == 'n' && (Keywords.Contains(toks[pos].Text) || toks[pos].Text is "if" or "while" or "for") && toks[pos].Text is not ("True" or "False" or "None" or "not"))
                    throw Unsupported(no, toks[pos].Text);
                Count();
                if (Take("print")) list.Add(Print());
                else list.Add(Assign());
            } while (Take(";"));
            if (pos < toks.Length) throw Fail(no, "anlaşılamayan ifade: " + toks[pos].Text, "could not understand: " + toks[pos].Text);
        }

        string Target() {
            if (pos >= toks.Length || toks[pos].Kind != 'n') throw Fail(no, "değişken adı bekleniyordu.", "a variable name was expected.");
            string name = toks[pos++].Text.Normalize(NormalizationForm.FormKC);
            if (Keywords.Contains(name) || Taken.Contains(name)) throw Fail(no, "'" + name + "' değişken adı olarak kullanılamaz.", "'" + name + "' cannot be used as a variable name.");
            return name;
        }

        St Assign() {
            if (pos + 1 >= toks.Length || toks[pos].Kind != 'n' || toks[pos + 1].Kind != 'o' || !toks[pos + 1].Text.EndsWith("=") || toks[pos + 1].Text is "==" or "!=" or "<=" or ">=")
                throw Unsupported(no, pos + 1 < toks.Length && toks[pos + 1].Text is "(" or "." ? toks[pos].Text + toks[pos + 1].Text + "…" : Lang.Pick("bu satır", "this line"));
            var st = new St { Kind = "assign", No = no, Name = Target() };
            string op = toks[pos++].Text;
            if (op == "=") {
                if (pos + 1 < toks.Length && toks[pos].Kind == 'n' && toks[pos + 1].Kind == 'o' && toks[pos + 1].Text == "=") throw Unsupported(no, Lang.Pick("zincirli atama", "chained assignment"));
                if (InputCall(st)) return st;
            } else if (op is not ("+=" or "-=" or "*=" or "/=" or "//=" or "%=" or "**=")) throw Unsupported(no, op);
            st.Op = op;
            st.E = Expression();
            if (Is("=")) throw Unsupported(no, Lang.Pick("zincirli atama", "chained assignment"));
            return st;
        }

        // x = input("…"), int(input()), float(input()), str(input()) and the helpers of exported code
        bool InputCall(St st) {
            int save = pos;
            string wrap = pos < toks.Length && toks[pos].Kind == 'n' && toks[pos].Text is "int" or "float" or "str" ? toks[pos].Text : null;
            if (wrap != null) { pos++; if (!Take("(")) { pos = save; return false; } }
            string call = pos < toks.Length && toks[pos].Kind == 'n' && toks[pos].Text is "input" or "_oku" or "_ondalik" ? toks[pos++].Text : null;
            if (call == null || !Take("(") || (wrap != null && call != "input")) { pos = save; return false; }
            if (pos < toks.Length && toks[pos].Kind == 's') st.Text = toks[pos++].Text;
            if (!Take(")") || (wrap != null && !Take(")")) || (pos < toks.Length && !Is(";")))
                throw Fail(no, "input yalnızca tek başına ya da int/float/str içinde, sabit bir soru metniyle desteklenir.", "input is supported alone or inside int/float/str, with a fixed prompt text only.");
            st.Kind = "input";
            st.Mode = call == "_oku" ? "auto" : call == "_ondalik" || wrap == "float" ? "" : wrap == "int" ? "integer" : "text";
            return true;
        }

        St Print() {
            var st = new St { Kind = "print", No = no, Parts = new List<Ex>() };
            Need("(");
            var args = new List<Ex>();
            string sep = " ", end = "\n";
            bool named = false;
            while (!Take(")")) {
                if (pos + 1 < toks.Length && toks[pos].Kind == 'n' && toks[pos + 1].Text == "=" && toks[pos + 1].Kind == 'o') {
                    string key = toks[pos].Text; pos += 2;
                    if ((key != "sep" && key != "end") || pos >= toks.Length || toks[pos].Kind != 's') throw Fail(no, "print içinde yalnızca sabit metinli sep= ve end= desteklenir.", "print supports only sep= and end= with fixed text.");
                    if (key == "sep") sep = toks[pos++].Text; else end = toks[pos++].Text;
                    named = true;
                } else {
                    if (named) throw Fail(no, "sep= ve end= en sonda olmalı.", "sep= and end= must come last.");
                    if (Is("*")) throw Unsupported(no, "print(*…)");
                    args.Add(Expression());
                }
                if (!Take(",")) { Need(")"); break; }
            }
            for (int i = 0; i < args.Count; i++) {
                if (i > 0 && sep.Length > 0) st.Parts.Add(new Ex("str", sep));
                st.Parts.Add(args[i]);
            }
            // the runner either ends the line or writes the next output after this one
            if (end.EndsWith("\n")) end = end.Substring(0, end.Length - 1); else st.Mode = "noNewline";
            if (end.Length > 0) st.Parts.Add(new Ex("str", end));
            return st;
        }

        // ---------------------------------------------------------- expressions
        public Ex Expression() {
            if (++depth > 40) throw Fail(no, "ifade çok derin.", "the expression is nested too deeply.");
            var e = Junction("or");
            if (Is("if")) throw Unsupported(no, Lang.Pick("tek satırlık if/else ifadesi", "a conditional expression"));
            // a < b < c uses b twice, so chains inside chains double with every level
            if (e.Size > MaxNodes) throw TooBig(no);
            depth--;
            return e;
        }
        Ex Junction(string op) {
            var e = op == "or" ? Junction("and") : Negation();
            while (Take(op)) e = new Ex(op, e, op == "or" ? Junction("and") : Negation());
            return e;
        }
        Ex Negation() {
            if (!Take("not")) return Comparison();
            if (++depth > 40) throw Fail(no, "ifade çok derin.", "the expression is nested too deeply.");
            var e = new Ex("not", Negation());
            depth--;
            return e;
        }
        Ex Comparison() {
            var left = Binary(1);
            Ex result = null;
            while (pos < toks.Length && toks[pos].Kind == 'o' && IsCompare(toks[pos].Text)) {
                string op = toks[pos++].Text;
                var right = Binary(1);
                var one = new Ex(op, left, right);     // a < b < c is a < b and b < c: nothing here has side effects
                result = result == null ? one : new Ex("and", result, one);
                left = right;
            }
            if (Is("in") || Is("is") || Is("not")) throw Unsupported(no, toks[pos].Text);
            if (Is("&") || Is("|") || Is("^") || Is("<<") || Is(">>")) throw Unsupported(no, toks[pos].Text);
            return result ?? left;
        }
        Ex Binary(int level) {
            var e = level == 1 ? Binary(2) : Unary();
            while (pos < toks.Length && toks[pos].Kind == 'o' && (level == 1 ? toks[pos].Text is "+" or "-" : toks[pos].Text is "*" or "/" or "//" or "%")) {
                string op = toks[pos++].Text;
                e = new Ex(op, e, level == 1 ? Binary(2) : Unary());
            }
            return e;
        }
        Ex Unary() {
            if (++depth > 40) throw Fail(no, "ifade çok derin.", "the expression is nested too deeply.");
            Ex e;
            if (Take("-")) e = new Ex("neg", Unary());
            else if (Take("+")) e = Unary();
            else if (Is("~")) throw Unsupported(no, "~");
            else {
                e = Atom();
                if (Take("**")) e = new Ex("**", e, Unary());
            }
            depth--;
            return e;
        }
        Ex Atom() {
            if (pos >= toks.Length) throw Fail(no, "ifade eksik.", "the expression is incomplete.");
            var t = toks[pos++];
            Ex e;
            if (t.Kind == 'd') e = Number(t.Text);
            else if (t.Kind is 's' or 'f') {
                var parts = new List<Ex>();
                do {
                    if (t.Kind == 's') parts.Add(new Ex("str", t.Text));
                    else {
                        for (int i = 0; i < t.Holes.Count; i++) {
                            parts.Add(new Ex("str", t.Parts[i]));
                            parts.Add(Ex.Call("str", Inner(t.Holes[i])));
                        }
                        parts.Add(new Ex("str", t.Parts[t.Holes.Count]));
                    }
                    t = pos < toks.Length && toks[pos].Kind is 's' or 'f' ? toks[pos++] : null;   // "a" "b" is one text
                } while (t != null);
                parts.RemoveAll(p => p.Op == "str" && p.Text.Length == 0);
                if (parts.Count == 0) e = new Ex("str", "");
                else if (parts.Count == 1) e = parts[0];
                else { e = new Ex("join"); e.AddRange(parts); }
            } else if (t.Text == "(" && t.Kind == 'o') {
                e = Expression();
                if (Is(",")) throw Unsupported(no, Lang.Pick("demet (tuple)", "a tuple"));
                Need(")");
            } else if (t.Text is "[" or "{") throw Unsupported(no, Lang.Pick("liste / sözlük", "a list or dictionary"));
            else if (t.Kind == 'n' && t.Text is "True" or "False") e = new Ex("bool", t.Text);
            else if (t.Kind == 'n' && !Keywords.Contains(t.Text)) {
                if (Is("(")) e = Call(t.Text);
                else e = new Ex("var", t.Text.Normalize(NormalizationForm.FormKC));
            } else throw Unsupported(no, t.Text);
            if (Is("[")) throw Unsupported(no, Lang.Pick("dizin / dilim [ ]", "indexing [ ]"));
            if (Is(".")) throw Unsupported(no, Lang.Pick("yöntem çağrısı (.)", "method calls (.)"));
            if (Is("(")) throw Unsupported(no, Lang.Pick("bu çağrı", "this call"));
            return e;
        }
        Ex Call(string name) {
            pos++;
            if (name == "input") throw Fail(no, "input yalnızca 'x = input(...)' biçiminde desteklenir.", "input is supported as 'x = input(...)' only.");
            if (name is not ("int" or "float" or "str" or "abs" or "len" or "_r" or "_sayi" or "_kalan")) throw Unsupported(no, name + "()");
            var args = new List<Ex> { Expression() };
            if (Take(",")) args.Add(Expression());
            Need(")");
            if (args.Count != (name == "_kalan" ? 2 : 1)) throw Unsupported(no, name + "()");
            return Ex.Call(name, args.ToArray());
        }
        Ex Inner(Tok[] hole) {
            var (t, p) = (toks, pos);
            toks = hole; pos = 0;
            var e = Expression();
            if (pos < toks.Length) throw Fail(no, "f-metnindeki { } okunamadı.", "the { } in the f-string could not be read.");
            (toks, pos) = (t, p);
            return e;
        }
        Ex Number(string text) {
            string s = text.Replace("_", "");
            double v;
            if (Regex.IsMatch(s, @"^0[xXoObB]")) {
                try { v = Convert.ToInt64(s.Substring(2), char.ToLowerInvariant(s[1]) == 'x' ? 16 : char.ToLowerInvariant(s[1]) == 'o' ? 8 : 2); }
                catch (Exception ex) when (ex is FormatException or OverflowException or ArgumentException) { throw Unsupported(no, text); }
            } else if (Regex.IsMatch(s, @"^0+[1-9]\d*$") || !Regex.IsMatch(s, @"^(\d+(\.\d*)?|\.\d+)([eE][+-]?\d+)?$") || !double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v)) throw Unsupported(no, text);
            bool whole = s.IndexOfAny(new[] { '.', 'e', 'E' }) < 0 || Regex.IsMatch(s, @"^0[xX]");
            if (double.IsInfinity(v) || Math.Abs(v) > Arithmetic.MaxExactInteger || Arithmetic.R(v) != v)
                throw Fail(no, "sayı çok büyük ya da 15 basamaktan uzun: " + text, "the number is too large or longer than 15 digits: " + text);
            string plain = v.ToString("0.##############################", CultureInfo.InvariantCulture);
            if (double.Parse(plain, CultureInfo.InvariantCulture) != v) throw Unsupported(no, text);
            if (!whole && plain.IndexOf('.') < 0) plain += ".0";
            return new Ex("num", plain);
        }
    }

    // ------------------------------------------------------------------ meaning: types and what the runner would do differently
    sealed class Meaning {
        readonly Dictionary<string, T> types = new Dictionary<string, T>(StringComparer.Ordinal);
        public readonly Dictionary<string, string> Names = new Dictionary<string, string>(StringComparer.Ordinal);
        readonly HashSet<string> used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int no;

        public string Name(string python) {
            if (Names.TryGetValue(python, out var n)) return n;
            if (Names.Count >= MaxNames) throw Fail(no, "çok fazla değişken var.", "there are too many variables.");
            return Names[python] = SafeName(python, s => Engine.ReadBoolean(s, out _) || s.Equals("pi", StringComparison.OrdinalIgnoreCase) || s.Equals("xor", StringComparison.OrdinalIgnoreCase), used);
        }

        public void Infer(List<St> program) {
            var all = new List<St>();
            Collect(program, all);
            // types only grow, so this ends
            for (bool changed = true; changed;) {
                changed = false;
                foreach (var s in all) {
                    T t = s.Kind == "input" ? (s.Mode == "integer" ? T.Int : s.Mode == "" ? T.Float : s.Mode == "text" ? T.Str : T.Int | T.Float)
                        : s.Kind == "for" ? T.Int
                        : s.Kind == "assign" ? Type(s.Op == "=" ? s.E : new Ex(s.Op.Substring(0, s.Op.Length - 1), new Ex("var", s.Name), s.E)) : T.None;
                    if (t == T.None) continue;
                    types.TryGetValue(s.Name, out var old);
                    if ((old | t) != old) { types[s.Name] = old | t; changed = true; }
                    if ((old | t).HasFlag(T.Str) && (old | t) != T.Str)
                        throw Fail(s.No, "'" + s.Name + "' hem metin hem sayı tutuyor; bu desteklenmiyor.", "'" + s.Name + "' holds both text and numbers, which is not supported.");
                }
            }
        }
        static void Collect(List<St> list, List<St> all) {
            foreach (var s in list) { all.Add(s); Collect(s.Body, all); Collect(s.Else, all); }
        }

        public T Type(Ex e) {
            switch (e.Op) {
                case "num": return e.Text.Contains('.') ? T.Float : T.Int;
                case "str": case "join": return T.Str;
                case "bool": case "not": return T.Bool;
                case "var": return types.TryGetValue(e.Text, out var t) ? t : T.None;
                case "neg": return Numeric(Type(e.A[0]));
                case "and": case "or": return T.Bool;
                case "/": return T.Float;
                case "**": return Type(e.A[0]).HasFlag(T.Float) || !(e.A[1].Op == "num") ? T.Float : T.Int;
                case "call":
                    switch (e.Text) {
                        case "int": case "len": return T.Int;
                        case "float": return T.Float;
                        case "str": case "_sayi": return T.Str;
                        default: return e.Text == "_kalan" ? Numeric(Type(e.A[0]) | Type(e.A[1])) : Type(e.A[0]);
                    }
                default:
                    if (IsCompare(e.Op)) return T.Bool;
                    T a = Type(e.A[0]), b = Type(e.A[1]);
                    return e.Op == "+" && (a | b).HasFlag(T.Str) ? T.Str : Numeric(a | b);
            }
        }
        static T Numeric(T t) => t == T.None ? T.None : t.HasFlag(T.Float) ? T.Float : T.Int;

        InvalidDataException TextMix() => Fail(no, "metinle sayı karışık bir işlem var; Python ile aynı sonucu vermez.", "text and numbers are mixed, which would not give Python's result.");
        void Number(Ex e) { Plain(e); if (Type(e).HasFlag(T.Str)) throw TextMix(); }
        static bool Logical(Ex e) => e.Op is "and" or "or" or "not" || IsCompare(e.Op);
        // the runner works out a comparison only on its own, in a condition or as the whole value
        void Plain(Ex e) { if (Logical(e)) throw Fail(no, "karşılaştırma bir işlemin içinde kullanılamaz.", "a comparison cannot be used inside a calculation."); }

        // The same value written with the runner's operators.
        public Ex Value(Ex e, int line) { no = line; return Value(e); }
        // % writes its right side three times: checked at every level, before the next one copies it again
        Ex Value(Ex e) {
            var result = Rewrite(e);
            if (result.Size > MaxNodes) throw TooBig(no);
            return result;
        }
        Ex Rewrite(Ex e) {
            switch (e.Op) {
                case "num": case "str": return e;
                case "bool": return new Ex("var", e.Text == "True" ? "true" : "false");
                case "var": return new Ex("var", Name(e.Text));
                case "neg": Number(e.A[0]); return new Ex("neg", Value(e.A[0]));
                case "not": return new Ex("not", Condition(e.A[0]));
                case "and": case "or":
                    if (Type(e.A[0]) != T.Bool || Type(e.A[1]) != T.Bool)
                        throw Fail(no, "and/or burada Python'da değerlerden birini verir; yalnızca doğru/yanlış değerlerle desteklenir.", "and/or returns one of the values here; it is supported with true/false values only.");
                    return new Ex(e.Op, Condition(e.A[0]), Condition(e.A[1]));
                case "join": {
                    var join = new Ex("join");
                    foreach (var p in e.A) Join(join, p);
                    return join;
                }
                case "+":
                    if (Type(e) == T.Str) {
                        if (Type(e.A[0]) != T.Str || Type(e.A[1]) != T.Str) throw TextMix();
                        var join = new Ex("join");
                        Join(join, e.A[0]); Join(join, e.A[1]);
                        return join;
                    }
                    break;
                case "call": return Call(e);
            }
            if (IsCompare(e.Op)) return Compare(e);
            Number(e.A[0]); Number(e.A[1]);
            Ex a = Value(e.A[0]), b = Value(e.A[1]);
            switch (e.Op) {
                case "//":
                    if (Type(e.A[0]).HasFlag(T.Float) || Type(e.A[1]).HasFlag(T.Float))
                        throw Fail(no, "// yalnızca tam sayılarla desteklenir.", "// is supported with whole numbers only.");
                    return Ex.Call("floor", new Ex("/", a, b));
                case "%":
                    // Python's remainder takes the divisor's sign, the runner's the dividend's
                    return NotNegative(e.A[0]) && NotNegative(e.A[1]) ? new Ex("%", a, b) : new Ex("%", new Ex("+", new Ex("%", a, b), b), b);
                case "**":
                    if (Type(e.A[1]).HasFlag(T.Float)) throw Fail(no, "** yalnızca tam sayı üsle desteklenir.", "** is supported with a whole exponent only.");
                    return new Ex("**", a, b);
                default: return new Ex(e.Op, a, b);
            }
        }
        static bool NotNegative(Ex e) => e.Op == "num";
        void Join(Ex join, Ex part) {
            if (part.Op == "str") { join.Add(part); return; }
            Plain(part);
            if (Type(part).HasFlag(T.Bool)) throw BoolText();
            var v = Value(part);
            if (v.Op == "join") join.AddRange(v.A);
            else if (v.Op == "call" && v.Text == "ToString") join.Add(v.A[0]);
            else join.Add(v);
        }
        InvalidDataException BoolText() => Fail(no, "True/False bir değer yazdırılamaz ya da metne eklenemez (çalıştırıcı 1/0 yazar).", "True/False cannot be printed or joined to text (the runner writes 1/0).");
        Ex Call(Ex e) {
            var x = e.A[0];
            T t = Type(x);
            Plain(x);
            switch (e.Text) {
                case "_r": return Value(x);
                case "_kalan": Number(x); Number(e.A[1]); return new Ex("%", Value(x), Value(e.A[1]));
                case "int": return Ex.Call(t == T.Str ? "ToInteger" : "int", Value(x));
                case "float": return Ex.Call("toreal", Value(x));
                case "str": case "_sayi":
                    if (t.HasFlag(T.Bool)) throw BoolText();
                    return t == T.Str ? Value(x) : Ex.Call("ToString", Value(x));
                case "abs": Number(x); return Ex.Call("abs", Value(x));
                default:
                    if (t != T.Str) throw Fail(no, "len() yalnızca metinle desteklenir.", "len() is supported with text only.");
                    return Ex.Call("len", Value(x));
            }
        }
        Ex Compare(Ex e) {
            if (Logical(e.A[0]) != Logical(e.A[1])) Plain(Logical(e.A[0]) ? e.A[0] : e.A[1]);
            T a = Type(e.A[0]), b = Type(e.A[1]);
            if (a.HasFlag(T.Str) || b.HasFlag(T.Str)) {
                if (a != T.Str || b != T.Str) throw TextMix();
                if (e.Op is not ("==" or "!=")) throw Fail(no, "metinlerde < ve > sıralaması Python'dan farklı; desteklenmiyor.", "< and > order text differently from Python; not supported.");
            }
            // a remainder compared with 0 is 0 in both languages whatever the signs are
            if (e.Op is "==" or "!=" && e.A[0].Op == "%" && e.A[1].Op == "num" && e.A[1].Text == "0") {
                var m = e.A[0];
                Number(m.A[0]); Number(m.A[1]);
                return new Ex(e.Op, new Ex("%", Value(m.A[0]), Value(m.A[1])), e.A[1]);
            }
            return new Ex(e.Op, Value(e.A[0]), Value(e.A[1]));
        }

        // What an if or while tests: Python's truth of a number or a text written out as a comparison.
        public Ex Condition(Ex e, int line) { no = line; return Condition(e); }
        Ex Condition(Ex e) {
            if (e.Op is "and" or "or") return new Ex(e.Op, Condition(e.A[0]), Condition(e.A[1]));
            if (e.Op == "not") return new Ex("not", Condition(e.A[0]));
            if (e.Op == "bool" || IsCompare(e.Op)) return Value(e);
            if (e.Op == "var" && !Type(e).HasFlag(T.Str)) return Value(e);
            return new Ex("!=", Value(e), Type(e) == T.Str ? new Ex("str", "") : new Ex("num", "0"));
        }

        public void Printable(Ex e, int line) { no = line; if (Type(e).HasFlag(T.Bool)) throw BoolText(); }
    }

    // ------------------------------------------------------------------ for → while
    static void Names(Ex e, ICollection<string> into) {
        if (e == null) return;
        if (e.Op == "var") into.Add(e.Text);
        foreach (var a in e.A) Names(a, into);
    }
    static void Assigned(List<St> list, HashSet<string> into) {
        foreach (var s in list) {
            if (s.Kind is "assign" or "input" or "for") into.Add(s.Name);
            Assigned(s.Body, into); Assigned(s.Else, into);
        }
    }
    static IEnumerable<string> Reads(St s) {
        var names = new List<string>();
        Names(s.E, names); Names(s.Stop, names); Names(s.Step, names);
        if (s.Parts != null) foreach (var p in s.Parts) Names(p, names);
        if (s.Kind == "assign" && s.Op != "=") names.Add(s.Name);
        return names;
    }
    static void CountReads(List<St> list, Dictionary<string, int> into) {
        foreach (var s in list) {
            foreach (var name in Reads(s)) into[name] = into.GetValueOrDefault(name) + 1;
            CountReads(s.Body, into); CountReads(s.Else, into);
        }
    }
    static int ReadsOf(St s, string name) =>
        Reads(s).Count(n => n == name) + s.Body.Sum(x => ReadsOf(x, name)) + s.Else.Sum(x => ReadsOf(x, name));
    // which loop variables something outside their own loop looks at
    static void MarkLoops(List<St> list, Dictionary<string, int> reads) {
        foreach (var s in list) {
            if (s.Kind == "for") s.Seen = reads.GetValueOrDefault(s.Name) > ReadsOf(s, s.Name);
            MarkLoops(s.Body, reads); MarkLoops(s.Else, reads);
        }
    }

    sealed class Lowering {
        readonly HashSet<string> all = new HashSet<string>(StringComparer.Ordinal);
        readonly Meaning meaning;
        public Lowering(List<St> p, Meaning m) {
            meaning = m;
            var reads = new Dictionary<string, int>(StringComparer.Ordinal);
            CountReads(p, reads);
            MarkLoops(p, reads);
            Assigned(p, all); all.UnionWith(reads.Keys);
        }
        string Fresh(string stem) {
            string name = stem;
            for (int n = 2; !all.Add(name); n++) name = stem + n;
            return name;
        }

        public void Run(List<St> list) {
            for (int i = 0; i < list.Count; i++) {
                var s = list[i];
                Run(s.Body); Run(s.Else);
                if (s.Kind != "for") continue;
                var made = For(s);
                list.RemoveAt(i); list.InsertRange(i, made); i += made.Count - 1;
            }
        }

        List<St> For(St s) {
            if (meaning.Type(s.E).HasFlag(T.Float) || meaning.Type(s.Stop).HasFlag(T.Float) || (meaning.Type(s.E) | meaning.Type(s.Stop)).HasFlag(T.Str))
                throw Fail(s.No, "range yalnızca tam sayı alır.", "range takes whole numbers only.");
            var step = s.Step.Op == "neg" ? s.Step.A[0] : s.Step;
            if (step.Op != "num" || step.Text.Contains('.') || step.Text == "0")
                throw Fail(s.No, "range adımı sıfırdan farklı sabit bir tam sayı olmalı.", "the range step must be a fixed whole number other than 0.");
            bool down = s.Step.Op == "neg";

            var changed = new HashSet<string>(); Assigned(s.Body, changed);
            var bounds = new HashSet<string>(); Names(s.Stop, bounds);
            // the loop variable can be the counter itself only if nothing can tell the difference
            bool own = changed.Contains(s.Name) || s.Seen || bounds.Contains(s.Name);
            var before = new List<St>();
            string counter = own ? Fresh(s.Name + "_sayac") : s.Name;
            var stop = s.Stop;
            if (bounds.Overlaps(changed)) {
                string limit = Fresh(s.Name + "_son");
                before.Add(new St { Kind = "assign", No = s.No, Name = limit, Op = "=", E = stop });
                stop = new Ex("var", limit);
            }
            before.Add(new St { Kind = "assign", No = s.No, Name = counter, Op = "=", E = s.E });
            var loop = new St { Kind = "while", No = s.No, E = new Ex(down ? ">" : "<", new Ex("var", counter), stop) };
            if (own) loop.Body.Add(new St { Kind = "assign", No = s.No, Name = s.Name, Op = "=", E = new Ex("var", counter) });
            loop.Body.AddRange(s.Body);
            loop.Body.Add(new St { Kind = "assign", No = s.No, Name = counter, Op = down ? "-=" : "+=", E = step });
            before.Add(loop);
            return before;
        }
    }

    // ------------------------------------------------------------------ writing expressions for the runner
    static string RunnerText(string s) {
        var parts = new List<string>();
        var sb = new StringBuilder();
        char quote = '"';
        void Flush() { if (sb.Length > 0) parts.Add(quote + sb.ToString() + quote); sb.Clear(); }
        foreach (char c in s) {
            // a line break ends a rule, and braces and backslashes mean something in an output
            if (c < 0x20 || c == '\\' || c == '{' || c == '}' || (c >= '\uE000' && c <= '\uF8FF') || c is '\u0085' or '\u2028' or '\u2029') {
                Flush(); parts.Add("ToChar(" + (int)c + ")");
                continue;
            }
            char want = c == '"' ? '\'' : c == '\'' ? '"' : quote;
            if (want != quote) { Flush(); quote = want; }
            sb.Append(c);
        }
        Flush();
        return parts.Count == 0 ? "\"\"" : string.Join(" & ", parts);
    }

    static int RunnerLevel(Ex e) => e.Op switch {
        "or" => 1, "and" => 2, "join" => 4, "+" or "-" => 5, "*" or "/" or "%" => 6, "**" => 7, "neg" => 8,
        "str" => e.Text.Length == 0 || RunnerText(e.Text).IndexOf(" & ", StringComparison.Ordinal) < 0 ? 9 : 4,
        _ => IsCompare(e.Op) ? 3 : 9 };

    static string Runner(Ex e) {
        string Sub(Ex a, int least) { var s = Runner(a); return RunnerLevel(a) < least ? "(" + s + ")" : s; }
        switch (e.Op) {
            case "num": case "var": return e.Text;
            case "str": return RunnerText(e.Text);
            case "neg": return "-" + Sub(e.A[0], 9);
            case "not": return "!(" + Runner(e.A[0]) + ")";
            case "call": return e.Text + "(" + string.Join(", ", e.A.Select(Runner)) + ")";
            case "join": return string.Join(" & ", e.A.Select(a => a.Op == "str" ? Runner(a) : Sub(a, 5)));
            case "and": case "or": return Sub(e.A[0], RunnerLevel(e)) + (e.Op == "and" ? " && " : " || ") + Sub(e.A[1], RunnerLevel(e) + 1);
            case "**": return Sub(e.A[0], 9) + " ^ " + Sub(e.A[1], 7);
            default:
                int level = RunnerLevel(e);
                if (level == 3) return Sub(e.A[0], 4) + " " + e.Op + " " + Sub(e.A[1], 4);
                return Sub(e.A[0], level) + " " + e.Op + " " + Sub(e.A[1], level + 1);
        }
    }

    static string Checked(Ex e, int line) {
        string text = Runner(e);
        int depth = 0, most = 0; char quote = '\0';
        foreach (char c in text) {
            if (quote != '\0') { if (c == quote) quote = '\0'; }
            else if (c is '"' or '\'') quote = c;
            else if (c == '(') most = Math.Max(most, ++depth);
            else if (c == ')') depth--;
        }
        if (text.Length > MaxRule) throw TooBig(line);
        if (most > MaxParens) throw Fail(line, "ifade çok karmaşık.", "the expression is too complex.");
        return text;
    }

    // The text of an output shape: literal text, with {…} for everything the runner has to work out.
    static string Template(List<Ex> parts) {
        var pieces = new List<(bool Literal, string Text)>();
        foreach (var p in parts) {
            if (p.Op == "join") foreach (var q in p.A) pieces.Add((q.Op == "str", q.Op == "str" ? q.Text : Runner(q)));
            else pieces.Add((p.Op == "str", p.Op == "str" ? p.Text : Runner(p)));
        }
        string all = Build(pieces, false);
        // "a = {x} - {y}" would be calculated: a backslash keeps the operators as text
        if (Engine.SplitCalculation(all, _ => false, out _, out _)) all = Build(pieces, true);
        return all.Length == 0 ? "{\"\"}" : all;
    }
    static string Build(List<(bool Literal, string Text)> pieces, bool escape) {
        string literal = "";
        var sb = new StringBuilder();
        void Flush(bool last) {
            int head = 0, tail = literal.Length;
            if (sb.Length == 0) while (head < tail && char.IsWhiteSpace(literal[head])) head++;
            if (last) while (tail > head && char.IsWhiteSpace(literal[tail - 1])) tail--;
            void Space(string run) {
                if (run.Length == 0) return;
                if (run.All(c => c == ' ')) sb.Append("{\"").Append(run).Append("\"}");
                else foreach (char c in run) sb.Append("{ToChar(").Append((int)c).Append(")}");
            }
            Space(literal.Substring(0, head));
            foreach (char c in literal.Substring(head, tail - head)) {
                if (c < 0x20 || c == '\\' || (c >= '\uE000' && c <= '\uF8FF')) sb.Append("{ToChar(").Append((int)c).Append(")}");
                else if (c is '{' or '}' || (escape && "+-*/%^".IndexOf(c) >= 0)) sb.Append('\\').Append(c);
                else sb.Append(c);
            }
            Space(literal.Substring(tail));
            literal = "";
        }
        foreach (var (isLiteral, text) in pieces) {
            if (isLiteral) literal += text;
            else { Flush(false); sb.Append('{').Append(text).Append('}'); }
        }
        Flush(true);
        return sb.ToString();
    }

    // ------------------------------------------------------------------ the chart
    sealed class Block {
        public Box First;
        public List<(Box From, string Label)> Exits = new List<(Box, string)>();
        public List<Box> Made = new List<Box>();
        public float Left, Right, Bottom;
        public void Shift(float dx) { foreach (var b in Made) b.X += dx; Left += dx; Right += dx; }
    }

    sealed class Builder {
        public readonly Chart C = new Chart { OrthogonalArrows = true };
        public readonly Dictionary<Box, int> LineOf = new Dictionary<Box, int>();
        readonly Meaning meaning;
        const float Gap = 110, Side = 44;
        public Builder(Meaning m) { meaning = m; }

        Box Add(Shape shape, float x, float y, string label, string rule, int line) {
            if (C.Boxes.Count >= MaxShapes) throw Fail(line, "program çok uzun (en fazla " + MaxShapes + " adım).", "the program is too long (" + MaxShapes + " steps at most).");
            var b = C.Add(shape, x, y, label);
            b.Rule = rule;
            LineOf[b] = line;
            return b;
        }
        void Connect(List<(Box From, string Label)> exits, Box to) { foreach (var (from, label) in exits) C.Link(from, to, label); }
        static Block One(Box b) {
            var r = b.Bounds();
            var block = new Block { First = b, Left = r.Left, Right = r.Right, Bottom = r.Bottom };
            block.Made.Add(b); block.Exits.Add((b, ""));
            return block;
        }
        static void Absorb(Block into, Block part) {
            into.Made.AddRange(part.Made);
            into.Left = Math.Min(into.Left, part.Left); into.Right = Math.Max(into.Right, part.Right); into.Bottom = Math.Max(into.Bottom, part.Bottom);
        }

        public Block Sequence(List<St> list, float x, float y) {
            var all = new Block { Left = x, Right = x, Bottom = y };
            foreach (var s in list) {
                Block part;
                try { part = Statement(s, x, y); }
                catch (TooDeep) { throw TooBig(s.No); }
                if (all.First == null) all.First = part.First; else Connect(all.Exits, part.First);
                all.Exits = part.Exits;
                Absorb(all, part);
                y = part.Bottom + 80;
            }
            return all;
        }

        Block Statement(St s, float x, float y) {
            switch (s.Kind) {
                case "comment": {
                    var note = Add(Shape.Note, x, y, s.Text, "", s.No);
                    note.ActionId = "comment";
                    return One(note);
                }
                case "input": {
                    string name = meaning.Name(s.Name);
                    var b = Add(Shape.Data, x, y, string.IsNullOrWhiteSpace(s.Text) ? name : s.Text, name, s.No);
                    b.ActionId = s.Mode;
                    return One(b);
                }
                case "assign": {
                    string rule = Assignment(s);
                    return One(Add(Shape.Process, x, y, rule, rule, s.No));
                }
                case "print": {
                    var parts = new List<Ex>();
                    foreach (var p in s.Parts) {
                        meaning.Printable(p, s.No);
                        parts.Add(p.Op == "str" ? p : meaning.Value(p, s.No));
                    }
                    foreach (var p in parts) Checked(p, s.No);
                    string text = Template(parts);
                    // the engine reads a shape's text with regular expressions that slow down on very long ones
                    if (text.Length > MaxRule) throw TooBig(s.No);
                    var b = Add(Shape.Display, x, y, text, text, s.No);
                    if (s.Mode == "noNewline") b.ActionId = "noNewline";
                    return One(b);
                }
                case "if": return If(s, x, y);
                default: return While(s, x, y);
            }
        }

        string Assignment(St s) {
            string name = meaning.Name(s.Name);
            if (s.Op is "=") {
                // int(a > b) is how a stored comparison is written in exported code
                var e = s.E.Op == "call" && s.E.Text == "int" && meaning.Type(s.E.A[0]) == T.Bool ? s.E.A[0] : s.E;
                return name + " = " + Checked(meaning.Value(e, s.No), s.No);
            }
            var self = new Ex("var", s.Name);
            var whole = meaning.Value(new Ex(s.Op.Substring(0, s.Op.Length - 1), self, s.E), s.No);
            if (s.Op is "+=" && whole.Op == "join") return name + " += " + Checked(meaning.Value(s.E, s.No), s.No);
            if (s.Op is "+=" or "-=" or "*=" or "/=") return name + " " + s.Op + " " + Checked(meaning.Value(s.E, s.No), s.No);
            return name + " = " + Checked(whole, s.No);
        }

        Block If(St s, float x, float y) {
            string condition = Checked(meaning.Condition(s.E, s.No), s.No);
            var d = Add(Shape.Decision, x, y, condition, condition, s.No);
            var r = d.Bounds();
            var then = Sequence(s.Body, x, y + Gap + 20);
            var other = Sequence(s.Else, x, y + Gap + 20);
            if (then.First != null) then.Shift(x - then.Right - Side);
            if (other.First != null) other.Shift(x - other.Left + Side);
            var block = new Block { First = d, Left = r.Left, Right = r.Right, Bottom = r.Bottom };
            block.Made.Add(d);
            foreach (var (branch, label) in new[] { (then, Lang.Pick("Evet", "Yes")), (other, Lang.Pick("Hayır", "No")) }) {
                if (branch.First == null) { block.Exits.Add((d, label)); continue; }
                C.Link(d, branch.First, label);
                block.Exits.AddRange(branch.Exits);
                Absorb(block, branch);
            }
            return block;
        }

        Block While(St s, float x, float y) {
            if (s.E.Op == "bool" && s.E.Text == "True") throw Fail(s.No, "break olmadan 'while True' bitmez; desteklenmiyor.", "'while True' cannot end without break; not supported.");
            string condition = Checked(meaning.Condition(s.E, s.No), s.No);
            var d = Add(Shape.Decision, x, y, condition, condition, s.No);
            var r = d.Bounds();
            var body = Sequence(s.Body, x, y + Gap + 20);
            if (body.First == null) body = One(Add(Shape.Note, x, y + Gap + 20, Lang.Pick("Boş döngü gövdesi", "Empty loop body"), "", s.No));
            body.Shift(x - body.Left + Side + 16);
            C.Link(d, body.First, Lang.Pick("Evet", "Yes"));
            var block = new Block { First = d, Left = r.Left, Right = r.Right, Bottom = r.Bottom };
            block.Made.Add(d);
            Absorb(block, body);
            // one arrow back to the condition, as the other exporters need it
            if (body.Exits.Count > 1) {
                var join = Add(Shape.Connector, body.Made[0].X, block.Bottom + 90, "", "", s.No);
                Connect(body.Exits, join);
                C.Link(join, d, "");
                block.Made.Add(join);
                block.Bottom = join.Bounds().Bottom;
            } else Connect(body.Exits, d);
            block.Exits.Add((d, Lang.Pick("Hayır", "No")));
            return block;
        }
    }

    static readonly Regex Cookie = new Regex(@"^[ \t\f]*#.*?coding[:=][ \t]*([-\w.]+)");

    static Chart Parse(string source) {
        source = source.TrimStart('\uFEFF').Replace("\r\n", "\n").Replace('\r', '\n');
        if (source.IndexOf('\0') >= 0) throw new InvalidDataException(Lang.Pick("Dosyada NUL karakteri var.", "The file contains a NUL character."));
        var first = source.Split('\n', 3);
        for (int i = 0; i < first.Length && i < 2; i++) {
            var m = Cookie.Match(first[i]);
            if (m.Success && !m.Groups[1].Value.Equals("utf-8", StringComparison.OrdinalIgnoreCase) && !m.Groups[1].Value.Equals("utf8", StringComparison.OrdinalIgnoreCase))
                throw Fail(i + 1, "yalnızca UTF-8 desteklenir (coding: " + m.Groups[1].Value + ").", "only UTF-8 is supported (coding: " + m.Groups[1].Value + ").");
        }
        var lexer = new Lexer(WithoutHelpers(source));
        lexer.Run();
        var program = new Reader(lexer.Lines).Program();
        foreach (var c in lexer.Rest) if (c.Length > 0) program.Add(new St { Kind = "comment", No = 1, Text = c });

        var meaning = new Meaning();
        meaning.Infer(program);
        new Lowering(program, meaning).Run(program);
        meaning.Infer(program);

        var builder = new Builder(meaning);
        var chart = builder.C;
        var start = chart.Add(Shape.Start, 0, 0, Style.Bilingual(Shape.Start));
        var block = builder.Sequence(program, 0, 112);
        var end = chart.Add(Shape.End, 0, block.First == null ? 112 : block.Bottom + 88, Style.Bilingual(Shape.End));
        if (block.First == null) chart.Link(start, end, "");
        else {
            chart.Link(start, block.First, "");
            foreach (var (from, label) in block.Exits) chart.Link(from, end, label);
        }
        chart.Sanitize();
        chart.Validate();
        var problem = Engine.Problems(chart).FirstOrDefault(p => !p.Warning);
        if (problem != null) {
            string text = Lang.T(problem.Text);
            if (problem.Box != null && builder.LineOf.TryGetValue(problem.Box, out int line)) throw Fail(line, text, text);
            throw new InvalidDataException(text);
        }
        return chart;
    }

    // The helpers exported code starts with are skipped (their lines stay, so line numbers do not move).
    static string WithoutHelpers(string source) {
        var sb = new StringBuilder();
        int at = 0;
        while (at < source.Length) {
            int end = source.IndexOf('\n', at);
            end = end < 0 ? source.Length : end + 1;
            string line = source.Substring(at, end - at).Trim();
            if (line.Length == 0 || line[0] == '#') { sb.Append(source, at, end - at); at = end; continue; }
            var helper = Helpers.FirstOrDefault(h => string.CompareOrdinal(source, at, h.Code, 0, h.Code.Length) == 0);
            if (helper.Code == null) break;
            sb.Append('\n', helper.Code.Count(c => c == '\n'));
            at += helper.Code.Length;
        }
        return sb.Append(source, at, source.Length - at).ToString();
    }
}
