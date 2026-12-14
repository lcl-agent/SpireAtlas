using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
namespace Spire {
public partial class Manager {
    // Keep the same selection when .off is added or removed. Unresolved pairs
    // deliberately keep their physical names and never inherit a planned switch.
    static string RowKey(Mod m){
        return (m.Pair?m.File:m.Key)+"\0"+m.Workshop+"\0"+m.Id;
    }
    void Refresh(){Rescan(false);}
    bool Rescan(bool beforeWrite,Catalog automatic=null){
        if(File.Exists(tx.Pending)){if(automatic==null)Review();return false;}
        bool live=automatic!=null;
        var fresh=automatic??Catalog.Load(p,useGameData);
        var old=All;
        var changed=new List<string>();
        var disk=old.ToLookup(m=>m.File,StringComparer.OrdinalIgnoreCase);
        foreach(var m in fresh.All){
            var prev=disk[m.File].FirstOrDefault();
            if(prev==null||prev.Hash!=m.Hash||prev.Pair!=m.Pair||prev.NativeState!=m.NativeState||prev.Account!=m.Account||
               (prev.Previous==null?"":prev.Previous.Hash)!=(m.Previous==null?"":m.Previous.Hash))
                changed.Add(m.Name);
        }
        var files=new HashSet<string>(fresh.All.Select(m=>m.File),StringComparer.OrdinalIgnoreCase);
        changed.AddRange(old.Where(m=>!files.Contains(m.File)).Select(m=>m.Name));
        bool newErrors=fresh.Errors.Except(cat.Errors).Any();
        if(live&&newErrors){
            ShowNotice("工坊文件暂时无法完整读取，已保留上次列表和开关。","重新核对",Refresh);
            return false;
        }
        if(live&&changed.Count==0&&!cat.Errors.Except(fresh.Errors).Any())return true;
        var page=Capture();
        var oldIndex=Enumerable.Range(0,old.Count).Where(i=>!old[i].Pair)
            .GroupBy(i=>RowKey(old[i]),StringComparer.OrdinalIgnoreCase).Where(g=>g.Count()==1)
            .ToDictionary(g=>g.Key,g=>g.First(),StringComparer.OrdinalIgnoreCase);
        var unique=new HashSet<string>(fresh.All.Where(m=>!m.Pair).GroupBy(RowKey,StringComparer.OrdinalIgnoreCase)
            .Where(g=>g.Count()==1).Select(g=>g.Key),StringComparer.OrdinalIgnoreCase);
        int[] links=fresh.All.Select(m=>{
            int index;var key=RowKey(m);
            return !m.Pair&&unique.Contains(key)&&oldIndex.TryGetValue(key,out index)?index:-1;
        }).ToArray();
        var retained=new HashSet<int>(links);
        var lost=old.Where((m,i)=>m.Dirty&&!retained.Contains(i)).ToList();
        if(lost.Count>0){
            var note="以下清单已移除、ID 已变化或存在冲突，无法安全保留开关。\n\n"+
                string.Join("\n",lost.Select(m=>m.Name+"  ·  "+m.Id+"\n"+m.File));
            if(beforeWrite||live){
                ShowNotice("已保留原计划 · "+lost[0].Name+" 等 "+lost.Count+" 项无法匹配，未改动文件。","重新核对",Refresh);
                return false;
            }
            if(!Confirm("有 "+lost.Count+" 项改动无法匹配",note+
                "\n\n继续仅放弃这些未应用的改动。取消可暂时保留原列表和计划。","继续刷新"))return false;
        }

        noticeAction=null;dismissed=false;
        // Remap snapshots by identity, never by the order returned by the filesystem.
        // Untouched switches follow the new disk state, including new downloads.
        var remapped=new List<bool[]>();
        int newCursor=-1;
        for(int step=0;step<history.Count;step++){
            var state=history[step];
            var mapped=new bool[links.Length];
            for(int i=0;i<links.Length;i++){
                int from=links[i];
                mapped[i]=from>=0&&state[from]!=old[from].Baseline?state[from]:fresh.All[i].Baseline;
            }
            if(remapped.Count==0||!remapped.Last().SequenceEqual(mapped))remapped.Add(mapped);
            if(step==cursor)newCursor=remapped.Count-1;
        }
        history.Clear();history.AddRange(remapped);cursor=newCursor;
        for(int i=0;i<links.Length;i++){
            int from=links[i];
            if(from>=0&&old[from].Dirty)fresh.All[i].On=old[from].On;
        }
        AdoptCatalog(fresh);
        var message=beforeWrite||UpdateCount>0||cat.Errors.Count>0?"":"已刷新  ·  "+All.Count+" 个模组"+
            (Dirty.Count==0?"":"  ·  保留 "+Dirty.Count+" 项改动");
        Visit(page,message);
        if(beforeWrite&&(changed.Count>0||newErrors)){
            ShowNotice("清单已变化，本次未写入或启动。请核对 "+(changed.FirstOrDefault()??"读取失败的文件")+" 后重试。",
                UpdateCount>0?"查看更新":"查看列表",()=>Navigate(UpdateCount>0?"updates":newErrors?"issue":"all"));
            return false;
        }
        return true;
    }
}
}
