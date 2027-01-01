using System.Windows.Forms;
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

    static void InputTests() {
        var chart=new Chart();
        var start=chart.Add(Shape.Start,0,0);
        start.Settings="boy=3";
        var input=chart.Add(Shape.ManualInput,0,100);
        var process=chart.Add(Shape.Process,0,200);
        process.Label=process.Rule="alan = en * boy";
        chart.Link(start,input,"");chart.Link(input,process,"");chart.Link(process,chart.Add(Shape.End,0,300),"");
        using var d=new Form();
        var name=new TextBox();
        var label=new TextBox{Multiline=true,Text=input.Label};
        var ok=new Button();
        d.Controls.Add(label);
        Editor.BuildInput(d,input,chart,label,name,new CheckBox(),ok,id=>input.ActionId=id);
        var field=(ComboBox)d.Controls["inputName"];
        field.Text="a b";
        Check(!ok.Enabled,"Hatalı giriş adı");
        field.Text="ben";
        Check(ok.Enabled && name.Text=="ben" && label.Text=="ben" && input.ActionId=="auto","Giriş adı ve türü");
        input.Rule=name.Text;
        using var edit=new Form();
        string result="";
        var apply=new Button();
        Editor.BuildAssignment(edit,process,chart,new TextBox{Text=process.Label},new TextBox{Text=process.Rule},
            apply,new Button(),s=>result=s);
        var first=(ComboBox)edit.Controls["first"];
        Check(!apply.Enabled && first.Items.Contains("ben") && !first.Items.Contains("en") && first.Text=="en","en listede olmamalı");
        Check(edit.Controls["sources"].Text.Contains("“en”") && edit.Controls["sources"].Text.Contains("bulunamadı"),"Tanımsız en uyarısı");
        Engine Run() {
            var engine=new Engine(chart);
            while(!engine.Finished)engine.Step(engine.Input?"8":null);
            return engine;
        }
        Reject<FormatException>(()=>Run(),"Tanımsız değişken: en");
        const string missing="Böyle bir değişken yok: ";
        Check(Engine.Problems(chart).Any(i=>i.Box==process && !i.Warning && i.Text==missing+"en"),"Sorunları denetle: en");
        var audit=Sample(Shape.Process,"","x = x + 1; y = x * ilk; ilk = 1");
        bool Missing(string key)=>Engine.Problems(audit).Any(i=>i.Text==missing+key);
        Check(Missing("x") && Missing("ilk") && !Missing("y"),"Önce tanımla, sonra kullan");
        audit.Boxes[1].Rule="metin = \"en\"; y = Len(metin); z = Sqrt(y) + pi; ok = true";
        Check(!Engine.Problems(audit).Any(i=>i.Text.StartsWith(missing)),"Metin, fonksiyon ve sabitler");
        audit.Boxes[0].Settings="en=5;boy=3;d[2]=0";
        audit.Boxes[1].Rule="alan = EN * boy; d[0] = alan";
        Check(!Engine.Problems(audit).Any(i=>i.Text.StartsWith(missing)),"Dizi ve büyük harf");
        var display=Sample(Shape.Display,"","Alan = {en}");
        Check(Engine.Problems(display).Any(i=>i.Text==missing+"en"),"Çıktıda eksik değişken");
        Check(!Engine.Problems(Chart.Example()).Any(i=>i.Text.StartsWith(missing)),"Örnek şema");
        first.SelectedItem="ben";
        Check(apply.Enabled && result=="alan = ben * boy" && edit.Controls["sources"].Text.Contains("ben → "+Engine.KindName(Shape.ManualInput)),"Elle giriş kaynağı");
        process.Rule=result;
        Check(Run().Variables["alan"]==24,"ben * boy");
        start.Settings="en=5; boy=3";
        process.Rule="alan = en * boy";
        Check(Engine.Sources(chart,process)["en"]==Engine.KindName(Shape.Start)+" (5)","Başlangıç değeri görünmeli");
        Check(!Engine.Problems(chart).Any(i=>i.Text.StartsWith(missing)),"en ve ben tanımlı");
        var both=Run();
        Check(both.Variables["alan"]==15 && both.Variables["en"]==5 && both.Variables["ben"]==8,"en ve ben birbirine karışmamalı");
        process.Rule="alan = ben * boy";
        Check(Run().Variables["alan"]==24,"İki ad varken ben seçimi");
    }

    static void AssignmentTests() {
        var c=Sample(Shape.Process,"","sayi = 5 + 2");
        var start=c.Boxes[0];
        start.Settings=LessonExamples.AddVariable("","en","5",false);
        start.Settings=LessonExamples.AddVariable(start.Settings,"boy","3",false);
        start.Settings=LessonExamples.AddVariable(start.Settings,"ad","Mert; Ada",true);
        Reject<FormatException>(()=>LessonExamples.AddVariable(start.Settings,"en","2",false),"zaten");
        Reject<FormatException>(()=>LessonExamples.AddVariable("","3x","2",false),"Değişken");
        var step=c.Boxes[1];
        step.Label=step.Rule;
        string rule="";
        using var dialog=new Form {Font=Style.Font(14),BackColor=System.Drawing.Color.White};
        var ok=new Button {Text="Uygula"};
        var label=new TextBox {Text=step.Label,Multiline=true};
        Editor.BuildAssignment(dialog,step,c,label,new TextBox {Text=step.Rule},ok,new Button {Text="Vazgeç"},s=>rule=s);
        ComboBox Field(string name)=>(ComboBox)dialog.Controls[name];
        Field("operation").SelectedIndex=3;
        Field("first").SelectedItem="en";
        Field("second").SelectedItem="boy";
        Field("target").Text="alan";
        Check(ok.Enabled && rule=="alan = en * boy" && label.Text==rule,"Değişkenlerle çarpma");
        step.Label=step.Rule=rule;
        var engine=new Engine(c);
        while(!engine.Finished)engine.Step(null);
        Check(engine.Variables["alan"]==15 && engine.TextValues["ad"]=="Mert; Ada","İlk değer ve çarpma");
        using var reopen=new Form();
        Editor.BuildAssignment(reopen,step,c,new TextBox {Text=step.Label},new TextBox {Text=step.Rule},
            new Button(),new Button(),s=>rule=s);
        Check(reopen.Controls["first"].Text=="en" && reopen.Controls["second"].Text=="boy" &&
            reopen.Controls["target"].Text=="alan" && rule==step.Rule,"İşlemi yeniden aç");
        Field("operation").SelectedIndex=4;
        Field("second").Text="0";
        Check(!ok.Enabled,"Sıfıra bölme");
        Field("operation").SelectedIndex=0;
        Check(ok.Enabled && rule=="alan = en","Değişkeni kopyala");
        Field("first").Text="5,25";
        Check(rule=="alan = 5,25","Ondalık değer ata");
        Field("target").Text="a b";
        Check(!ok.Enabled,"Hatalı sonuç adı");
    }

    static void ThemeTests() {
        using var board=new Board();
        board.Reset(Chart.Example());
        var path=Path.GetTempFileName();
        try {
            byte[] Picture(){board.Export(path);return File.ReadAllBytes(path);}
            var first=Picture();
            ThemeColors.Toggle();
            try { Check(first.SequenceEqual(Picture()),"Dışa aktarılan resim temaya göre değişmemeli"); }
            finally { ThemeColors.Toggle(); }
        } finally { File.Delete(path); }
    }

    static void UpdateTests() {
        var data=Encoding.UTF8.GetBytes("test");
        var info=new AppUpdate(new Version("3.2.1"),Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(data)));
        var path=Path.GetTempFileName();
        try {
            info.SaveVerified(new MemoryStream(data),path,default).GetAwaiter().GetResult();
            Reject<InvalidDataException>(()=>info.SaveVerified(new MemoryStream(),path,default).GetAwaiter().GetResult(),"doğrulanamadı");
            Check(File.ReadAllText(path)=="test","Önceki dosya korunmalı");
        } finally { File.Delete(path); }
    }

    [STAThread]
    static void Main() {
        InputTests();
        AssignmentTests();
        UpdateTests();
        ThemeTests();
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
        // An input shape with a written value stores it without asking: a number or text
        foreach (var (written, isNumber) in new[] { ("5", true), ("3,5", true), ("Ali", false), ("\"7\"", false) }) {
            var pc = new Chart();
            var ps = pc.Add(Shape.Start, 0, 0, "S");
            var pin = pc.Add(Shape.ManualInput, 0, 100);
            pin.Rule = "deger"; pin.Settings = written;
            var pout = pc.Add(Shape.Display, 0, 200, "o"); pout.Rule = "{deger}";
            pc.Link(ps, pin, ""); pc.Link(pin, pout, ""); pc.Link(pout, pc.Add(Shape.End, 0, 300, "E"), "");
            var pe = new Engine(pc);
            while (!pe.Finished) { Check(!pe.Input, "Yazılan değer sorulmamalı: " + written); pe.Step(null); }
            Check(pe.Variables.ContainsKey("deger") == isNumber && pe.LatestOutput == (isNumber ? written : written.Trim('"')), "Yazılan değer: " + written);
            string flow = Formats.FprgDocument(pc).ToString();
            Check(flow.Contains("variable=\"deger\"") && !flow.Contains("<input"), "Flowgorithm: yazılan değer atama olur: " + written);
        }
        Console.WriteLine("PASS " + passed);
        EditorCheck.Run();
        RoundTripCheck.Run();
        KdvCheck.Run();
    }
}
