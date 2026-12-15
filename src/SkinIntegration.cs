using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;

namespace Spire {
// File-level integration only. Skin Changer owns runtime choices and its own settings.
internal static class SkinIntegration {
    internal const string Item="3787302680",Id="Gurio.SkinChanger";
    internal const string Workshop="https://steamcommunity.com/sharedfiles/filedetails/?id="+Item;
    internal static bool Primary(Mod m){
        return m!=null&&(Data.Same(m.Id,Id)||m.Workshop==Item&&
            (Data.Same(m.Id,"SkinChanger")||Data.Same(m.Id,"STS2SkinChanger")));
    }
    internal static bool Selector(Mod m){
        return Primary(m)||Data.Same(m.Id,"SkinChanger")||Data.Same(m.Id,"STS2SkinChanger")||Data.Same(m.Id,"Sts2SkinManager");
    }
    internal static bool Eligible(Mod m){
        return !Selector(m)&&!m.Pair&&!m.Gameplay;
    }
    internal static bool Logged(Session log,IEnumerable<Mod> catalog){
        if(log.Ids.Contains(Id)&&!log.Failed.Contains(Id)&&!log.Disabled.Contains(Id))return true;
        return catalog.Any(m=>Primary(m)&&log.Ids.Contains(m.Id)&&!log.Failed.Contains(m.Id)&&!log.Disabled.Contains(m.Id));
    }
    internal static string ProviderName(string line){
        const string prefix="[INFO] [SkinChanger] 已隔离皮肤提供者 ";
        if(!line.StartsWith(prefix,StringComparison.Ordinal))return null;
        int end=line.IndexOf("：视觉组=",prefix.Length,StringComparison.Ordinal);
        if(end<=prefix.Length||end-prefix.Length>256)return null;
        return line.Substring(prefix.Length,end-prefix.Length);
    }
    // Account for a gap only when the switcher identified every missing entry
    // unambiguously. These matches are for display, never for restoring a plan.
    internal static List<Mod> Providers(Session log,List<Mod> catalog){
        if(log.SkinProviders.Count==0||log.Problem!=""||log.Duplicate||log.Truncated||
           log.Total-log.Ids.Count!=log.SkinProviders.Count||!Logged(log,catalog))return null;
        var byName=catalog.ToLookup(x=>x.Name,StringComparer.Ordinal);
        var byId=catalog.ToLookup(x=>x.Id,StringComparer.OrdinalIgnoreCase);
        var result=new List<Mod>();
        foreach(string name in log.SkinProviders){
            var matches=byName[name];
            if(matches.Count()!=1)return null;
            var mod=matches.First();
            if(!Eligible(mod)||byId[mod.Id].Count()!=1||log.Ids.Contains(mod.Id)||
               log.Disabled.Contains(mod.Id)||log.Failed.Contains(mod.Id))return null;
            result.Add(mod);
        }
        return result;
    }
    internal static string LastRun(Mod m,Session session){
        if(session.Failed.Contains(m.Id))return "上次日志记录了切换器加载错误";
        if(session.Disabled.Contains(m.Id))return "上次启动时，游戏跳过了切换器";
        if(session.Ids.Contains(m.Id))return "上次日志记录了切换器初始化";
        return session.Complete?"上次加载列表里没有切换器":"尚无完整的启动记录";
    }
    internal static string Warning(IEnumerable<Mod> active){
        var list=active.Where(Selector).ToList();
        if(list.Count<2||!list.Any(Primary))return "";
        return "同时启用了多个换肤工具，请只保留一个 · "+string.Join("、",list.Select(m=>m.Name));
    }
}
public partial class Manager {
    bool CandidateMode {get{return All.Any(m=>m.On&&SkinIntegration.Primary(m));}}
    bool CandidateGroup(List<Mod> group){
        return CandidateMode&&group!=null&&group.Any(m=>IsBody(m)&&SkinIntegration.Eligible(m));
    }
    bool SkinOrderTarget(Mod m){
        return SkinIntegration.Eligible(m)&&(IsBody(m)||Purpose(m)=="卡牌插画");
    }
    bool KeepUnlistedSkin(Mod m,Session log){
        return m.On&&SkinOrderTarget(m)&&!log.Ids.Contains(m.Id)&&!log.Disabled.Contains(m.Id)
            &&SkinIntegration.Logged(log,All);
    }
    string SkinPlanNote(IDictionary<Mod,bool> plan){
        if(!CandidateMode&&!plan.Any(e=>SkinIntegration.Primary(e.Key)&&e.Value))return "";
        int removed=plan.Count(e=>!e.Value&&e.Key.On&&SkinOrderTarget(e.Key));
        bool off=plan.Any(e=>!e.Value&&e.Key.On&&SkinIntegration.Primary(e.Key));
        if(!off&&removed==0)return "";
        return "\n\n换肤提示 · "+(off?"会停用 Skin Changer。":"")+
            (removed==0?"":"会从启用列表移除 "+removed+" 项外观或卡图。")+"游戏内的选择不会随此计划更改。";
    }
    void SkinPanel(Panel box){
        var found=All.Where(SkinIntegration.Primary).ToList();
        var active=found.Where(m=>m.On).ToList();
        var current=active.FirstOrDefault()??found.FirstOrDefault();
        var panel=new StackPanel();
        var head=new DockPanel();
        string state=current==null?"未安装":active.Count>1||current.Pair?"需核对":current.Dirty?
            (current.On?"待启用":"待停用"):current.On?"已启用":"已停用";
        DockIn(head,Label(state,current!=null&&current.On&&!current.Dirty&&!current.Pair&&active.Count==1?Green:Muted,12),Dock.Right);
        head.Children.Add(Label("Skin Changer",Light,14,true));panel.Children.Add(head);
        if(current==null){
            panel.Children.Add(Wrap("想在游戏里换肤？订阅后等 Steam 下载完成，再按 F5。",Muted,12));
            ActionButton(panel,"查看切换器工坊页",()=>Open(SkinIntegration.Workshop));
        }else{
            var warn=SkinIntegration.Warning(All.Where(m=>m.On));
            string note=found.Count>1?"发现 "+found.Count+" 份切换器，请核对来源。":current.Source+"  ·  "+current.Version;
            panel.Children.Add(Wrap(note,Muted,12));
            if(warn!="")panel.Children.Add(Wrap(warn,Warn,12));
            if(cat.NativeDisabled)panel.Children.Add(Wrap("游戏的模组总开关已关闭。",Warn,12));
            panel.Children.Add(Wrap(SkinIntegration.LastRun(current,session),session.Failed.Contains(current.Id)?Warn:Muted,12));
            if(current.On)panel.Children.Add(Wrap("在这里管理候选，进游戏选角或打开图鉴换肤。",Light,12));
            if(found.Count==1&&!current.On&&!current.Pair&&!All.Any(m=>m.On&&IsSkinTool(m)))
                ActionButton(panel,"加入启用计划",()=>SetMods(new[]{current},true));
            else ActionButton(panel,"查看切换器",()=>FocusMod(current));
            if(current.On)ActionButton(panel,"核对加载顺序",ShowOrder);
        }
        box.Children.Add(new Border{Background=Ink("#151D26"),CornerRadius=new CornerRadius(8),Padding=new Thickness(12),Child=panel,Margin=new Thickness(0,1,0,12)});
    }
    void ChangeCandidate(List<Mod> group){
        var body=group.Single(IsBody);
        // A whole set can contain a fix or an independent component. Only change the chosen body.
        SetMods(new[]{body},!body.On);
    }
}
}
