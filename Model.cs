using System;
using System.IO;
using System.Drawing;
using System.Collections.Generic;
using System.Linq;
using System.Xml;
using System.Xml.Serialization;

namespace Akis {
// Kind order is serialized by name, so new kinds are appended to keep old .akis files loading.
public enum Shape { Terminal, Process, Decision, Data, ManualInput, Display, Document, Database, Preparation, Subprocess, Delay, Connector, ManualWork, OffPage, Start, End, Note, Loop, Function, Window }

public class Box {
    public string Id = Guid.NewGuid().ToString("N");
    public Shape Kind;
    public float X, Y;
    public float W, H;              // 0 => default size for the kind
    public string Label = "";
    public string Rule;
    public decimal DelaySeconds = 1m;
    public bool DataOutput;
    public string ActionId="";
    public string Settings="";
    public string Picture="";
    public string Custom="";        // "Kendim yazacağım": statements the shape runs before its own work; a Function's own formula
    public bool Breakpoint;
    public bool WhiteFill;
    public int Fill = -1;           // ARGB override, -1 => palette default
    public int Stroke = -1;
    public float FontSize;          // 0 => default
    public RectangleF Bounds() {
        SizeF s = Style.Size(Kind);
        float w = W > 0 ? W : s.Width, h = H > 0 ? H : s.Height;
        return new RectangleF(X - w / 2, Y - h / 2, w, h);
    }
    public Box Clone() { return (Box)MemberwiseClone(); }
}

public class Edge {
    public string From, To, Label = "";
    public bool Ortho;              // right-angled routing
    public int Stroke = -1;
    public float Width;             // 0 => default
    public bool Dashed;
    public Edge Clone() { return (Edge)MemberwiseClone(); }
}

public class Chart {
    public List<Box> Boxes = new List<Box>();
    public List<Edge> Edges = new List<Edge>();
    public bool? OrthogonalArrows;

    public Box Add(Shape s, float x, float y, string label) {
        Box b = new Box { Kind = s, X = x, Y = y, Label = label, Rule = "" };
        Boxes.Add(b); return b;
    }
    public Box Add(Shape s, float x, float y) { var b=Add(s,x,y,Style.Bilingual(s));
        if(s==Shape.Process)b.Label=b.Rule="sayi = 5 + 2";
        if(s==Shape.Preparation)b.Label=b.Rule="sayi = 5";
        if(s==Shape.Decision)b.Label=b.Rule="sayi > 10";
        if(s==Shape.Loop)b.Label=b.Rule="sayac <= 5";
        if(s==Shape.Display)b.Label=b.Rule="{sayi}";
        if(s==Shape.ManualInput||s==Shape.Data)b.ActionId="auto"; // the value typed decides: number or text
        return b; }
    public Edge Link(Box a, Box b, string label) { return Link(a.Id, b.Id, label); }
    public Edge Link(string from, string to, string label) {
        Edge e = new Edge { From = from, To = to, Label = label ?? "" };
        Edges.Add(e); return e;
    }
    public Box ById(string id) { return Boxes.FirstOrDefault(b => b.Id == id); }
    public IEnumerable<Edge> Out(Box b) { return Edges.Where(e => e.From == b.Id); }
    public IEnumerable<Edge> In(Box b) { return Edges.Where(e => e.To == b.Id); }
    public RectangleF Bounds() {
        if (Boxes.Count == 0) return new RectangleF(-240, -180, 480, 360);
        RectangleF r = Boxes[0].Bounds();
        for (int i = 1; i < Boxes.Count; i++) r = RectangleF.Union(r, Boxes[i].Bounds());
        return r;
    }

    public static Chart Example() { return EvenOdd(); }

