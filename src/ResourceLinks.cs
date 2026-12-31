using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;

namespace Spire {
public partial class Manager {
    // A scan belongs to one catalog and switch plan. Mod identity distinguishes
    // local and Workshop copies even when their names or IDs match.
    ResourceScan lastResourceScan;
    bool resourceResultsExpired;
    readonly Dictionary<Mod,List<ResourceScan.Overlap>> overlaps=new Dictionary<Mod,List<ResourceScan.Overlap>>();
    void ClearResourceResults(){
        if(lastResourceScan!=null)resourceResultsExpired=true;
        lastResourceScan=null;
        overlaps.Clear();
    }
    void ShowResourceResults(ResourceScan scan){
        ClearResourceResults();
        resourceResultsExpired=false;
        if(scan.Groups.Count==0&&scan.SkipReasons.Count==0)return;
        lastResourceScan=scan;
        foreach(var group in SortedOverlaps(scan)){
            foreach(var mod in group.Mods){
                List<ResourceScan.Overlap> groups;
                if(!overlaps.TryGetValue(mod,out groups))overlaps.Add(mod,groups=new List<ResourceScan.Overlap>());
                groups.Add(group);
            }
        }
    }
    static IEnumerable<ResourceScan.Overlap> SortedOverlaps(ResourceScan scan){
        return scan.Groups.OrderByDescending(g=>g.Different).ThenByDescending(g=>g.Unknown);
    }
    static string OtherMods(ResourceScan.Overlap group,Mod mod){
        var names=group.Mods.Where(m=>m!=mod).Take(2).Select(m=>m.Name);
        return string.Join("、",names)+(group.Mods.Count>3?" 等 "+(group.Mods.Count-1)+" 个模组":"");
    }
    void ResourceBadge(DockPanel sub,Mod mod){
        if(lastResourceScan==null)return;
        string reason,tone,text,tip;
        List<ResourceScan.Overlap> groups;
        if(lastResourceScan.SkipReasons.TryGetValue(mod,out reason)){
            text="未能检查";tone=Gold;tip=reason;
        }else if(overlaps.TryGetValue(mod,out groups)){
            var first=groups[0];
            text=first.Different>0?"可能覆盖":"路径重合";
            tone=first.Different>0?Warn:Gold;
            tip="与 "+OtherMods(first,mod)+" 有重合。选择模组查看详情。";
        }else return;
        DockIn(sub,new Border{Child=Label(text,tone,12,true),Background=Ink("#1C"+tone.Substring(1)),
            Padding=new Thickness(5,1,5,1),CornerRadius=new CornerRadius(4),Margin=new Thickness(0,0,8,0),ToolTip=tip},Dock.Left);
    }
    void ResourceDetails(Panel host,Mod mod){
        if(lastResourceScan==null)return;
        List<ResourceScan.Overlap> groups;
        string reason;
        var body=new StackPanel();
        string tone=Gold;
        if(lastResourceScan.SkipReasons.TryGetValue(mod,out reason)){
            body.Children.Add(Label("资源未能检查",tone,13,true));
            body.Children.Add(Wrap(reason.TrimEnd('。','.')+"。",Light,12));
            body.Children.Add(Wrap("确认安装完整后，按 F5 刷新并重新检查。",Muted,12));
        }else if(overlaps.TryGetValue(mod,out groups)){
            if(groups[0].Different>0)tone=Warn;
            body.Children.Add(Label("资源重合   ·   "+groups.Count+" 组",tone,13,true));
            foreach(var group in groups.Take(2)){
                bool different=group.Different>0;
                body.Children.Add(Wrap(different?group.Impact+"  ·  "+group.Different+" 处文件不同":
                    group.UnconfirmedImpact+"  ·  仅路径重合",different?Warn:Gold,12));
                var other=group.Mods.First(m=>m!=mod);
                var row=new DockPanel();
                DockIn(row,Icon("\uE76C",Muted,10),Dock.Right);
                if(group.Mods.Count>2)DockIn(row,Label("  等 "+(group.Mods.Count-1)+" 项 ",Muted,12),Dock.Right);
                row.Children.Add(Label(other.Name,Light,13,true));
                var link=ButtonOf(row,()=>{
                    if(!overlaps.ContainsKey(mod))return;
                    if(group.Mods.Count==2)FocusMod(other);
                    else ResourceWindow(lastResourceScan,mod).ShowDialog();
                },null);
                link.HorizontalContentAlignment=HorizontalAlignment.Stretch;
                link.Margin=new Thickness(0,0,0,4);link.Padding=new Thickness(7,6,7,6);
                link.ToolTip=group.Mods.Count>2?"查看相关模组  ·  "+OtherMods(group,mod):
                    "查看模组  ·  "+other.Name+"\n"+other.Id+"  ·  "+other.Source+" "+other.Workshop;
                body.Children.Add(link);
            }
            var more=ButtonOf(groups.Count>1?"查看全部 "+groups.Count+" 组和路径  ›":
                groups[0].Mods.Count>2?"查看本组模组和路径  ›":"查看重合路径  ›",()=>{
                if(overlaps.ContainsKey(mod))ResourceWindow(lastResourceScan,mod).ShowDialog();
            });
            more.HorizontalAlignment=HorizontalAlignment.Left;more.Padding=new Thickness(0,5,0,1);
            more.Foreground=Ink("#ABC9F5");body.Children.Add(more);
        }else return;
        host.Children.Add(new Border{Background=Ink("#151B23"),CornerRadius=new CornerRadius(7),
            BorderBrush=Ink(tone),BorderThickness=new Thickness(3,0,0,0),Padding=new Thickness(10,9,10,8),
            Margin=new Thickness(0,8,0,6),Child=body});
    }
}
}
