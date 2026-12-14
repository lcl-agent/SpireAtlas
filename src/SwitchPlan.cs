using System;
using System.Collections.Generic;
using System.Linq;

namespace Spire {
// One entry per user operation. Store only explicit differences from the
// baseline, so new downloads never inherit the state of a previous list slot.
internal sealed class SwitchPlan {
    const int Limit=50;
    static readonly StringComparer Keys=StringComparer.OrdinalIgnoreCase;
    readonly List<Dictionary<string,bool>> history=new List<Dictionary<string,bool>>();
    Dictionary<string,Mod> rows;
    int position;
    internal bool CanUndo {get{return position>0;}}
    internal bool CanRedo {get{return position+1<history.Count;}}

    static Dictionary<string,Mod> Index(Catalog catalog){
        return catalog.All.Where(m=>!m.Pair).GroupBy(m=>m.PlanKey,Keys)
            .Where(g=>g.Count()==1).ToDictionary(g=>g.Key,g=>g.First(),Keys);
    }
    static bool Same(Dictionary<string,bool> a,Dictionary<string,bool> b){
        if(a.Count!=b.Count)return false;
        foreach(var item in a){
            bool value;
            if(!b.TryGetValue(item.Key,out value)||value!=item.Value)return false;
        }
        return true;
    }
    internal void Reset(Catalog catalog){
        rows=Index(catalog);
        history.Clear();position=0;
        history.Add(new Dictionary<string,bool>(Keys));
        Restore();
    }
    void Restore(){
        var state=history[position];
        foreach(var item in rows){
            bool value;
            item.Value.On=state.TryGetValue(item.Key,out value)?value:item.Value.Baseline;
        }
    }
    internal bool Edit(IEnumerable<KeyValuePair<Mod,bool>> changes){
        var next=new Dictionary<string,bool>(history[position],Keys);
        foreach(var item in changes){
            var mod=item.Key;
            Mod current;
            if(!rows.TryGetValue(mod.PlanKey,out current)||current!=mod)
                throw new InvalidOperationException("清单已变化或有冲突，整组开关保持原样。请刷新后再试。");
            if(item.Value==mod.Baseline)next.Remove(mod.PlanKey);
            else next[mod.PlanKey]=item.Value;
        }
        if(Same(history[position],next))return false;
        history.RemoveRange(position+1,history.Count-position-1);
        history.Add(next);
        if(history.Count>Limit+1)history.RemoveAt(0);
        position=history.Count-1;
        Restore();return true;
    }
    internal bool Step(int direction){
        if(direction!=1&&direction!=-1||position+direction<0||position+direction>=history.Count)return false;
        position+=direction;Restore();return true;
    }
    internal List<Mod> Unmatched(Catalog fresh){
        var available=Index(fresh);
        return history[position].Keys.Where(key=>!available.ContainsKey(key)).Select(key=>rows[key]).ToList();
    }

    // Keep independent undo and redo steps when only workshop changes commit.
    // Remove applied identities from every step, then collapse adjacent no-ops.
    internal void Rebase(Catalog fresh,IEnumerable<Mod> committed=null){
        var available=Index(fresh);
        var removed=new HashSet<string>((committed??Enumerable.Empty<Mod>()).Select(m=>m.PlanKey),Keys);
        var remapped=new List<Dictionary<string,bool>>();
        int nextPosition=0;
        for(int i=0;i<history.Count;i++){
            var state=new Dictionary<string,bool>(Keys);
            foreach(var item in history[i]){
                Mod mod;
                if(!removed.Contains(item.Key)&&available.TryGetValue(item.Key,out mod)&&item.Value!=mod.Baseline)
                    state.Add(item.Key,item.Value);
            }
            if(remapped.Count==0||!Same(remapped.Last(),state))remapped.Add(state);
            if(i==position)nextPosition=remapped.Count-1;
        }
        history.Clear();history.AddRange(remapped);
        rows=available;position=nextPosition;Restore();
    }
}

// Freeze the scope of a confirmation. Held edits are evaluated at their actual
// value without changing any live switches, even temporarily.
internal sealed class ApplyPlan {
    internal readonly List<Mod> Pending,Held;
    readonly Dictionary<Mod,bool> effective;
    internal ApplyPlan(Catalog catalog,bool workshopOnly){
        Pending=new List<Mod>();Held=new List<Mod>();
        effective=new Dictionary<Mod,bool>();
        foreach(var m in catalog.All){
            bool hold=workshopOnly&&m.Previous==null&&m.Dirty;
            if(hold)Held.Add(m);
            else if(m.NeedsApply)Pending.Add(m);
            effective.Add(m,hold?m.Original:m.On);
        }
    }
    internal bool Enabled(Mod m){return effective[m];}
    internal List<Change> Changes(){
        return Pending.SelectMany(m=>Change.ForState(m,Enabled(m))).ToList();
    }
}
}
