using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace Spire {
public partial class Manager {
    static string ScanHeadline(ResourceScan scan){
        int different=scan.Groups.Count(g=>g.Different>0);
        if(different>0)return different+" 组模组可能互相覆盖";
        if(scan.Groups.Count>0)return scan.Groups.Count+" 组资源路径重合，效果待确认";
        if(scan.Skipped.Count>0)return "检查未完成，已有结果中未发现重叠";
        return scan.Packs==0?"没有可检查的资源包":"未发现可能互相覆盖的资源";
    }
    static string ScanAdvice(ResourceScan scan){
        if(scan.Groups.Any(g=>g.Different>0))
            return "先看标有「文件不同」的组合。若游戏里显示异常，点模组名查看详情，每次只停用一个再对比。";
        if(scan.Groups.Count>0)return "这些模组引用了同一路径，暂时无法确认内容是否不同。游戏显示正常时可以保留现状。";
        if(scan.Skipped.Count>0)return "查看未检查的项目，确认安装完整后按 F5 刷新，再重新检查。";
        if(scan.Packs==0)return scan.WithoutPack==0?"当前没有计划启用的模组。":"计划启用的模组没有可比对的资源包。代码模组的兼容性请查看运行日志。";
        return "目前无需调整开关。若外观仍不符合预期，请核对游戏内选择和运行日志。";
    }
    Window ResourceWindow(ResourceScan scan,Mod focus=null){
        var sorted=focus==null?SortedOverlaps(scan).ToList():overlaps[focus];
        var height=Math.Min(680,win.ActualHeight*.92);
        var dialog=new Window{Owner=win,Title="资源覆盖检查",FontFamily=win.FontFamily,FontSize=13,
            WindowStartupLocation=WindowStartupLocation.CenterOwner,ShowInTaskbar=false,
            Width=Math.Min(760,win.ActualWidth*.91),Height=Math.Min(height,sorted.Count==0?(scan.Skipped.Count>0?306:268):sorted.Count==1?450:680),
            MinWidth=540,MinHeight=260,Background=Ink("#141920"),Foreground=Ink(Light)};
        foreach(object k in win.Resources.Keys)dialog.Resources[k]=win.Resources[k];
        var root=new DockPanel{Background=dialog.Background,Margin=new Thickness(22,18,18,16)};
        dialog.Content=root;
        var actions=new DockPanel{Margin=new Thickness(0,12,0,0)};
        DockIn(root,actions,Dock.Bottom);
        var close=ButtonOf("关闭",dialog.Close,null);
        dialog.PreviewKeyDown+=(s,e)=>{if(e.Key==System.Windows.Input.Key.Escape){e.Handled=true;dialog.Close();}};
        DockIn(actions,close,Dock.Right);
        var list=new StackPanel{Margin=new Thickness(0,0,6,0)};
        var scroll=new ScrollViewer{Content=list,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        root.Children.Add(scroll);
        int page=0;
        const int size=12;
        Action render=null;
        Action technical=null;
        var more=ButtonOf("检查详情",()=>{
            if(focus==null)technical();
            else {focus=null;sorted=SortedOverlaps(scan).ToList();page=0;render();}
        });more.Foreground=Ink(Gold);
        DockIn(actions,more,Dock.Left);
        Action<string,IList<string>,string> details=(title,lines,hint)=>{
            more.Visibility=Visibility.Collapsed;
            double offset=scroll.VerticalOffset;
            var startHeight=dialog.Height;
            var startTop=dialog.Top;
            if(dialog.IsVisible&&dialog.WindowState==WindowState.Normal&&dialog.Height<height){
                dialog.Top=Math.Max(win.Top,dialog.Top-(height-dialog.Height)/2);
                dialog.Height=height;
            }
            int index=0;
            Action show=null;
            show=()=>{
                list.Children.Clear();scroll.ScrollToTop();
                var back=ButtonOf("‹  返回检查结果",()=>{
                    if(dialog.WindowState==WindowState.Normal&&!double.IsNaN(startTop)){dialog.Height=startHeight;dialog.Top=startTop;}
                    render();scroll.ScrollToVerticalOffset(offset);
                });
                back.HorizontalAlignment=HorizontalAlignment.Left;list.Children.Add(back);
                list.Children.Add(Wrap(title,Light,16));list.Children.Add(Wrap(hint,Muted,12));
                PageButtons(list,index,lines.Count,40,n=>{index=n;show();});
                var text=new TextBox{Text=string.Join("\r\n\r\n",lines.Skip(index*40).Take(40)),
                    Foreground=Ink("#D4DEEC"),Background=Ink("#1D242E"),BorderThickness=new Thickness(0),
                    IsReadOnly=true,TextWrapping=TextWrapping.Wrap,Padding=new Thickness(12),Margin=new Thickness(0,8,0,0)};
                list.Children.Add(text);
            };
            show();
        };
        technical=()=>{
            var lines=new List<string>{scan.Summary()};
            if(scan.Skipped.Count!=0){lines.Add("未能检查  ·  "+scan.Skipped.Count+" 项");lines.AddRange(scan.Skipped);}
            if(scan.Metadata.Count!=0){lines.Add("引擎元数据  ·  "+scan.Metadata.Count+" 条，未计入潜在覆盖");lines.AddRange(scan.Metadata);}
            details("检查详情",lines,"仅核对计划启用的 PCK 索引。摘要一致仅代表对应索引记录一致，导入与重定向按逻辑路径归并。各组的具体路径见「查看路径」。");
        };
        actions.Children.Add(Wrap("无法判断代码冲突或最终生效顺序。",Muted,12));
        Action<ResourceScan.Overlap> showPaths=group=>details(
            string.Join("  /  ",group.Mods.Select(m=>m.Name)),group.Paths,
            "摘要不同 "+group.Different+" 条  ·  待核对 "+group.Unknown+" 条。导入路径重合或摘要不足时，无法推断实际内容。");
        render=()=>{
            more.Content=focus==null?"检查详情":"全部检查结果";
            more.Visibility=Visibility.Visible;
            list.Children.Clear();scroll.ScrollToTop();
            bool different=sorted.Any(g=>g.Different>0);
            string tone=different?Warn:sorted.Count>0||scan.Skipped.Count>0?Gold:scan.Packs>0?Green:Light;
            var top=new StackPanel();
            if(focus==null){
                top.Children.Add(Label(ScanHeadline(scan),tone,19,true));
                top.Children.Add(Wrap("按当前启用计划检查了 "+scan.Packs+" 个资源包"+
                    (scan.WithoutPack>0?"  ·  "+scan.WithoutPack+" 项无资源包":"")+
                    (different&&sorted.Count(g=>g.Different==0)>0?"  ·  另有 "+sorted.Count(g=>g.Different==0)+" 组待确认":""),Muted,12));
                top.Children.Add(Wrap(ScanAdvice(scan),Light));
            }else{
                top.Children.Add(Wrap(focus.Name,Light,17));
                top.Children.Add(Label("相关重合 "+sorted.Count+" 组   ·   文件不同 "+sorted.Count(g=>g.Different>0)+" 组",tone,13,true));
            }
            if(focus==null&&scan.Skipped.Count>0){
                var skipped=ButtonOf(scan.Skipped.Count+" 项未能检查，查看原因  ›",technical);
                skipped.Foreground=Ink(Gold);skipped.HorizontalAlignment=HorizontalAlignment.Left;top.Children.Add(skipped);
            }
            list.Children.Add(new Border{Background=Ink("#202733"),CornerRadius=new CornerRadius(10),Padding=new Thickness(17,14,17,10),
                BorderBrush=Ink(tone),BorderThickness=new Thickness(3,0,0,0),Child=top,Margin=new Thickness(0,0,0,12)});
            PageButtons(list,page,sorted.Count,size,n=>{page=n;render();});
            foreach(var group in sorted.Skip(page*size).Take(size)){
                var block=new StackPanel();
                var header=new DockPanel();
                var paths=ButtonOf("查看路径  ·  "+group.Paths.Count,()=>showPaths(group));
                paths.Foreground=Ink("#ABC9F5");paths.FontSize=12;DockIn(header,paths,Dock.Right);
                var status=Label(group.Different>0?"文件不同":"仅路径重合",group.Different>0?Warn:Gold,12,true);
                DockIn(header,status,Dock.Left);
                var kind=Label(group.Different>0?group.Impact:group.UnconfirmedImpact,Light,15,true);
                kind.Margin=new Thickness(12,0,0,0);kind.ToolTip=kind.Text;header.Children.Add(kind);
                block.Children.Add(header);
                foreach(var mod in group.Mods){
                    var row=new DockPanel();
                    DockIn(row,Icon("\uE76C",Muted,11),Dock.Right,6);
                    DockIn(row,Label(mod.Workshop==""?"本地":"工坊 "+mod.Workshop,Muted,12),Dock.Right,6);
                    row.Children.Add(Wrap(mod.Name,Light,14));
                    var link=ButtonOf(row,()=>{dialog.Close();if(All.Contains(mod))FocusMod(mod);},null);
                    link.ToolTip="在模组库查看  ·  "+mod.Id;link.HorizontalContentAlignment=HorizontalAlignment.Stretch;
                    link.Padding=new Thickness(12,4,6,4);link.Margin=new Thickness(0,3,0,0);
                    block.Children.Add(link);
                }
                var note=group.Different>0?group.Different+" 条路径的文件不同。"+(group.Unknown>0?"另有 "+group.Unknown+" 条仅路径重合，涉及"+group.UnconfirmedImpact+"，内容待确认。":""):
                    "仅发现路径重合，暂时无需停用。";
                if(CandidateMode&&group.Mods.Count(m=>IsBody(m)&&SkinIntegration.Eligible(m))>1)
                    note+="  这里含多个换肤候选，请先在游戏里核对实际选择。";
                block.Children.Add(Wrap(note,Muted,12));
                list.Children.Add(new Border{Background=Ink("#1C222C"),CornerRadius=new CornerRadius(9),
                    Padding=new Thickness(15,7,15,6),Margin=new Thickness(0,0,0,10),Child=block});
            }
        };
        render();
        if(focus!=null&&sorted.Count==1&&sorted[0].Mods.Count==2)showPaths(sorted[0]);
        return dialog;
    }
    void PageButtons(Panel host,int page,int count,int size,Action<int> change){
        if(count<=size)return;
        var strip=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center,
            Margin=new Thickness(0,0,0,8)};
        var prev=ButtonOf("‹  上一页",()=>change(page-1));prev.IsEnabled=page>0;
        var next=ButtonOf("下一页  ›",()=>change(page+1));next.IsEnabled=(page+1)*size<count;
        strip.Children.Add(prev);strip.Children.Add(Label("   "+(page+1)+" / "+((count+size-1)/size)+"   ",Muted));strip.Children.Add(next);
        host.Children.Add(strip);
    }
}
}
