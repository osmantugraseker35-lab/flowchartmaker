using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace Akis;

partial class Editor {
    const string Identifier = @"[\p{L}_][\p{L}\p{Nd}_]*";
    const string Operand = @"(?:" + Identifier + @"|[+-]?(?:\d+(?:[.,]\d+)?|[.,]\d+))";
    static readonly Regex SimpleRule = new(
        @"^\s*(?<dest>"+Identifier+@")\s*=\s*(?<a>"+Operand+@")\s*(?:(?<op>[+*/-])\s*(?<b>"+Operand+@"))?\s*$");
    static readonly Regex NamePattern = new("^"+Identifier+"$");
    internal static void BuildInput(Form d,Box box,Chart chart,TextBox label,TextBox formula,
                                    CheckBox output,Button ok,Action<string> changed,Action<string> valueChanged=null) {
        Put(d,Caption("Kutuda ne yazsın?",13,true,Style.Muted),15,8,404,20);
        label.SetBounds(15,30,404,44);
        if(box.Kind==Shape.Data)Put(d,output,229,80,190,24);
        else output.Checked=false;
        var cap=Caption("Değişken adı",13,true,Style.Muted);
        Put(d,cap,15,81,210,22);
        var variable=new ComboBox{Name="inputName",Font=Style.Font(14)};
        variable.Items.AddRange(Engine.Sources(chart).Keys.OrderBy(n=>n).ToArray());
        variable.Text=output.Checked?"":formula.Text;
        Put(d,variable,15,106,404,26);
        Put(d,formula,15,106,404,26);
        var hint=Caption("",13,false,Style.Muted);
        Put(d,hint,15,137,404,42);
        // The value: a number or text written here is stored when the run reaches the shape; left empty, the run asks for it.
        var typeTitle=Caption("Değer (sayı ya da metin, boş bırakırsan çalışırken sorulur)",13,true,Style.Muted);
        Put(d,typeTitle,15,186,404,21);
        var type=new TextBox{Name="inputValue",Font=Style.Font(14),Text=box.DataOutput?"":box.Settings??""};
        Put(d,type,15,211,404,27);
        string outputDraft=output.Checked?formula.Text:null;
        bool autoLabel=Same(label.Text)==Same(Style.Bilingual(box.Kind)) || label.Text==box.Rule;
        bool updating=false;
        label.TextChanged+=(_,_)=>{if(!updating)autoLabel=false;};
        void Sync(){
            bool writing=output.Checked;
            cap.Text=writing?"Yazılacak metin veya ifade":"Değişken adı";
            variable.Visible=type.Visible=typeTitle.Visible=!writing;
            formula.Visible=writing;
            string id="auto"; // number or text: what is typed decides
            string name=variable.Text.Trim();
            if(name=="")name="sayi";
            changed(writing ? (box.DataOutput?box.ActionId:"") : id);
            valueChanged?.Invoke(writing?"":type.Text.Trim());
            if(!writing)formula.Text=variable.Text.Trim();
            ok.Enabled=writing || Engine.ValidInputTarget(name);
            hint.ForeColor=ThemeColors.Fore(ok.Enabled?Style.Muted:Color.Firebrick);
            hint.Text=writing?Engine.Help(Shape.Display):!ok.Enabled?(name.Length>0 && char.IsDigit(name[0])?"Ad harfle başlamalı. Örnek: a"+name:"Geçerli bir değişken adı yaz. Örnek: boy"):
                type.Text.Trim().Length>0?"“"+name+"” değişkenine “"+type.Text.Trim()+"” yazılacak.":
                "Girdi “"+name+"” değişkenine kaydedilecek. Listeden seç veya yeni bir ad yaz.";
            if(autoLabel && ok.Enabled) {
                updating=true;
                label.Text=writing?Lines(box.Label):name;
                updating=false;
            }
        }
        output.CheckedChanged+=(_,_)=>{
            if(output.Checked)formula.Text=outputDraft??"{"+(variable.Text.Trim()==""?"sayi":variable.Text.Trim())+"}";
            else outputDraft=formula.Text;
            Sync();
        };
        variable.TextChanged+=(_,_)=>Sync();
        type.TextChanged+=(_,_)=>Sync();
        Sync();
    }
    internal static void BuildAssignment(Form d, Box box, Chart chart, TextBox label, TextBox formula,
                                         Button ok, Button cancel, Action<string> changed) {
        var match=SimpleRule.Match(box.Rule??"");
        var sources=Engine.Sources(chart,box);
        ComboBox Field(string id, string text, int x, int y, int width) {
            var field=new ComboBox{Name=id,Font=Style.Font(14),DropDownStyle=ComboBoxStyle.DropDown};
            field.Items.AddRange((id=="target"?Engine.Sources(chart):sources).Keys.OrderBy(n=>n).ToArray());
            field.Text=text;
            Put(d,field,x,y,width,28);
            return field;
        }
        Label Title(string text,int x,int y,int width) {
            var cap=Caption(text,13,true,Style.Muted);
            Put(d,cap,x,y,width,20);
            return cap;
        }
        Title("Kutuda ne yazsın?",15,9,404);
        Put(d,label,15,31,404,44);
        var modeTitle=Title("Ne yapsın?",15,85,404);
        var mode=new ComboBox{Name="operation",DropDownStyle=ComboBoxStyle.DropDownList,Font=Style.Font(14)};
        mode.Items.AddRange(new[]{"Değer ata","Toplama (+)","Çıkarma (−)","Çarpma (×)","Bölme (÷)","İkiye katla","Karesini al","Sıfırla"});
        string op=match.Groups["op"].Value;
        mode.SelectedIndex=op.Length==0?0:1+"+-*/".IndexOf(op);
        Put(d,mode,15,108,404,28);
        var firstTitle=Title("İlk sayı veya değişken",15,146,195);
        var secondTitle=Title("İkinci sayı veya değişken",224,146,195);
        var first=Field("first",match.Success?match.Groups["a"].Value:"0",15,169,195);
        var second=Field("second",op.Length>0?match.Groups["b"].Value:"2",224,169,195);
        var targetTitle=Title("Sonuç hangi değişkene yazılsın?",15,207,404);
        var target=Field("target",match.Success?match.Groups["dest"].Value:"sayi",15,230,404);
        var help=Caption("Listeden seç veya yeni bir değişken adı yaz.",12,false,Style.Muted);
        help.Name="sources"; Put(d,help,15,258,404,30);
        var preview=Caption("",16,true,Style.Ink);
        preview.BackColor=Color.FromArgb(235,247,244);
        preview.Padding=new Padding(9,0,9,0);
        Put(d,preview,15,291,404,48);
        var advanced=new CheckBox{Checked=!match.Success && !string.IsNullOrWhiteSpace(box.Rule),Text="Kendim yazacağım",Font=Style.Font(13)};
        Put(d,advanced,15,350,270,24);
        formula.Multiline=true; formula.AcceptsReturn=true;
        Put(d,formula,15,110,404,180);
        var hint=Caption(Engine.Help(box.Kind),12,false,Style.Muted);
        Put(d,hint,15,294,404,50);
        Put(d,cancel,224,383,90,32); Put(d,ok,327,383,92,32);
        d.ClientSize=new Size(435,430);
        var controls=new Control[]{mode,firstTitle,first,secondTitle,second,targetTitle,target,help,preview};
        bool autoLabel=label.Text==box.Rule || label.Text==Style.Bilingual(box.Kind);
        bool internalEdit=false;
        label.TextChanged+=(_,_)=>{if(!internalEdit)autoLabel=false;};
        string lastRule=box.Rule??"";
        void Sync() {
            bool manual=advanced.Checked;
            int index=mode.SelectedIndex;
            bool binary=index>=1 && index<=4;
            foreach(var c in controls)c.Visible=!manual;
            formula.Visible=hint.Visible=manual;
            modeTitle.Text=manual?"İşlem kuralı":"Ne yapsın?";
            first.Visible=firstTitle.Visible=!manual && index!=7;
            firstTitle.Text=binary?"İlk sayı veya değişken":"Atanacak değer veya değişken";
            firstTitle.Width=first.Width=binary?195:404;
            secondTitle.Visible=second.Visible=!manual && binary;
            string dest=target.Text.Trim(), a=first.Text.Trim(), b=second.Text.Trim();
            string error="";
            bool Valid(string s)=>NamePattern.IsMatch(s)||Engine.ReadNumber(s,out _);
            if(!NamePattern.IsMatch(dest))error="Geçerli bir değişken adı yaz. Örnek: alan";
            else if(index!=7 && !Valid(a) && !(index==0 && Regex.IsMatch(a,"^(\"[^\"]*\"|'[^']*')$")))
                error="Bir sayı veya değişken seç."+(index==0?" Metni tırnak içine al.":"");
            else if(binary && !Valid(b))error="İkinci sayıyı veya değişkeni seç.";
            else if(index==4 && Engine.ReadNumber(b,out double n) && n==0)error="Bölen sıfır olamaz.";
            var operands=(binary?new[]{a,b}:index==7?Array.Empty<string>():new[]{a})
                .Where(v=>NamePattern.IsMatch(v) && !Engine.Constant(v))
                .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            string missing=operands.FirstOrDefault(v=>!sources.ContainsKey(v));
            help.ForeColor=ThemeColors.Fore(missing==null?Style.Muted:Color.Firebrick);
            help.Text=missing!=null?"“"+missing+"” için başka bir şekilde tanım bulunamadı.":
                operands.Length==0?"Listeden seç veya yeni bir değişken adı yaz.":
                string.Join("    •    ",operands.Select(v=>v+" → "+sources[v]));
            if(error=="" && missing!=null)error="Böyle bir değişken yok: "+missing;
            string expr=index switch {
                0=>a, 5=>a+" * 2", 6=>a+" * "+a, 7=>"0",
                _=>a+" "+"+-*/"[index-1]+" "+b
            };
            ok.Enabled=manual || error=="";
            preview.ForeColor=ThemeColors.Fore(error==""?Style.Ink:Color.Firebrick);
            string rule=manual?formula.Text.Trim():dest+" = "+expr;
            preview.Text=error==""?rule:error;
            if(!ok.Enabled)return;
            lastRule=rule;
            changed(rule);
            if(autoLabel && label.Text!=rule) {
                internalEdit=true; label.Text=rule; internalEdit=false;
            }
        }
        bool hasDraft=advanced.Checked;
        advanced.CheckedChanged+=(_,_)=>{
            if(advanced.Checked && !hasDraft)formula.Text=lastRule;
            hasDraft=true; Sync();
        };
        foreach(var c in new Control[]{first,second,target,formula})c.TextChanged+=(_,_)=>Sync();
        mode.SelectedIndexChanged+=(_,_)=>Sync();
        Sync();
    }
}
