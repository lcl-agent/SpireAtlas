using System;
using System.Linq;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Collections.Generic;
namespace Spire {
public partial class Manager {
    bool InLogs {get{return section=="logs"||section=="operations";}}
    void LogCard(Panel host,string title,string note,string tone,Action act=null){
        var stack=new StackPanel();
        stack.Children.Add(Wrap(title,tone,14));
        if(note!="")stack.Children.Add(Wrap(note,Muted,12));
        FrameworkElement entry=stack;
        if(act!=null){
            var dock=new DockPanel();DockIn(dock,Icon("\uE76C",tone,12),Dock.Right,3);dock.Children.Add(stack);
            var b=ButtonOf(dock,act);b.Padding=new Thickness(0);b.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            entry=b;
        }
        host.Children.Add(new Border{Background=Ink("#1D232D"),CornerRadius=new CornerRadius(9),Child=entry,
            Padding=new Thickness(14,7,12,7),Margin=new Thickness(0,0,6,7)});
    }
    void LogPage(){
        Txt("Title").Text="运行日志";
        var top=Stack("StudioTop");var body=Stack("Looks");var side=Stack("Details");
        top.Children.Clear();body.Children.Clear();side.Children.Clear();
        var tabs=new DockPanel{Margin=new Thickness(0,0,6,12)};
        var refresh=ButtonOf("重读日志",()=>{Details();ScrollLogTop();},null);refresh.ToolTip="只重新读取日志，不修改模组或开关";
        DockIn(tabs,refresh,Dock.Right);
        var strip=new StackPanel{Orientation=Orientation.Horizontal};
        foreach(string key in new[]{"logs","operations"}){
            bool active=section==key;
            var b=ButtonOf(Label(key=="logs"?"游戏日志":"操作记录",active?Gold:Muted,13,active),()=>Navigate(key),active?"NavCurrent":"NavEntry");
            b.Padding=new Thickness(13,7,13,7);b.Margin=new Thickness(0,0,4,0);strip.Children.Add(b);
        }
        tabs.Children.Add(strip);top.Children.Add(tabs);
        if(section=="operations"){ActivityPage(body,side);return;}
        session=Session.Read(LogFile);
        side.Children.Add(Label("上次启动",Gold,17,true));
        side.Children.Add(Wrap(session.Time==""?"没有可用记录":session.Time+"  ·  日志写入时间",Muted,12));
        Divider(side);
        var providers=SkinIntegration.Providers(session,All);
        if(providers!=null){
            side.Children.Add(Label("游戏报告加载 "+session.Total+" 项",Light,14,true));
            side.Children.Add(Wrap("常规初始化 "+session.Ids.Count+" 项  ·  换肤候选 "+providers.Count+" 项",Muted,12));
        }else side.Children.Add(Label(session.Complete?session.Total+" 个模组已初始化":"加载列表不完整",session.Complete?Green:Warn,14,true));
        if(session.MenuMs>0)side.Children.Add(Wrap("首次进入主菜单  "+(session.MenuMs/1000.0).ToString("0.0")+" 秒",Light,13));
        if(session.Quit)side.Children.Add(Wrap("已记录退出请求",Muted,12));
        if(session.Truncated)side.Children.Add(Wrap("日志过大，仅读取开头 8 MiB 并跳过超长行。",Warn,12));
        Divider(side);
        if(UpdateCount>0)ActionButton(side,"核对工坊更新  ·  "+UpdateCount,()=>Navigate("updates"));
        ActionButton(side,GuardLabel,GuardSettings);
        ActionButton(side,"检查资源覆盖",ScanResources);
        ActionButton(side,"本次以原版启动",Vanilla);
        if(session.Complete)ActionButton(side,"对比上次加载列表",CompareSession);
        if(File.Exists(LogFile))ActionButton(side,"打开游戏原始日志",()=>Open(LogFile));
        Divider(side);
        bool managed=SkinIntegration.Logged(session,All);
        if(providers!=null)side.Children.Add(Wrap("候选按名称核对，无法确定初始化顺序。本次仅供查看，不提供一键还原。",Muted,12));
        else side.Children.Add(Wrap(managed?"上次记录了 Skin Changer 初始化。列表只表示初始化记录，不代表游戏里的皮肤选择。候选可能按需加载。":"左侧按模组 ID 对照上次加载和当前计划。差异也可能来自主动换装。模组开关在下次启动后生效。",Muted,12));
        if(session.Failed.Count>0||session.Disabled.Count>0||session.MenuMs==0&&session.Problem==""){
            body.Children.Add(Wrap("启动诊断",Light,14));
            foreach(var id in session.Failed.Take(12)){
                var candidates=All.Where(x=>Data.Same(x.Id,id)).ToList();
                var suspect=candidates.Count==1?candidates[0]:null;
                var reason=suspect==null?"找不到唯一对应项，请核对模组来源和版本。":
                    suspect.Issues.Count==0?"先核对模组版本，再尝试单独停用它进行对照。":string.Join(" · ",suspect.Issues);
                LogCard(body,"加载报错  ·  "+(suspect==null?id:suspect.Name),reason,Warn,suspect==null?null:(Action)(()=>FocusMod(suspect)));
            }
            var skipped=All.Where(m=>session.Disabled.Contains(m.Id)&&m.On).ToList();
            foreach(var skippedMod in skipped.Take(8))LogCard(body,"上次被游戏跳过  ·  "+skippedMod.Name,
                "游戏日志明确记录为停用。核对当前开关，应用后重新启动。",Gold,()=>FocusMod(skippedMod));
            if(session.Disabled.Count>0&&skipped.Count==0)LogCard(body,"上次按设置跳过 "+session.Disabled.Count+" 项","这些 ID 在当前计划中均未启用。",Muted);
            if(session.MenuMs==0&&session.Problem=="")LogCard(body,"尚未读到进入主菜单的记录",
                "游戏可能仍在启动。若启动中断，先用原版启动对照，再从「分享与快照」恢复之前的开关。",Gold);
        }
        if(session.Problem!=""){LogCard(body,session.Problem,"游戏启动后，点右上角「重读日志」。",Muted);return;}
        var plan=new HashSet<string>(All.Where(m=>m.On).Select(m=>m.Id),StringComparer.OrdinalIgnoreCase);
        if(session.Complete){
            var diff=session.Ids.Except(plan,StringComparer.OrdinalIgnoreCase).Concat(plan.Except(session.Ids,StringComparer.OrdinalIgnoreCase)).ToList();
            body.Children.Add(Wrap("开关差异   "+diff.Count+"   ·   上次加载 "+session.Total+"   /   计划启用 "+plan.Count,Light,14));
            if(diff.Count==0)LogCard(body,"加载列表与计划一致","按模组 ID 对比，未比较文件版本。",Green);
            foreach(string id in diff.Take(50)){
                var matches=All.Where(x=>Data.Same(x.Id,id)).ToList();
                var mod=matches.Count==1?matches[0]:null;
                string why=mod==null?(matches.Count==0?"当前未安装":"存在多个来源，请核对"):(mod.On?"计划启用，上次未加载":"上次已加载，计划停用");
                if(mod!=null&&KeepUnlistedSkin(mod,session))why="上次未列出，可能由切换器按需加载，请在游戏里核对";
                if(mod!=null&&mod.Previous!=null)why+="  ·  工坊更新 "+mod.Previous.Version+" → "+mod.Version;
                Action action=null;if(mod!=null)action=()=>{if(mod.Previous!=null)Navigate("updates");else FocusMod(mod);};
                LogCard(body,mod==null?id:mod.Name,why,Gold,action);
            }
            if(diff.Count>50)body.Children.Add(Wrap("仅显示前 50 项，完整差异请点「对比上次加载列表」。"));
            foreach(string hero in Heroes){
                var sets=Outfits(hero).Where(g=>g.Any(x=>IsBody(x)&&session.Ids.Contains(x.Id))).ToList();
                bool candidates=managed&&sets.SelectMany(x=>x).Where(IsBody).All(SkinIntegration.Eligible);
                if(sets.Count>1)LogCard(body,hero+(candidates?"  ·  上次记录了多套候选":"  ·  上次加载了多套外观主体"),
                    string.Join("  /  ",sets.Select(OutfitName))+(candidates?"。实际选择请在游戏内核对。":"。点此核对当前搭配。"),candidates?Muted:Warn,()=>OutfitMenu(hero));
            }
        }else if(providers!=null){
            LogCard(body,"Skin Changer  ·  "+providers.Count+" 项换肤候选",
                "切换器单独记录了这些候选。实际使用的皮肤请在游戏中查看。",Light);
            foreach(var mod in providers.OrderBy(x=>x.Name))
                LogCard(body,mod.Name,mod.On?"当前计划启用":"当前计划停用",Muted,()=>FocusMod(mod));
        }else LogCard(body,"暂不推断缺失模组","初始化记录与加载总数未能唯一对应。请等游戏进入主菜单后再读。",Muted);
        foreach(var request in session.WorkshopRequests.Take(8)){
            string key=request.Key;
            var members=All.Where(m=>m.Workshop==key).ToList();
            string name=members.Select(m=>m.Bundle).Distinct().Count()==1?members[0].Bundle:"";
            string title=(name==""?"工坊项目 "+key:name)+"  ·  收到更新请求";
            string source=request.Value.EndsWith("-RitsuLib")?"RitsuLib":request.Value;
            Action open=members.Count==0?null:(Action)(()=>OpenItem(members[0]));
            LogCard(body,title,source+" 请求 Steam 更新项目 "+key+"。请求记录不能证明版本已变化。",Muted,open);
        }
        body.Children.Add(Wrap("游戏提示",Light,14));
        var reported=session.InvalidFiles.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var bad=reported.Where(x=>!cat.DataFiles.Contains(x)).ToList();
        var dataFiles=reported.Where(cat.DataFiles.Contains).ToList();
        if(dataFiles.Count>0)LogCard(body,"可能是模组数据文件  ·  "+dataFiles.Count+" 项",
            string.Join("\n",dataFiles.Take(6))+"\n本机文件含 version，但没有模组 ID、名称或加载标记。游戏曾尝试按清单读取，单凭此记录无法判定模组加载失败。",Muted);
        if(bad.Count>0){
            var reason=dataFiles.Count==0&&session.VersionErrors>0?"其中 "+session.VersionErrors+" 次涉及 version 字段。":"";
            LogCard(body,"清单读取异常  ·  "+bad.Count+" 个文件",string.Join("\n",bad.Take(6))+
                (bad.Count>6?"\n其余文件见原始日志。":"")+"\n"+reason+"数据文件也可能被扫描，需结合实际加载结果判断。",Warn);
        }
        if(session.SkippedOptimizations>0)LogCard(body,"部分性能优化已跳过","日志记录了战斗容量优化未生效。",Muted);
        if(session.InvalidTasks>0)LogCard(body,"Invalid Task ID  ·  "+session.InvalidTasks+" 次","日志没有指明具体模组。",Muted);
        if(session.ShutdownMessages>0)LogCard(body,"退出时的资源提示  ·  "+session.ShutdownMessages+" 条","已合并同类引擎消息。单凭这些记录无法判断崩溃原因。",Muted);
        if(session.OtherErrors>0)LogCard(body,"其他错误  ·  "+session.OtherErrors+" 条","详见游戏原始日志。",Warn);
        if(reported.Count+session.SkippedOptimizations+session.InvalidTasks+session.ShutdownMessages+session.OtherErrors==0)
            body.Children.Add(Wrap("未匹配到已识别的错误。",Muted,12));
    }
    void ScrollLogTop(){Find<ScrollViewer>("StudioScroll").ScrollToTop();}
    void ActivityPage(Panel body,Panel side){
        string file=Path.Combine(home,"operations.log"),problem;
        var events=Operation.Read(file,out problem);
        side.Children.Add(Label("文件操作",Gold,17,true));
        side.Children.Add(Wrap("最近 "+events.Count+" 条记录，按时间倒序。同一次整理可包含归档、启停等多条记录。",Muted,12));
        Divider(side);
        side.Children.Add(Wrap("这里只显示已记录的文件操作及中断提示。尚未应用的开关可在「待应用」中查看。",Muted,12));
        ActionButton(side,GuardLabel,GuardSettings);
        if(CanUndoGuard)ActionButton(side,"撤回上次自动保护",UndoGuard);
        if(File.Exists(file))ActionButton(side,"打开操作原始日志",()=>Open(file));
        if(ToApply.Count>0)ActionButton(side,"查看待应用  ·  "+ToApply.Count,()=>Navigate("dirty"));
        if(events.Count==0)body.Children.Add(Wrap(problem!=""?problem:"暂无可识别的文件操作。"));
        foreach(var item in events){
            var line=new DockPanel{Margin=new Thickness(0,2,6,2)};
            var time=Label(item.Time,Muted,12);time.Width=110;DockIn(line,time,Dock.Left);
            string tone=item.Action=="启用"?Green:item.Action=="中断"?Warn:item.Action=="停用"?Muted:Gold;
            var tag=Label(item.Action,tone,12,true);tag.Width=43;DockIn(line,tag,Dock.Left);
            var text=Label(item.Subject,Light,13);text.ToolTip=item.Subject;line.Children.Add(text);
            body.Children.Add(new Border{Background=Ink("#1D232D"),CornerRadius=new CornerRadius(6),Child=line,
                Padding=new Thickness(12,8,8,8),Margin=new Thickness(0,0,6,4)});
        }
    }
}
}
