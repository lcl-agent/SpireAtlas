using System;
using System.Collections.Generic;
using System.Linq;

namespace Spire {
// The same rules are used for the current draft and a scoped confirmation.
// Only Publish writes to the display. Previewing a subset cannot change it.
internal sealed class PlanReview {
    static readonly StringComparer Ids=StringComparer.OrdinalIgnoreCase;
    readonly Dictionary<Mod,List<string>> issues=new Dictionary<Mod,List<string>>();
    readonly Dictionary<Mod,string> hints=new Dictionary<Mod,string>();
    readonly HashSet<Mod> enabled;
    readonly ILookup<string,Mod> active;
    readonly Catalog catalog;
    internal PlanReview(Catalog catalog,Func<Mod,bool> selected){
        this.catalog=catalog;
        var installed=catalog.All.ToLookup(m=>m.Id,Ids);
        enabled=new HashSet<Mod>(catalog.All.Where(selected));
        active=catalog.All.Where(enabled.Contains).ToLookup(m=>m.Id,Ids);
        var controllerWarning=SkinIntegration.Warning(enabled);
        foreach(var m in catalog.All){
            var notes=new List<string>();
            issues.Add(m,notes);
            bool on=enabled.Contains(m);
            if(m.Drift&&on==m.Baseline)notes.Add("清单状态与上次应用不一致，可能已被更新");
            if(m.Pair)notes.Add("同一目录有启用和停用两份清单，请核对版本");
            if(!on)continue;
            if(controllerWarning!=""&&SkinIntegration.Selector(m))notes.Add(controllerWarning);
            if(Duplicate(m))notes.Add("多份同 ID 模组同时启用");
            if(m.NativeOff&&m.Account==null)notes.Add("游戏设置内已停用，请在游戏中核对");
            if(Catalog.Older(catalog.GameVersion,m.MinGame))notes.Add("需要游戏版本 ≥ "+m.MinGame);
            foreach(var n in m.Needs){
                var matches=active[n.Id];
                if(!matches.Any())notes.Add((installed.Contains(n.Id)?"前置已停用 · ":"缺少前置 · ")+n.Id);
                else if(matches.All(x=>Catalog.Older(x.Version,n.Min)))notes.Add("需要 "+n.Id+" ≥ "+n.Min);
            }
        }
    }
    internal bool Duplicate(Mod m){return enabled.Contains(m)&&active[m.Id].Count()>1;}
    internal void CheckOutfits(IEnumerable<Mod> mixed,Func<Mod,bool> body){
        foreach(var m in mixed.Where(body))
            issues[m].Add("套装有多个主体，已拆开显示，组件暂时独立。请核对搭配规则");
    }
    internal void CheckHero(string hero,IEnumerable<List<Mod>> groups,Func<Mod,bool> body){
        var bodies=groups.Select(g=>g.FirstOrDefault(m=>enabled.Contains(m)&&body(m)))
            .Where(m=>m!=null).Distinct().ToList();
        if(bodies.Count<2)return;
        var tools=enabled.Where(SkinIntegration.Selector).ToList();
        if(tools.Count==1&&!catalog.NativeDisabled&&issues[tools[0]].Count==0&&bodies.All(SkinIntegration.Eligible)){
            foreach(var m in bodies)hints[m]=hero+" 有 "+bodies.Count+" 套候选外观，请核对游戏内换肤工具的实际选择。";
        }else foreach(var m in bodies)issues[m].Add(hero+" 同时启用了多套外观，请核对");
    }
    internal void Publish(){
        foreach(var entry in issues){
            entry.Key.SkinHint=hints.ContainsKey(entry.Key)?hints[entry.Key]:"";
            entry.Key.Issues.Clear();
            entry.Key.Issues.AddRange(entry.Value);
        }
    }
    internal static string Report(Catalog catalog,Func<Mod,IEnumerable<string>> problems,IEnumerable<string> advice=null){
        var lines=new List<string>(catalog.Errors);
        if(catalog.NativeDisabled)lines.Add("游戏设置中的模组总开关已关闭。");
        foreach(var m in catalog.All)foreach(var note in problems(m))lines.Add(m.Name+" · "+note);
        // Hints for a known selector belong in the outfit UI, not in every launch confirmation.
        if(advice!=null||!catalog.All.Any(m=>m.On&&SkinIntegration.Primary(m)))
            lines.AddRange((advice??catalog.All.Select(m=>m.SkinHint)).Where(x=>!string.IsNullOrEmpty(x)));
        return string.Join("\n",lines.Distinct());
    }
    internal string Report(){return Report(catalog,m=>issues[m],enabled.Any(SkinIntegration.Primary)?Enumerable.Empty<string>():hints.Values);}

    // Compute a transitive proposal first. Never guess between two providers.
    internal static Dictionary<Mod,bool> Prerequisites(Catalog catalog){
        var all=catalog.All.ToLookup(m=>m.Id,Ids);
        var result=new Dictionary<Mod,bool>();
        var queue=new Queue<Mod>(catalog.All.Where(m=>m.On));
        while(queue.Count>0)foreach(var n in queue.Dequeue().Needs){
            var choices=all[n.Id];
            if(choices.Count()!=1)continue;
            var candidate=choices.First();
            if(candidate.On||candidate.Pair||result.ContainsKey(candidate)||Catalog.Older(candidate.Version,n.Min))continue;
            result.Add(candidate,true);queue.Enqueue(candidate);
        }
        return result;
    }
}
}
