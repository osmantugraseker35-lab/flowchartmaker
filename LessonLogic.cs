using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Akis {
// What the Start, Function and Window shapes compute, without any window: shared by the Windows editor and the Android app.
static partial class LessonExamples {
    internal static readonly string[] Functions={"Üs al","Karekök al","Logaritma (10 tabanında)","Bugünün tarihini al","Metni büyük harfe çevir","Metnin uzunluğunu bul","Doğrusal arama","İkili arama","Kabarcık sıralama","Seçmeli sıralama","Eklemeli sıralama","Metni sayıya çevir","Hızlı sıralama","Birleştirme sıralaması","Kendim yazacağım"};
    internal static readonly string[] Arguments={"2;3","25","100","","merhaba","merhaba","7;9;2;7;4","7;2;4;7;9","9;2;7;4","9;2;7;4","9;2;7;4","42","9;2;7;4","9;2;7;4","2;3"};

    public const int NumberValue=0,TextValue=1,BooleanValue=2; // the "Tür" choices of the Start shape and the Process shape
    internal static string AddVariable(string settings,string name,string value,bool text){return AddVariable(settings,name,value,text?TextValue:NumberValue);}
    internal static string AddVariable(string settings,string name,string value,int kind){
        name=name.Trim();
        Engine.CheckName(name);
        if(Engine.SettingItems(settings).Any(item=>String.Equals(item.Split('=',':','[')[0].Trim(),name,StringComparison.OrdinalIgnoreCase)))
            throw new FormatException("Bu değişken zaten var. Yukarıdaki listeden değerini değiştirebilirsin.");
        if(kind==TextValue)value=QuoteText(value);
        else if(kind==BooleanValue){
            bool flag=false;
            if(value.Trim().Length>0 && !ReadFlag(value,out flag))throw new FormatException("Doğru / Yanlış için true veya false yaz.");
            name+=":Boolean";value=flag?"true":"false";
        }else{
            value=value.Trim();
            if(value.Length==0)value="0";
            if(!Engine.ReadNumber(value,out _))throw new FormatException("İlk değer için bir sayı yaz veya türü Metin seç.");
        }
        string prefix=settings.Trim().TrimEnd(';');
        return (prefix.Length==0?"":prefix+"; ")+name+"="+value;
    }
    // true / false, doğru / yanlış, and doğru / yanlış typed without Turkish letters (dogru / yanlis), as people type them.
    internal static bool ReadFlag(string value,out bool flag){
        string v=(value??"").Trim().ToLowerInvariant();
        if(v=="dogru"){flag=true;return true;}
        if(v=="yanlis"){flag=false;return true;}
        return Engine.ReadBoolean(value,out flag);
    }
    // Text as the engine reads it: "Ali", or 'O "iyi" dedi' when the text has a double quote. Both kinds of quote can't be written.
    internal static string QuoteText(string value){
        value=(value??"").Replace("\r","").Replace("\n"," ");
        if(!value.Contains('"'))return "\""+value+"\"";
        if(!value.Contains('\''))return "'"+value+"'";
        throw new FormatException("Metinde hem çift tırnak (\") hem tek tırnak (') birlikte kullanılamaz.");
    }
    public const int OwnFormula=14; // "Kendim yazacağım": Box.Custom is the formula, its inputs are a, b, c...
    // The formula with every input written in place of its letter (a the first input, b the second, ...), outside quoted text;
    // a word followed by ( or [ is a function or an array, so it stays. A letter with no input is a variable of the chart.
    // Splits the inputs at ';' but not inside quotes ("x;y";2 is two inputs); an empty input stays, so its number is right.
    internal static string[] Inputs(string s){
        var list=new List<string>();var cur=new StringBuilder();char q='\0';
        foreach(char c in s){if((c=='"'||c=='\'')&&(q=='\0'||q==c))q=q=='\0'?c:'\0';else if(c==';'&&q=='\0'){list.Add(cur.ToString().Trim());cur.Clear();continue;}cur.Append(c);}
        list.Add(cur.ToString().Trim());return list.ToArray();
    }
    internal static string OwnExpression(Box box){
        string formula=(box.Custom??"").Replace("\r"," ").Replace("\n"," ").Trim(); // one expression, however many lines it takes
        if(formula.Length==0)throw new FormatException("Fonksiyonun formülünü yaz. Örnek: a ^ 2 + b * 3");
        string settings=(box.Settings??"").Trim();
        string[] inputs=settings.Length==0?new string[0]:Inputs(settings);
        var sb=new StringBuilder();char q='\0';
        for(int i=0;i<formula.Length;){
            char c=formula[i];
            if((c=='"'||c=='\'')&&(q=='\0'||q==c)){q=q=='\0'?c:'\0';sb.Append(c);i++;continue;}
            if(q!='\0'||!(char.IsLetter(c)||c=='_')||(i>0&&(char.IsLetterOrDigit(formula[i-1])||formula[i-1]=='_'))){sb.Append(c);i++;continue;}
            int j=i;while(j<formula.Length&&(char.IsLetterOrDigit(formula[j])||formula[j]=='_'))j++;
            int k=j;while(k<formula.Length&&char.IsWhiteSpace(formula[k]))k++;
            bool named=k<formula.Length&&(formula[k]=='('||formula[k]=='[');
            int at=j-i==1&&c>='a'&&c<='z'?c-'a':-1;
            if(at>=0&&at<inputs.Length&&!named){
                string input=inputs[at];
                if(input.Length==0)throw new FormatException("Fonksiyonun "+(at+1)+". girdisi boş.");
                if(Regex.IsMatch(input,@"^-?\d+,\d+$"))input=input.Replace(',','.'); // 2,5 is a number here too, not two arguments
                sb.Append(Regex.IsMatch(input,@"^(?:""[^""]*""|'[^']*'|[\p{L}_][\p{L}\p{Nd}_]*|\d+(?:\.\d+)?)$")?input:"("+input+")");
            }
            else sb.Append(formula,i,j-i);
            i=j;
        }
        return sb.ToString();
    }
    public static string Function(Box box,Dictionary<string,double> numbers,Dictionary<string,string> texts){
        int type;if(!int.TryParse(box.ActionId,out type)||type<0||type>=Functions.Length)throw new FormatException("Fonksiyon şeklinden bir işlem seç.");
        string key=String.IsNullOrWhiteSpace(box.Rule)?"sonuc":box.Rule;Engine.CheckName(key);
        if(type==OwnFormula)return Engine.ApplyCurrent(key+" = "+OwnExpression(box),numbers,texts); // as an assignment: numbers, text and true/false alike
        string[] a=Inputs(box.Settings??""); // "a;b" stays one input
        Func<int,double> num=i=>{if(i>=a.Length)throw new FormatException("Fonksiyonun girdileri eksik.");return Arithmetic.Value(a[i],numbers,texts);}; // sqrt(len(s)) reads the text s
        Func<string> text=()=>{if(a.Length==0||a[0].Length==0)throw new FormatException("Fonksiyonun girdileri eksik.");return TextInput(a[0],numbers,texts);}; // only the text functions read it
        double result=0;string output=null;
        switch(type){
            case 0:result=Finite(Math.Pow((double)num(0),(double)num(1)));break;
            case 1:result=Finite(Math.Sqrt((double)num(0)));break;
            case 2:result=Finite(Math.Log10((double)num(0)));break;
            case 3:output=DateTime.Today.ToString("dd.MM.yyyy");break;
            case 4:output=text().ToUpper(System.Globalization.CultureInfo.GetCultureInfo("tr-TR"));break;
            case 5:result=text().Length;break;
            case 6:case 7:var target=num(0);var data=a.Skip(1).Select(x=>Arithmetic.Value(x,numbers,texts)).ToArray();result=Search(data,target,type==7);break;
            case 11:if(!Engine.ReadNumber(text(),out result))throw new FormatException("Metin bir sayıya dönüştürülemedi.");result=Arithmetic.R(result);break;
            default:var list=a.Select(x=>Arithmetic.Value(x,numbers,texts)).ToArray();Sort(list,type);output=String.Join("; ",list.Select(Engine.Number));break;
        }
        if(output!=null){texts[key]=output;numbers.Remove(key);}else{result=Engine.FitCurrent(key,result);numbers[key]=result;texts.Remove(key);output=Engine.Number(result);} // an Integer target keeps the whole part
        return key+" = "+output;
    }
    // The text a text function works on: a text variable, quoted text ("a" + "b", 'abc') or the words as typed (merhaba); a number variable is an error.
    // The Flowgorithm export reads it the same way (Formats: case 5).
    static string TextInput(string s,Dictionary<string,double> numbers,Dictionary<string,string> texts){
        string t;if(texts.TryGetValue(s,out t))return t;
        if(Engine.TextOf(s,numbers,texts,out t))return t; // t[i]: an element of a text array
        if(s.IndexOf('[')>0){string array=s.Substring(0,s.IndexOf('[')).Trim()+"[";if(numbers.Keys.Any(k=>k.StartsWith(array,StringComparison.OrdinalIgnoreCase)))throw new FormatException(s+" bir sayı dizisinin elemanı. Bu fonksiyon metin ister.");}
        if(s.StartsWith("\"")||s.StartsWith("'")){if(!Engine.TextOf(s,numbers,texts,out t))throw new FormatException("Metin okunamadı: "+s);return t;}
        if(numbers.ContainsKey(s))throw new FormatException(s+" bir sayı. Bu fonksiyon metin ister: \"metin\" ya da bir metin değişkeni yaz.");
        return s.Trim('"');
    }
    static double Finite(double value){return Arithmetic.R(value);} // 15 digits, as every number (Arithmetic.R)
    static int Search(double[] items,double target,bool binary){
        if(!binary)return Array.IndexOf(items,target);
        for(int i=1;i<items.Length;i++)if(items[i-1]>items[i])throw new FormatException("İkili arama için liste küçükten büyüğe sıralanmalı.");
        int lo=0,hi=items.Length-1;while(lo<=hi){int mid=lo+(hi-lo)/2;if(items[mid]==target)return mid;if(items[mid]<target)lo=mid+1;else hi=mid-1;}return -1;
    }
    static void Swap(double[] a,int i,int j){double t=a[i];a[i]=a[j];a[j]=t;}
    static void Sort(double[] a,int kind){
        if(a.Length>1000)throw new FormatException("En fazla 1.000 değer sırala.");
        if(a.Any(double.IsNaN))throw new FormatException("Sıralanacak listede tanımsız bir değer var (ör. 0/0). Tanımsız bir değer sıralanamaz."); // each method would put it somewhere else
        if(kind==12){Quick(a,0,a.Length-1);return;}
        if(kind==13){Merge(a,new double[a.Length],0,a.Length);return;}
        for(int i=0;i<a.Length;i++){
            if(kind==8){for(int j=0;j<a.Length-1-i;j++)if(a[j]>a[j+1])Swap(a,j,j+1);}
            else if(kind==9){int min=i;for(int j=i+1;j<a.Length;j++)if(a[j]<a[min])min=j;Swap(a,i,min);}
            else{for(int j=i;j>0 && a[j-1]>a[j];j--)Swap(a,j-1,j);}
        }
    }
    static void Quick(double[] a,int l,int r){
        if(l>=r)return;int i=l,j=r;double pivot=a[l+(r-l)/2];
        while(i<=j){while(a[i]<pivot)i++;while(a[j]>pivot)j--;if(i<=j)Swap(a,i++,j--);}
        Quick(a,l,j);Quick(a,i,r);
    }
    static void Merge(double[] a,double[] tmp,int l,int r){
        if(r-l<2)return;int mid=l+(r-l)/2;Merge(a,tmp,l,mid);Merge(a,tmp,mid,r);
        int i=l,j=mid;for(int k=l;k<r;k++)tmp[k]=(j>=r || (i<mid&&a[i]<=a[j]))?a[i++]:a[j++];
        Array.Copy(tmp,l,a,l,r-l);
    }
    public static string Test(Chart chart,string supplied,string expected){
        var issues=Engine.Problems(chart).Where(i=>!i.Warning).ToList();if(issues.Count>0)return "Şemayı kontrol et: "+issues[0].Text;
        var engine=new Engine(chart.Copy());var inputs=new Queue<string>(supplied.Length==0?new string[0]:supplied.Replace("\r","").Split('\n'));
        var report=new List<string>();
        try{while(!engine.Finished){
            string value=null;if(engine.Input){if(engine.Current.ActionId=="click")value="1";else if(inputs.Count>0)value=inputs.Dequeue();else if(Engine.ReadsText(engine.Current))value="";else throw new FormatException("Bir girdi daha gerekli: "+engine.Current.Label);}
            report.Add((engine.Steps+1)+". "+engine.Step(value));}
            string actual=engine.LatestOutput??"";return ((actual==(expected??""))?"Geçti":"Çıktı farklı") + Environment.NewLine+"Beklenen: "+expected+Environment.NewLine+"Gerçek: "+actual+Environment.NewLine+Environment.NewLine+String.Join(Environment.NewLine,report);
        }catch(Exception ex){return "Hata: "+ex.Message+Environment.NewLine+String.Join(Environment.NewLine,report);} // never close the app from the test dialog
    }
}
}