    // The example's texts and the Evet / Hayır arrows, in Turkish and in English.
    static readonly (string tr, string en)[] ExampleTexts = {
        ("Bir sayı gir", "Enter a number"), ("Sayı çift mi?", "Is the number even?"), ("“Çift” yaz", "Write “Even”"), ("“Tek” yaz", "Write “Odd”") };
    static readonly (string tr, string en)[] ExampleOutputs = { ("Çift", "Even"), ("Tek", "Odd") };
    static string Swap(string s, (string tr, string en)[] pairs, bool english) {
        foreach (var (tr, en) in pairs) { if (english && s == tr) return en; if (!english && s == en) return tr; }
        return s;
    }
    // After the language changes: the example's texts and the decision arrows (Evet / Yes, Hayır / No) are written
    // in the new language. Anything else the person wrote stays as it is. True when something changed.
    public bool Relabel(bool english) {
        bool changed = false;
        void Set(string old, string now, Action<string> apply) { if (now != old) { apply(now); changed = true; } }
        foreach (var b in Boxes) {
            string label = b.Label ?? "";
            bool example = ExampleTexts.Any(p => label == p.tr || label == p.en);
            Set(label, Swap(label, ExampleTexts, english), v => b.Label = v);
            // only the example's own outputs: a "Tek" written by the person in another shape is left alone
            if (example && b.Rule != null) Set(b.Rule, Swap(b.Rule, ExampleOutputs, english), v => b.Rule = v);
            if (b.Kind == Shape.Start || b.Kind == Shape.End) {
                string bilingual = Style.Bilingual(b.Kind), plain = b.Kind == Shape.Start ? "Start" : "End";
                if (english && label == bilingual) Set(label, plain, v => b.Label = v);
                else if (!english && label == plain) Set(label, bilingual, v => b.Label = v);
            }
        }
        foreach (var e in Edges) {
            string l = (e.Label ?? "").Trim();
            if (english && Engine.IsYes(l) && l != "Yes") Set(e.Label, "Yes", v => e.Label = v);
            else if (english && Engine.IsNo(l) && l != "No") Set(e.Label, "No", v => e.Label = v);
            else if (!english && Engine.IsYes(l) && l != "Evet") Set(e.Label, "Evet", v => e.Label = v);
            else if (!english && Engine.IsNo(l) && l != "Hayır") Set(e.Label, "Hayır", v => e.Label = v);
        }
        return changed;
    }
    static Chart EvenOdd() {
        Chart d = new Chart();
        Box a = d.Add(Shape.Start, 0, 0, Lang.Pick(Style.Bilingual(Shape.Start), "Start"));
        // in the interface language: the first chart a person sees
        Box b = d.Add(Shape.Data, 0, 116, Lang.Pick("Bir sayı gir", "Enter a number"));
        Box c = d.Add(Shape.Decision, 0, 244, Lang.Pick("Sayı çift mi?", "Is the number even?"));
        Box l = d.Add(Shape.Display, -155, 380, Lang.Pick("“Çift” yaz", "Write “Even”"));
        Box r = d.Add(Shape.Display, 155, 380, Lang.Pick("“Tek” yaz", "Write “Odd”"));
        Box z = d.Add(Shape.End, 0, 502, Lang.Pick(Style.Bilingual(Shape.End), "End"));
        b.Rule = "sayi"; b.ActionId = "integer"; c.Rule = "ciftmi(sayi)"; l.Rule = Lang.Pick("Çift", "Even"); r.Rule = Lang.Pick("Tek", "Odd");
        d.Link(a, b, ""); d.Link(b, c, ""); d.Link(c, l, Lang.Pick("Evet", "Yes")); d.Link(c, r, Lang.Pick("Hayır", "No")); d.Link(l, z, ""); d.Link(r, z, "");
        return d;
    }

