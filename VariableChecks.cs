using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Akis;

partial class Engine {
    static readonly Regex NamesInExpression=new(
        @"""[^""]*""|'[^']*'|\b[\p{L}_][\p{L}\p{Nd}_]*\b(?!\s*\()");
    internal static bool Constant(string name)=>ReadBoolean(name,out _) ||
        name.Equals("pi",StringComparison.OrdinalIgnoreCase);

    // A definition is available only after its right-hand side has been evaluated.
    sealed class VariablesInBox {
        internal readonly Dictionary<string,string> Writes=new(StringComparer.OrdinalIgnoreCase);
        internal readonly Dictionary<string,bool> Reads=new(StringComparer.OrdinalIgnoreCase);

        void Read(string expression) {
            bool conditional=expression.Contains("&&") || expression.Contains("||");
            foreach(Match token in NamesInExpression.Matches(expression)) {
                string name=token.Value;
                if(token.Index>0 && token.Index+token.Length<expression.Length &&
                    char.IsWhiteSpace(expression[token.Index-1]) && char.IsWhiteSpace(expression[token.Index+token.Length]) &&
                    Regex.IsMatch(name,"^(and|or|xor)$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant))continue;
                if(name[0]=='"' || name[0]=='\'' || Constant(name) || Writes.ContainsKey(name))continue;
                if(!conditional || !Reads.ContainsKey(name))Reads[name]=conditional;
            }
        }
        void Write(string target,string detail="") {
            int bracket=target.IndexOf('[');
            if(bracket>=0) {
                Read(target.Substring(bracket));
                target=target.Substring(0,bracket).Trim();
            }
            if(target.Length>0)Writes[target]=detail;
        }
        void Scan(string statements) {
            foreach(string line in Statements(statements)) {
                var m=Assignment.Match(line);
                if(!m.Success) {
                    if(Increment.IsMatch(line))Read(line);
                    continue;
                }
                string target=m.Groups["name"].Value;
                if(m.Groups["op"].Value!="=")Read(target);
                Read(m.Groups["expr"].Value);
                Write(target);
            }
        }
        internal VariablesInBox(Box b) {
            string rule=(b.Rule??"").Trim();
            if(b.ActionId=="zero" || b.ActionId=="read")Write("sayi");
            if(b.ActionId=="store")Write("kayit");
            if(b.ActionId=="customRule")Scan(rule);
            if(b.Kind!=Shape.Function)Scan(b.Custom);
            if(b.Kind==Shape.Start || b.ActionId=="arraySize") {
                foreach(var item in SettingItems(b.Settings)) {
                    var pair=item.Split('=',2);
                    string name=pair[0].Split(':','[')[0].Trim();
                    if(pair.Length==2)Read(pair[1]);
                    Writes[name]=pair.Length==2 && ReadNumber(pair[1],out _)?" ("+pair[1].Trim()+")":"";
                }
            }
            if(IsBranch(b.Kind))Read(rule.Length>0?rule:b.Label??"");
            if(b.Kind==Shape.Display || (b.Kind==Shape.Data && b.DataOutput) ||
                b.ActionId=="customMessage" || b.ActionId=="customLog") {
                foreach(Match hole in Regex.Matches(HideEscapes(rule.Length>0?rule:b.Label??""),@"\{((?:""[^""]*""|'[^']*'|[^{}""'])+)\}"))
                    Read(hole.Groups[1].Value);
            }
            if(b.Kind==Shape.Function || b.Kind==Shape.Window) {
                if(b.Kind==Shape.Function && int.TryParse(b.ActionId,out int type)) {
                    if(type==LessonExamples.OwnFormula) {
                        try {Read(LessonExamples.OwnExpression(b));}catch(FormatException){}
                    } else if(type!=3 && type!=4 && type!=5 && type!=11) {
                        foreach(string arg in LessonExamples.Inputs(b.Settings??""))Read(arg);
                    }
                }
                Write(rule.Length==0?"sonuc":rule);
            }
            if(b.Kind==Shape.ManualInput || (b.Kind==Shape.Data && !b.DataOutput))
                Write(rule.Length==0?(ReadsText(b)?"metin":"sayi"):rule);
            if((b.Kind==Shape.Process || b.Kind==Shape.Preparation || b.Kind==Shape.Subprocess ||
                b.Kind==Shape.ManualWork) && b.ActionId!="customRule" && b.ActionId!="arraySize")Scan(rule);
        }
    }

    internal static Dictionary<string,string> Sources(Chart chart,Box exclude=null) {
        var sources=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        foreach(var box in chart.Boxes) {
            if(box==exclude)continue;
            foreach(var (name,detail) in new VariablesInBox(box).Writes) {
                string source=KindName(box.Kind)+detail;
                if(sources.TryGetValue(name,out var previous) && previous!=source)source="birden çok şekil";
                sources[name]=source;
            }
        }
        return sources;
    }

    static void CheckVariables(Chart chart,HashSet<string> reachable,List<Issue> issues) {
        var info=chart.Boxes.Where(b=>reachable.Contains(b.Id)).ToDictionary(b=>b.Id,b=>new VariablesInBox(b));
        var incoming=chart.Edges.Where(e=>reachable.Contains(e.From)).ToLookup(e=>e.To,e=>e.From);
        // Search predecessors, never the current assignment or an unrelated branch.
        bool HasSource(string id,string name) {
            var visited=new HashSet<string>{id};
            var pending=new Stack<string>();
            pending.Push(id);
            while(pending.Count>0) {
                foreach(string prev in incoming[pending.Pop()]) {
                    if(!visited.Add(prev) || !info.TryGetValue(prev,out var parent))continue;
                    if(parent.Writes.ContainsKey(name))return true;
                    pending.Push(prev);
                }
            }
            return false;
        }
        foreach(var box in chart.Boxes) {
            if(!info.TryGetValue(box.Id,out var vars))continue;
            foreach(var (name,conditional) in vars.Reads)
                if(!HasSource(box.Id,name))issues.Add(new Issue(box,"Böyle bir değişken yok: "+name,conditional));
        }
    }
}
