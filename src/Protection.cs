using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
namespace Spire {
public partial class Manager {
    readonly bool readOnly;
    string candidate,blocked;
    readonly Dictionary<string,DateTime> recentProtection=new Dictionary<string,DateTime>(StringComparer.OrdinalIgnoreCase);
    DateTime readyAfter;
    bool guardWaiting;
    string GuardMode {get{return p.WorkshopGuard==1?"仅相同清单":p.WorkshopGuard==2?"含版本升级":"手动确认";}}
    string GuardLabel {get{return "工坊保护  ·  "+GuardMode;}}
    static bool IsUndo(Transactions tx,string file){
        if(!File.Exists(file))return false;
        try{return tx.Read(file).All(c=>c.Reversed);}catch(Exception){return false;}
    }
    bool CanUndoGuard {get{return File.Exists(tx.GuardLast)&&!IsUndo(tx,tx.GuardLast);}}
    void SetGuard(int mode){
        int old=p.WorkshopGuard;
        p.WorkshopGuard=mode;
        try{Save();}catch{p.WorkshopGuard=old;throw;}
        candidate=blocked=null;guardWaiting=false;noticeAction=null;dismissed=false;
        Interlocked.Increment(ref revision);
    }
    void GuardSettings(){
        const string identical="只自动恢复相同清单  ·  推荐",upgrades="同时保护可确认的版本升级",manual="手动确认所有更新";
        var options=new List<string>{identical,upgrades,manual};
        if(CanUndoGuard)options.Add("撤回上次自动保护");
        string answer=Pick(GuardLabel,options,
            "开启后，即使管理器在后台，也会将曾在这里明确停用、被工坊重新启用的模组恢复为停用。旧清单留作备份。\n\n"+
            "仅处理同一项目、路径和 ID 的成对清单。升级模式还要求版本升高且写入时间更晚。游戏运行、正在编辑或存在依赖风险时不自动写入。\n\n"+
            "可在「运行日志 → 操作记录」撤回最近一次保护，不占用手动操作的撤回记录。\n");
        if(answer==null)return;
        if(answer=="撤回上次自动保护"){UndoGuard();return;}
        SetGuard(answer==identical?1:answer==upgrades?2:0);
        Draw(GuardLabel);
    }
    // Even a byte-identical pair must have explicit prior intent. Never infer a
    // protected switch from a name, a guessed category, or the presence of .off.
    List<Mod> Protectable(){
        var result=new List<Mod>();
        if(readOnly||p.WorkshopGuard==0||cat.Errors.Count>0||Dirty.Count>0||
            File.Exists(tx.Pending)||All.Any(x=>x.Pair))return result;
        foreach(var m in All.Where(x=>x.Previous!=null&&!x.On)){
            bool enabled;
            if(!p.Applied.TryGetValue(m.Key,out enabled)||enabled)continue;
            if(All.Count(x=>Data.Same(x.Id,m.Id))!=1)continue;
            if(All.Any(x=>x.Original&&x.Needs.Any(n=>Data.Same(n.Id,m.Id))))continue;
            if(m.Hash!=m.Previous.Hash&&
                !(p.WorkshopGuard==2&&ModVersion.Compare(m.Version,m.Previous.Version)>0))continue;
            result.Add(m);
        }
        return result;
    }
    // Only called with a current, completely read catalog. Two independent scans
    // must agree after a quiet interval. A game exit starts that interval anew.
    void ProtectAfterScan(DateTime now,bool gameOpen){
        var items=Protectable();
        guardWaiting=items.Count>0&&gameOpen;
        if(items.Count==0||gameOpen){
            candidate=null;
            if(guardWaiting)probe=now.AddSeconds(5);
            RenderNotice();return;
        }
        string key=string.Join("\n",items.OrderBy(x=>x.Key).Select(m=>m.Key+"\0"+m.Hash+"\0"+m.Previous.Hash));
        if(key==blocked)return;
        // Prevent a rapid rewrite/rename loop with an external downloader.
        foreach(var m in items){
            DateTime last;
            if(recentProtection.TryGetValue(m.Key,out last)&&now-last<TimeSpan.FromMinutes(1)){
                candidate=null;blocked=key;
                ShowNotice("工坊在一分钟内再次写入 "+m.Name+"，本批改为手动确认。","查看更新",()=>Navigate("updates"));
                return;
            }
        }
        if(key!=candidate){
            candidate=key;probe=readyAfter=now.AddSeconds(3);RenderNotice();return;
        }
        if(now<readyAfter){probe=readyAfter;return;}
        candidate=null;
        try{
            var steps=items.SelectMany(Change.Plan).ToList();
            tx.Commit(steps,true);
            foreach(var m in items)recentProtection[m.Key]=now;
            tx.Log("工坊保护 · 已自动恢复 "+items.Count+" 项停用状态");
        }catch(Exception ex){
            blocked=key;
            tx.Log("工坊保护 · 自动处理暂停 · "+ex.GetType().Name);
            ShowNotice("工坊保护已暂停 · "+ex.Message,"检查状态",()=>{if(File.Exists(tx.Pending))Review();else Refresh();});
            return;
        }
        blocked=null;
        var fresh=Catalog.Load(p,useGameData);
        if(!Rescan(false,fresh))return;
        ShowNotice("工坊保护  ·  已恢复 "+items.Count+" 项停用状态"+(UpdateCount==0?"":"，另有 "+UpdateCount+" 项待核对")+"。","查看与撤回",()=>Navigate("operations"));
    }
    void UndoGuard(){
        if(File.Exists(tx.Pending)){Review();return;}
        if(Dirty.Count>0){ShowNotice("请先处理手动开关，再撤回自动保护。","查看待应用",()=>Navigate("dirty"));return;}
        if(!CanUndoGuard)return;
        var list=tx.Read(tx.GuardLast).AsEnumerable().Reverse().Select(c=>c.Reverse()).ToList();
        if(!Confirm("撤回上次自动保护？",
            "将恢复以下项目的两份清单，游戏将能再次加载它们。工坊保护会切回手动确认，避免立即重复处理。\n\n"+
            string.Join("\n",list.Select(x=>x.Name).Distinct()),"撤回并暂停保护"))return;
        Data.RequireClosed();
        SetGuard(0);
        tx.Commit(list,true);
        foreach(var step in list)recentProtection.Remove(step.To);
        tx.Log("工坊保护 · 已撤回自动保护，改为手动确认");
        Reload();Navigate("updates");
    }
}
}