    public void Validate() {
        HashSet<string> ids = new HashSet<string>();
        if (Boxes == null || Edges == null) throw new InvalidDataException("Şema verisi okunamadı.");
        foreach (Box b in Boxes) {
            if (b == null || String.IsNullOrWhiteSpace(b.Id) || !ids.Add(b.Id) || !Enum.IsDefined(typeof(Shape), b.Kind) ||
               float.IsNaN(b.X) || float.IsNaN(b.Y) || float.IsInfinity(b.X) || float.IsInfinity(b.Y)) throw new InvalidDataException("Şema bozuk: geçersiz şekil.");
            // a shape put far away (a very long chart, a long drag) is brought back to the edge instead of losing the whole file
            b.X = Math.Max(-1000000, Math.Min(1000000, b.X)); b.Y = Math.Max(-1000000, Math.Min(1000000, b.Y));
            if (float.IsNaN(b.W)) b.W = 0; if (float.IsNaN(b.H)) b.H = 0; // no size: the kind's default, as drawing already treats it
            if (b.W < 0 || b.H < 0 || b.W > 4000 || b.H > 4000) throw new InvalidDataException("Şekil boyutu geçersiz.");
            b.Label = b.Label ?? ""; b.Rule = b.Rule ?? "";
            if (!(b.FontSize >= 0 && b.FontSize <= 96)) b.FontSize = 0; // !(in range): NaN fails every comparison
            if (b.DelaySeconds < 0 || b.DelaySeconds > 86400) throw new InvalidDataException("Bekleme süresi 0–86400 saniye arasında olmalı.");
        }
        foreach (Edge e in Edges) {
            if (e == null || !ids.Contains(e.From) || !ids.Contains(e.To) || e.From == e.To) throw new InvalidDataException("Şema bozuk: geçersiz ok.");
            e.Label = e.Label ?? "";
            if (!(e.Width >= 0 && e.Width <= 20)) e.Width = 0;
        }
    }

    // XML cannot hold control characters such as the line break Word puts on the clipboard (\v). Written as &#xB;
    // they made a saved file impossible to open again, so every save cleans the text first: \v and \f become a
    // new line, other invalid characters are dropped.
    public static string CleanText(string s) {
        if (string.IsNullOrEmpty(s)) return s;
        System.Text.StringBuilder sb = null;
        for (int i = 0; i < s.Length; i++) {
            char c = s[i];
            if (char.IsHighSurrogate(c) && i + 1 < s.Length && char.IsLowSurrogate(s[i + 1])) { if (sb != null) sb.Append(c).Append(s[i + 1]); i++; continue; }
            bool bad = char.IsSurrogate(c) || c == '\uFFFE' || c == '\uFFFF' || (c < 0x20 && c != '\t' && c != '\n' && c != '\r');
            if (bad && sb == null) sb = new System.Text.StringBuilder(s, 0, i, s.Length);
            if (sb == null) continue;
            if (c == '\v' || c == '\f') sb.Append('\n'); else if (!bad) sb.Append(c);
        }
        return sb == null ? s : sb.ToString();
    }
    public void Sanitize() {
        foreach (var b in Boxes) { if (b == null) continue; b.Id = CleanText(b.Id); b.Label = CleanText(b.Label); b.Rule = CleanText(b.Rule); b.ActionId = CleanText(b.ActionId); b.Settings = CleanText(b.Settings); b.Picture = CleanText(b.Picture); b.Custom = CleanText(b.Custom); if (b.W > 0 && b.W < 1) b.W = 0; if (b.H > 0 && b.H < 1) b.H = 0; } // 1E-07 would break the drawing: the usual size instead
        foreach (var e in Edges) { if (e == null) continue; e.From = CleanText(e.From); e.To = CleanText(e.To); e.Label = CleanText(e.Label); }
    }

    public Chart Copy() {
        Chart c = new Chart { OrthogonalArrows = OrthogonalArrows };
        foreach (var b in Boxes) c.Boxes.Add(b.Clone());
        foreach (var e in Edges) c.Edges.Add(e.Clone());
        return c;
    }

    // Deep copy of a subset, with brand new ids, offset by dx/dy.
    public Chart Fragment(IList<Box> pick, float dx, float dy) {
        Chart c = new Chart(); var map = new Dictionary<string, string>();
        foreach (var b in pick) {
            Box n = b.Clone(); n.Id = Guid.NewGuid().ToString("N"); n.X += dx; n.Y += dy;
            map[b.Id] = n.Id; c.Boxes.Add(n);
        }
        foreach (var e in Edges) if (map.ContainsKey(e.From) && map.ContainsKey(e.To)) {
            Edge n = e.Clone(); n.From = map[e.From]; n.To = map[e.To]; c.Edges.Add(n);
        }
        return c;
    }

