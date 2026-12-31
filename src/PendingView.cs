using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;

namespace Spire {
public partial class Manager {
    string statusPage;
    void OpenPlanStatus(){
        if(statusPage==null||File.Exists(tx.Pending))Review();
        else Navigate(statusPage);
    }
    void RenderPlanStatus(int total,int updates){
        bool recovery=File.Exists(tx.Pending);
        int problems=All.Count(m=>m.Issues.Count>0)+cat.Errors.Count+(cat.NativeDisabled?1:0);
        string message;
        statusPage=null;
        if(recovery)message="⚠   上次操作中断，点击恢复";
        else if(section=="dirty"&&total>shown.Count){
            message="列表外还有 "+(total-shown.Count)+" 项会一起应用   ›   显示全部";
            statusPage="dirty";
        }else if(notice!="")message=notice;
        else if(section=="updates"&&total>updates){
            message="仅整理工坊更新，另有 "+(total-updates)+" 项待应用";
            statusPage="dirty";
        }else if(section=="updates"&&updates>0)message="请核对开关，再点右侧按钮确认";
        else if(section=="dirty"&&total>0)message=problems>0?"⚠   "+problems+" 项提醒，点击查看":"已列出全部更改，确认后生效";
        else if(updates>0&&updates==total){
            message="工坊更新  ·  "+updates+" 项待整理，点击查看"+(problems>0?"    /    "+problems+" 项提醒":"");
            statusPage="updates";
        }else if(!gameReady)message="未找到游戏，先选择游戏目录";
        else if(problems>0)message="⚠   "+problems+" 项提醒，点击查看";
        else if(total>0){
            int outside=IsDashboard?0:total-shown.Count(m=>m.NeedsApply);
            message=total+" 项待应用"+(outside>0?"  ·  列表外 "+outside+" 项":"")+"   ›   查看更改";
            statusPage="dirty";
        }else if(All.Count==0)message="已找到游戏，等待安装或订阅模组";
        else message=section=="all"?"可直接启动，也可调整列表右侧的开关":"✓   已同步  ·  "+All.Count(m=>m.On)+" / "+All.Count+" 个模组已启用";
        Txt("StatusText").Text=message;
        Txt("StatusText").Foreground=Ink(recovery||problems>0?Warn:total>0?Gold:Green);
        Btn("Status").ToolTip=message+"\n"+(statusPage=="dirty"?"查看全部待应用项":statusPage=="updates"?"查看工坊更新":"查看诊断和待应用更改");
    }
    // The restored Workshop baseline can differ from the actual switch on disk.
    // Only compare the pending result to Original when explaining what will change.
    enum PendingAction { Enable, Disable, Archive }
    static PendingAction PlannedAction(Mod m){
        return m.On==m.Original?PendingAction.Archive:m.On?PendingAction.Enable:PendingAction.Disable;
    }
    static string PendingLabel(PendingAction action){
        return action==PendingAction.Archive?"仅归档":action==PendingAction.Enable?"待启用":"待停用";
    }
    static string PendingTone(PendingAction action){
        return action==PendingAction.Archive?Gold:action==PendingAction.Enable?Green:Warn;
    }
    static IEnumerable<IGrouping<PendingAction,Mod>> PendingGroups(IEnumerable<Mod> targets){
        return targets.GroupBy(PlannedAction).OrderBy(g=>g.Key);
    }
    static string PendingTitle(PendingAction action){
        return action==PendingAction.Archive?"仅归档旧清单":PendingLabel(action);
    }
    static string PendingSource(Mod m){
        return m.Workshop==""?"本地":(m.Previous==null?"工坊 ":"工坊更新 ")+m.Workshop;
    }
    static Border PendingBadge(Mod mod){
        var action=PlannedAction(mod);
        var color=PendingTone(action);
        return new Border{Background=Ink("#1C"+color.Substring(1)),CornerRadius=new CornerRadius(4),
            Child=Label(PendingLabel(action),color,12,true),Padding=new Thickness(5,1,5,1),
            Margin=new Thickness(0,0,8,0),ToolTip=mod.Previous!=null?UpdateNote(mod):"确认应用后生效"};
    }

    HashSet<Mod> OutsideList(IEnumerable<Mod> targets){
        return IsDashboard?new HashSet<Mod>():new HashSet<Mod>(targets.Except(shown));
    }
    string Preview(List<Mod> scope=null){
        var targets=scope??ToApply;
        var outside=OutsideList(targets);
        var lines=new List<string>();
        if(outside.Count>0)lines.Add("包含当前列表之外的 "+outside.Count+" 项");
        foreach(var group in PendingGroups(targets)){
            lines.Add(PendingTitle(group.Key)+"  ·  "+group.Count()+" 项");
            foreach(var mod in group)
                lines.Add((outside.Contains(mod)?"[列表外]  ":"  ")+mod.Name+"    "+PendingSource(mod));
        }
        return string.Join("\n",lines);
    }

    bool ConfirmChanges(string title,ApplyPlan plan,string report,string method,bool launch){
        var outside=OutsideList(plan.Pending);
        if(outside.Count>0)title+="    ·    含列表外 "+outside.Count+" 项";
        var panel=new StackPanel{Margin=new Thickness(0,0,6,0)};
        if(report!=""){
            panel.Children.Add(Label("请先核对",Warn,14,true));
            panel.Children.Add(Wrap(report,Light));
        }
        if(plan.Held.Count>0)
            panel.Children.Add(Wrap("本次只整理工坊更新。另有 "+plan.Held.Count+" 项手动更改保留在「待应用」。",Gold));
        foreach(var group in PendingGroups(plan.Pending)){
            string color=PendingTone(group.Key);
            var header=Label(PendingTitle(group.Key)+"   ·   "+group.Count()+" 项",color,14,true);
            panel.Children.Add(new Border{Child=header,Padding=new Thickness(10,7,10,7),CornerRadius=new CornerRadius(6),
                Background=Ink("#18"+color.Substring(1)),Margin=new Thickness(0,6,0,1)});
            foreach(var mod in group.OrderByDescending(outside.Contains)){
                var line=new TextBlock{TextWrapping=TextWrapping.Wrap,LineHeight=21,Margin=new Thickness(10,4,6,4)};
                if(outside.Contains(mod))line.Inlines.Add(new Run("列表外   "){Foreground=Ink(Gold)});
                line.Inlines.Add(new Run(mod.Name){Foreground=Ink(Light)});
                line.Inlines.Add(new Run("     "+PendingSource(mod)){Foreground=Ink(Muted),FontSize=12});
                line.ToolTip=mod.Id+"  ·  "+mod.Version;
                panel.Children.Add(line);
            }
        }
        if(plan.Pending.Any(m=>m.Previous!=null)){
            panel.Children.Add(Wrap("保留工坊新清单，备份旧 .off 文件。仅归档的项目保持当前开关。",Muted,12));
        }
        panel.Children.Add(Wrap(method+"可用「撤回上次」恢复。",Muted,12));
        if(plan.Held.Count>0){
            Divider(panel);
            panel.Children.Add(Label("本次不应用   ·   "+plan.Held.Count+" 项",Muted,14,true));
            panel.Children.Add(Wrap(string.Join("\n",plan.Held.Select(m=>m.Name+"  ·  保持"+(m.Original?"启用":"停用"))),Muted,12));
        }
        return Dialog(title,null,null,launch?"确认应用并启动":"确认应用",content:panel)!=null;
    }
}
}
