using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace Akis {
// The dialogs of the Start, Function and Window shapes and the test dialog (Windows). The parts that only compute are in LessonLogic.cs.
static partial class LessonExamples {
    static TextBox TextField(Form f,string label,string value,int y){f.Controls.Add(new Label{Text=label,Left=14,Top=y,Width=465});var t=new TextBox{Text=value,Left=14,Top=y+23,Width=465};f.Controls.Add(t);return t;}
    static Button ButtonAt(Form f,string label,int x,int y,DialogResult result){var b=new Button{Text=label,Left=x,Top=y,Width=112,Height=30,DialogResult=result};f.Controls.Add(b);return b;}
    static Form Dialog(string title,int height){return new Form{Text=title,ClientSize=new Size(495,height),StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog,MinimizeBox=false,MaximizeBox=false};}
    public static void EditSpecial(IWin32Window owner,Box box,Action<Action> modify){
        bool function=box.Kind==Shape.Function,window=box.Kind==Shape.Window;
        using(var f=Dialog(Engine.KindName(box.Kind),function?298:window?292:215)){
            var label=TextField(f,"Şekilde ne yazsın?",box.Label,14);
            var pick=new ComboBox{Left=14,Top=92,Width=465,DropDownStyle=ComboBoxStyle.DropDownList};
            f.Controls.Add(new Label{Text="Ne yapsın?",Left=14,Top=69});f.Controls.Add(pick);
            pick.Items.AddRange(function?Functions:window?new[]{"Sayı al ve düğmeyle devam et","Metin al ve düğmeyle devam et","Düğmeye basılınca bir değer ata"}:new[]{"Başlangıç değişkenleri oluştur","Sayıyı sıfırdan başlat","Başlangıç mesajı göster"});
            int idx=0;if(function)int.TryParse(box.ActionId,out idx);else if(window)idx=box.ActionId=="text"?1:box.ActionId=="click"?2:0;else idx=box.ActionId=="zero"?1:box.ActionId=="message"?2:0;
            pick.SelectedIndex=Math.Max(0,Math.Min(idx,pick.Items.Count-1));
            string picture=box.Picture??"";
            var settings=TextField(f,function?"Girdiler (birden fazla değer için ; kullan)":window?"Pencere mesajı":"Değişkenler (ör. sayac=1; toplam=0; ad=\"Ada\")",box.Settings??"",125);
            var variable=function||window?TextField(f,function?"Sonucun kaydedileceği değişken":"Değerin kaydedileceği değişken",String.IsNullOrWhiteSpace(box.Rule)?"sonuc":box.Rule,181):null;
            if(function){if(String.IsNullOrWhiteSpace(settings.Text))settings.Text=Arguments[pick.SelectedIndex];int shown=pick.SelectedIndex;pick.SelectedIndexChanged+=(s,e)=>{if(String.IsNullOrWhiteSpace(settings.Text)||(shown>=0&&shown<Arguments.Length&&settings.Text.Trim()==Arguments[shown]))settings.Text=Arguments[pick.SelectedIndex];shown=pick.SelectedIndex;};} // typed inputs stay; only the sample changes
            if(window){
                var add=ButtonAt(f,"Görsel seç…",14,247,DialogResult.None);
                var remove=ButtonAt(f,"Görseli kaldır",132,247,DialogResult.None);
                add.Click+=(s,e)=>{using(var file=new OpenFileDialog{Filter="PNG ve JPEG (*.png;*.jpg;*.jpeg)|*.png;*.jpg;*.jpeg"})if(file.ShowDialog(f)==DialogResult.OK){
                    try{if(new FileInfo(file.FileName).Length>1000000)throw new FormatException("Görsel en fazla 1 MB olabilir.");using(var img=Image.FromFile(file.FileName))picture=Convert.ToBase64String(File.ReadAllBytes(file.FileName));add.Text="Görseli değiştir";}
                    catch(Exception ex){MessageBox.Show(f,ex.Message,"Görsel açılamadı");}
                }};remove.Click+=(s,e)=>{picture="";add.Text="Görsel seç…";};
            }
            Func<bool> addPending=()=>true;
            if(box.Kind==Shape.Start) addPending=VariableEntry(f,pick,settings);
            int bottom=function?252:247;
            // "Kendim yazacağım": a Function's own formula, or statements a Start or Window runs before its own work; any length
            var own=new TextBox{Text=Regex.Replace(box.Custom??"","\r?\n","\r\n"),Left=14,Width=465,Height=96,Multiline=true,ScrollBars=ScrollBars.Vertical,AcceptsReturn=true,MaxLength=0};
            var ownLabel=new Label{Left=14,Width=465,Height=20,Text=function?"Formül: girdileri a, b, c… diye kullan (ör. a ^ 2 + b * 3)":"Önce çalışacak işlemler (ör. sayac += 1; toplam = 0)"};
            int checkTop=window?bottom+36:bottom;
            var ownCheck=function?null:new CheckBox{Text="Kendim yazacağım",Left=14,Top=checkTop,Width=300,Checked=!String.IsNullOrWhiteSpace(box.Custom)};
            f.Controls.Add(ownLabel);f.Controls.Add(own);if(ownCheck!=null)f.Controls.Add(ownCheck);
            var ok=ButtonAt(f,"Uygula",367,bottom,DialogResult.OK);var cancel=ButtonAt(f,"Vazgeç",249,bottom,DialogResult.Cancel);
            f.AcceptButton=ok;f.CancelButton=cancel;
            Func<bool> ownShown=()=>function?pick.SelectedIndex==OwnFormula:ownCheck.Checked;
            Action layout=()=>{
                bool shown=ownShown();int y=function?bottom:checkTop+28;
                ownLabel.Top=y;own.Top=y+22;ownLabel.Visible=own.Visible=shown;
                ok.Top=cancel.Top=shown?y+128:function?y:y+4;f.ClientSize=new Size(495,ok.Top+46);
            };
            if(function)pick.SelectedIndexChanged+=(s,e)=>layout();else ownCheck.CheckedChanged+=(s,e)=>layout();
            f.FormClosing+=(s,e)=>{if(f.DialogResult==DialogResult.OK && !addPending())e.Cancel=true;};
            layout();
            if(f.ShowDialog(owner)!=DialogResult.OK)return;
            string action=function?pick.SelectedIndex.ToString():window?new[]{"","text","click"}[pick.SelectedIndex]:new[]{"","zero","message"}[pick.SelectedIndex];
            string custom=ownShown()?own.Text.Trim():"";
            modify(()=>{box.Label=label.Text;box.ActionId=action;if(pick.SelectedIndex==0 || function||window)box.Settings=settings.Text.Trim();else box.Settings="";if(variable!=null)box.Rule=variable.Text.Trim();box.Picture=picture;box.Custom=custom;});
        }
    }
    static Func<bool> VariableEntry(Form f,ComboBox pick,TextBox settings){
        var name=new TextBox{Left=14,Top=198,Width=137,PlaceholderText="Ör. boy"};
        var value=new TextBox{Left=254,Top=198,Width=115,PlaceholderText="0"};
        var type=new ComboBox{Left=159,Top=198,Width=87,DropDownStyle=ComboBoxStyle.DropDownList};
        type.Items.AddRange(new[]{"Sayı","Metin","Doğru / Yanlış"});type.SelectedIndex=0;type.DropDownWidth=130;
        type.SelectedIndexChanged+=(s,e)=>value.PlaceholderText=type.SelectedIndex==NumberValue?"0":type.SelectedIndex==TextValue?"Ör. Ada":"true / false";
        var add=ButtonAt(f,"+ Ekle",377,195,DialogResult.None);add.Width=102;
        f.Controls.AddRange(new Control[]{name,value,type,
            new Label{Left=14,Top=177,Width=137,Text="Değişken adı"},
            new Label{Left=159,Top=177,Width=87,Text="Tür"},
            new Label{Left=254,Top=177,Width=115,Text="İlk değer"}});
        void ShowEntry(){settings.Enabled=name.Enabled=value.Enabled=type.Enabled=add.Enabled=pick.SelectedIndex==0;}
        pick.SelectedIndexChanged+=(s,e)=>ShowEntry();ShowEntry();
        bool Append(){
            try{
                settings.Text=AddVariable(settings.Text,name.Text,value.Text,type.SelectedIndex);
                settings.SelectionStart=settings.Text.Length;settings.ScrollToCaret();
                name.Clear();value.Clear();name.Focus();return true;
            }catch(FormatException ex){MessageBox.Show(f,ex.Message,"Değişken eklenemedi");return false;}
        }
        add.Click+=(s,e)=>Append();
        return ()=>pick.SelectedIndex!=0 || (name.Text=="" && value.Text=="") || Append();
    }
    public static string WindowInput(IWin32Window owner,Box box){
        using(var f=Dialog(String.IsNullOrWhiteSpace(box.Label)?"Veri girişi":box.Label.Replace('\n',' '),String.IsNullOrEmpty(box.Picture)?163:340)){
            string prompt=String.IsNullOrWhiteSpace(box.Settings)?"Devam etmek için değer gir.":box.Settings;
            TextBox field=TextField(f,prompt,"",14);
            if(box.ActionId=="click"){field.Text="1";field.Visible=false;}
            if(!String.IsNullOrEmpty(box.Picture)){
                using(var bytes=new MemoryStream(Convert.FromBase64String(box.Picture)))
                using(var img=Image.FromStream(bytes))
                using(var preview=new Bitmap(img)){
                    f.Controls.Add(new PictureBox{Image=preview,Left=14,Top=70,Width=465,Height=205,SizeMode=PictureBoxSizeMode.Zoom});
                    return ShowWindow(f,owner,field,box,294);
                }
            }
            return ShowWindow(f,owner,field,box,109);
        }
    }
    static string ShowWindow(Form f,IWin32Window owner,TextBox field,Box box,int y){
        var go=ButtonAt(f,"Devam et",367,y,DialogResult.OK);f.AcceptButton=go;
        f.CancelButton=ButtonAt(f,"Vazgeç",249,y,DialogResult.Cancel);
        go.Click+=(s,e)=>{double value;if(!Engine.ReadsText(box) && !Engine.ReadNumber(field.Text,out value)){f.DialogResult=DialogResult.None;MessageBox.Show(f,"Geçerli bir sayı gir.");field.Focus();}};
        return f.ShowDialog(owner)==DialogResult.OK?field.Text:null;
    }
    public static void TestDialog(IWin32Window owner,Chart chart){
        using(var f=Dialog("Test senaryosu",460)){
            var input=TextField(f,"Girdileri sırayla yaz (her satırda bir girdi)","",12);input.Multiline=true;input.Height=68;
            var expected=TextField(f,"Beklenen son çıktı","",110);
            var report=TextField(f,"Test sonucu ve izlenen adımlar","",207);report.Multiline=true;report.ReadOnly=true;report.Height=205;report.ScrollBars=ScrollBars.Vertical;
            var run=ButtonAt(f,"Test et",367,166,DialogResult.None);run.Click+=(s,e)=>report.Text=Test(chart,input.Text,expected.Text);
            f.ShowDialog(owner);
        }
    }
}
}