    static readonly XmlSerializer Ser = new XmlSerializer(typeof(Chart));
    public byte[] ToBytes(){Sanitize();using(var s=new MemoryStream()){Ser.Serialize(s,this);return s.ToArray();}}
    public static Chart Open(string file){using(var stream=File.OpenRead(file))return Read(stream);}
    public static Chart Read(Stream stream) {
        // CheckCharacters off: files saved before the fix may hold &#xB;; Sanitize cleans it after reading.
        var opt = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = MaxDocument, CheckCharacters = false };
        try {
            using (var reader = XmlReader.Create(stream, opt)) {
                var d = (Chart)Ser.Deserialize(reader); if (d == null) throw new InvalidDataException("Bu dosya bir akış şeması değil ya da bozuk.\nflowchartmakerots .akis dosyalarını açar."); // <Chart xsi:nil="true"/>
                if (d.Boxes != null && d.Edges != null) d.Sanitize(); d.Validate(); return d;
            }
        } catch (InvalidDataException) { throw; }
        catch (XmlException) { throw new InvalidDataException("Bu dosya bir akış şeması değil ya da bozuk.\nflowchartmakerots .akis dosyalarını açar."); }
        catch (InvalidOperationException) { throw new InvalidDataException("Bu dosya bir akış şeması değil ya da bozuk.\nflowchartmakerots .akis dosyalarını açar."); }
    }
    public static void Atomic(string file, Action<Stream> write) {
        string dir = Path.GetDirectoryName(Path.GetFullPath(file));
        if (!Directory.Exists(dir)) throw new DirectoryNotFoundException("Klasör bulunamadı: " + dir);
        string tmp = Path.Combine(dir, Guid.NewGuid() + ".tmp");
        try {
            using (var stream = new FileStream(tmp, FileMode.CreateNew, FileAccess.Write)) write(stream);
            if (File.Exists(file)) File.Replace(tmp, file, null); else File.Move(tmp, file);
        } finally { if (File.Exists(tmp)) File.Delete(tmp); }
    }
    // Pictures of up to 1 MB each make big files: what is saved must stay small enough to open again.
    const int MaxDocument = 64000000;
    public void Save(string file) {
        byte[] data = ToBytes();
        if (data.Length > MaxDocument) throw new InvalidDataException("Şema çok büyük (en fazla 64 MB). Görsellerin bir kısmını kaldır ya da küçült.");
        Atomic(file, s => s.Write(data, 0, data.Length));
    }
}

static partial class Style {
    public static Color Ink = Color.FromArgb(29, 40, 55), Muted = Color.FromArgb(83, 98, 113), Accent = Color.FromArgb(18, 107, 99);
    public static Color Canvas = Color.FromArgb(249, 250, 248), Paper = Color.White;

    public static Color[] Fill = {
        Color.FromArgb(213,244,231), Color.FromArgb(221,232,252), Color.FromArgb(255,235,193), Color.FromArgb(231,224,251),
        Color.Honeydew, Color.LightCyan, Color.Lavender, Color.MistyRose, Color.PeachPuff, Color.LightSteelBlue,
        Color.LemonChiffon, Color.PaleTurquoise, Color.Bisque, Color.LavenderBlush, Color.FromArgb(220,255,220), Color.FromArgb(255,220,220),
        Color.FromArgb(255,249,196),Color.Honeydew,Color.Lavender,Color.LightCyan
    };
    public static Color[] Line = {
        Color.FromArgb(48,130,99), Color.FromArgb(73,111,174), Color.FromArgb(169,116,36), Color.FromArgb(123,96,167),
        Color.SeaGreen, Color.Teal, Color.SlateBlue, Color.IndianRed, Color.Sienna, Color.SteelBlue,
        Color.DarkGoldenrod, Color.DarkCyan, Color.Peru, Color.PaleVioletRed, Color.FromArgb(0,150,0), Color.FromArgb(200,0,0),
        Color.FromArgb(176,141,32),Color.SeaGreen,Color.SlateBlue,Color.Teal
    };

