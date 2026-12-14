using System;
using System.Collections.Generic;
using System.Linq;

namespace Spire {
// Compare persisted inputs only. Scheduled edits belong to SwitchPlan.
internal sealed class CatalogDelta {
    internal readonly List<string> Changed=new List<string>();
    internal readonly bool NewErrors,ResolvedErrors;
    internal bool Unchanged {get{return Changed.Count==0&&!NewErrors&&!ResolvedErrors;}}
    internal CatalogDelta(Catalog before,Catalog after){
        var disk=before.All.ToLookup(m=>m.File,StringComparer.OrdinalIgnoreCase);
        foreach(var m in after.All){
            var prev=disk[m.File].FirstOrDefault();
            if(prev==null||prev.PackStamp!=m.PackStamp||prev.Hash!=m.Hash||prev.Pair!=m.Pair||prev.NativeState!=m.NativeState||
               prev.Account!=m.Account||prev.NativeOff!=m.NativeOff||prev.Original!=m.Original||
               !Data.Same(prev.RowKey,m.RowKey)||prev.Baseline!=m.Baseline||
               (prev.Previous==null?"":prev.Previous.Hash)!=(m.Previous==null?"":m.Previous.Hash))
                Changed.Add(m.Name);
        }
        var files=new HashSet<string>(after.All.Select(m=>m.File),StringComparer.OrdinalIgnoreCase);
        Changed.AddRange(before.All.Where(m=>!files.Contains(m.File)).Select(m=>m.Name));
        if(after.NativeDisabled!=before.NativeDisabled)Changed.Add("游戏模组总开关");
        if(after.GameVersion!=before.GameVersion)Changed.Add("游戏版本");
        NewErrors=after.Errors.Except(before.Errors).Any();
        ResolvedErrors=before.Errors.Except(after.Errors).Any();
    }
}
}