    // Fill swatches offered by the format panel.
    public static Color[] Swatches = {
        Color.FromArgb(213,244,231), Color.FromArgb(221,232,252), Color.FromArgb(255,235,193), Color.FromArgb(231,224,251),
        Color.White, Color.FromArgb(236,240,238), Color.FromArgb(255,224,224), Color.FromArgb(255,249,196)
    };
    public static Color[] InkSwatches = {
        Color.FromArgb(29,40,55), Color.FromArgb(18,107,99), Color.FromArgb(73,111,174), Color.FromArgb(169,116,36),
        Color.FromArgb(123,96,167), Color.FromArgb(178,58,58), Color.FromArgb(83,98,113), Color.FromArgb(46,125,50)
    };

    public static SizeF Size(Shape k) {
        float w = 166, h = 62;
        if (k == Shape.Decision) { w = 196; h = 96; }
        if (k == Shape.Delay) h = 82;
        if (k == Shape.Connector) { w = 118; h = 118; }
        if (k == Shape.Note) { w = 172; h = 92; }
        return new SizeF(w, h);
    }

    public static RectangleF TextRect(Shape k, RectangleF r) {
        float w = r.Width, h = r.Height;
        switch (k) {
            case Shape.Decision: return new RectangleF(r.X + w * .24f, r.Y + h * .25f, w * .52f, h * .5f);
            case Shape.Data: return new RectangleF(r.X + w * .16f, r.Y + 6, w * .68f, h - 12);
            case Shape.ManualInput: return new RectangleF(r.X + 8, r.Y + h * .3f, w - 16, h * .66f);
            case Shape.ManualWork: return new RectangleF(r.X + w * .17f, r.Y + 6, w * .66f, h - 12);
            case Shape.OffPage: return new RectangleF(r.X + w * .1f, r.Y + 5, w * .8f, h * .64f);
            case Shape.Display: return new RectangleF(r.X + w * .17f, r.Y + h * .14f, w * .64f, h * .72f);
            case Shape.Loop:
            case Shape.Preparation: return new RectangleF(r.X + w * .15f, r.Y + 6, w * .7f, h - 12);
            case Shape.Document: return new RectangleF(r.X + 10, r.Y + 5, w - 20, h * .78f);
            case Shape.Database: return new RectangleF(r.X + 10, r.Y + h * .2f, w - 20, h * .62f);
            case Shape.Connector: return new RectangleF(r.X + 15, r.Y + 15, w - 30, h - 30);
            case Shape.Delay: return new RectangleF(r.X + 10, r.Y + 5, w - 26, h - 10);
            case Shape.Note: return new RectangleF(r.X + 11, r.Y + 10, w - 22, h - 18);
            default: return new RectangleF(r.X + 9, r.Y + 5, w - 18, h - 10);
        }
    }

    public static float BaseFont(Shape k) {
        if (k == Shape.Connector) return 12;
        if (k == Shape.Note) return 13;
        return 15;
    }

    public static string[] English = { "Start / End", "Process", "Decision", "Input / Output", "Manual Input", "Display", "Document", "Database", "Preparation", "Subprocess", "Delay", "Connector", "Manual Operation", "Off-page Connector", "Start", "End", "Note", "Loop", "Function", "Window" };
    public static string[] Names = { "Başlangıç / Bitiş", "İşlem", "Karar", "Girdi / Çıktı", "Elle giriş", "Ekran çıktısı", "Belge", "Veri tabanı", "Hazırlık", "Alt süreç", "Gecikme", "Bağlayıcı", "Elle işlem", "Sayfa geçişi", "Başlangıç", "Bitiş", "Not", "Döngü", "Fonksiyon", "Pencere" };
    public static string Bilingual(Shape k) { return Names[(int)k] + "\n" + English[(int)k]; }
}
}
