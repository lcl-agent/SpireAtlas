using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Shell;
using System.Collections.Generic;
using System.Text;
using Microsoft.Win32;
namespace Spire {
public partial class Manager {
    string Dialog(string title,string body,IEnumerable<string> choices,string accept,TextBox field=null) {
        var d=new Window{Owner=win,Title=title,WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,WindowStartupLocation=WindowStartupLocation.CenterOwner,
            Width=490,SizeToContent=SizeToContent.Height,ShowInTaskbar=false,Background=Ink("#1C222C"),Foreground=Ink(Light),FontFamily=win.FontFamily,FontSize=13};
        WindowChrome.SetWindowChrome(d,new WindowChrome{CaptionHeight=42,GlassFrameThickness=new Thickness(0),ResizeBorderThickness=new Thickness(0)});
        foreach(object key in win.Resources.Keys)d.Resources[key]=win.Resources[key];
        var root=new StackPanel();d.Content=new Border{Background=Ink("#1C222C"),Child=root,BorderBrush=Ink("#49505A"),BorderThickness=new Thickness(1),Padding=new Thickness(24)};
        var heading=Label(title,Gold,18,true);heading.Margin=new Thickness(0,0,0,12);root.Children.Add(heading);
        var items=new StackPanel();
        var sc=new ScrollViewer{Content=items,MaxHeight=Math.Max(180,Math.Min(win.ActualHeight,SystemParameters.WorkArea.Height)-245),VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
        root.Children.Add(sc);
        if(!string.IsNullOrEmpty(body))items.Children.Add(Wrap(body,"#CAD3DF"));
        string result=null;
        if(choices!=null)foreach(var choice in choices){
            var b=ButtonOf(Label(choice),()=>{result=choice;d.Close();},null);
            b.HorizontalContentAlignment=HorizontalAlignment.Left;b.ToolTip=choice;b.Margin=new Thickness(0,5,5,0);items.Children.Add(b);
        }
        if(field!=null){root.Children.Add(field);field.Margin=new Thickness(0,10,0,0);d.Loaded+=(s,e)=>{field.Focus();field.SelectAll();};}
        var buttons=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,18,0,0)};
        root.Children.Add(buttons);
        var cancel=ButtonOf(accept==null&&choices==null?"知道了":"取消",()=>d.Close());cancel.IsCancel=true;buttons.Children.Add(cancel);
        if(accept!=null){
            var yes=ButtonOf(accept,()=>{result=field==null?accept:field.Text.Trim();d.Close();},"Gold");yes.Margin=new Thickness(14,0,0,0);yes.IsDefault=field!=null;buttons.Children.Add(yes);
        }
        d.ShowDialog();return result;
    }
    string Pick(string title,IEnumerable<string> choices,string msg=""){return Dialog(title,msg,choices,null);}
    string Ask(string title,string value="",string hint=""){return Dialog(title,hint,null,"保存",new TextBox{Text=value,MaxLength=500});}
    bool Confirm(string title,string msg,string yes="确认"){return Dialog(title,msg,null,yes)!=null;}
    void Info(string title,string msg){Dialog(title,msg,null,null);}
    void Star(Mod m){if(m.Star)p.stars.Remove(m.Id);else p.stars[m.Id]=true;Edited();}
    void Note(Mod m){var s=Ask("编辑备注",m.Note,m.Name);if(s!=null){p.notes[m.Id]=s;Edited();}}
    void SetMods(IEnumerable<Mod> mods,bool on){foreach(var m in mods)m.On=on;Draw();}
    void Batch(){
        var list=Selected;if(list.Count==0)return;
        switch(Pick("已选择 "+list.Count+" 个模组",new[]{"启用所选","停用所选","创建外观套装","设置用途","移入分组","加入套装","设置角色","收藏所选","取消收藏"})){
            case "启用所选":SetMods(list,true);break;
            case "停用所选":SetMods(list,false);break;
            case "设置用途":ChoosePurpose(list);break;
            case "移入分组":ChooseGroup(list,false);break;
            case "加入套装":ChooseGroup(list,true);break;
            case "创建外观套装":MakeSet(list);break;
            case "设置角色":AssignHero(list);break;
            case "收藏所选":foreach(var m in list)p.stars[m.Id]=true;Edited();break;
            case "取消收藏":foreach(var m in list)p.stars.Remove(m.Id);Edited();break;
        }
    }
    IEnumerable<string> Categories(){
        foreach(var pair in p.categories){yield return pair.Key;foreach(var sub in pair.Value)yield return pair.Key+"/"+sub;}
    }
    bool Valid(string name,IEnumerable<string> used){
        if(string.IsNullOrEmpty(name))return false;
        if(name.Contains("/")||name.Length>50||used.Any(x=>Data.Same(x,name))){
            Info("名称不可用","名称不能重复、包含 / 或超过 50 个字符。");return false;
        }return true;
    }
    string NewCategory(string parent) {
        string name=Ask(parent==""?"新建分组":"新建子分组","",parent);
        if(!Valid(name,parent==""?p.categories.Keys.AsEnumerable():p.categories[parent]))return null;
        if(parent=="")p.categories.Add(name,new List<string>());else {p.categories[parent].Add(name);p.Closed.Remove(parent);}
        Edited();return parent==""?name:parent+"/"+name;
    }
    void Assign(List<Mod> list,string key){
        var map=key.StartsWith("b:")?p.bundles:p.cats;
        foreach(var m in list)map[m.Id]=key.Substring(2);
        Edited();
    }
    void ChooseGroup(List<Mod> list,bool bundle){
        var names=(bundle?p.bundles.Values.Where(x=>!string.IsNullOrWhiteSpace(x)).Distinct():Categories()).ToList();
        var title=bundle?"套装":"分组";
        var selected=Pick("选择"+title,new[]{"＋  新建"+title,"－  移出"+title}.Concat(names.Select(x=>"    "+x)));
        if(selected==null)return;
        string value="";
        if(selected.StartsWith("＋")){
            if(bundle){value=Ask("新建套装");if(!Valid(value,names))return;}
            else{value=NewCategory("");if(value==null)return;}
        }else if(!selected.StartsWith("－"))value=selected.Substring(4);
        Assign(list,(bundle?"b:":"c:")+value);
        if(section.StartsWith("b:")&&!p.bundles.Values.Contains(section.Substring(2)))Navigate("all");
    }
    void ManageGroup(string key) {
        bool bundle=key.StartsWith("b:");var name=key.Substring(2);var parts=name.Split('/');
        var list=All.Where(x=>Match(x,key)).ToList();var options=new List<string>{"全部启用","全部停用","重命名"};
        if(!bundle&&parts.Length==1)options.Add("新建子分组");
        options.Add(bundle?"解散套装":"删除分组");
        string a=Pick(name,options,"作用于整个分组的 "+list.Count+" 个模组，包含筛选隐藏项。");
        if(a==null)return;
        if(a=="全部启用"||a=="全部停用"){SetMods(list,a=="全部启用");return;}
        if(a=="新建子分组"){NewCategory(name);return;}
        string next="";
        if(a=="重命名"){
            string s=Ask(a,parts.Last());
            var used=bundle?p.bundles.Values.AsEnumerable():parts.Length==1?p.categories.Keys.AsEnumerable():p.categories[parts[0]];
            if(!Valid(s,used.Where(x=>x!=parts.Last())))return;
            next=parts.Length==1?s:parts[0]+"/"+s;
        } else if(!Confirm(a,"模组文件会保留。此分组和下属分组的归属信息将被移除。",a))return;
        if(!bundle){
            if(parts.Length==1){
                var children=p.categories[name];p.categories.Remove(name);p.Closed.Remove(name);
                if(next!="")p.categories[next]=children;
            }else{
                var children=p.categories[parts[0]];children.Remove(parts[1]);if(next!="")children.Add(next.Split('/')[1]);
            }
        }
        var map=bundle?p.bundles:p.cats;
        foreach(var id in map.Keys.ToList())if(bundle?map[id]==name:InCategory(map[id],name))map[id]=next==""?"":next+map[id].Substring(name.Length);
        section="all";Edited();if(next!="")Navigate(key.Substring(0,2)+next);
    }
    string Report(){
        var lines=new List<string>(cat.Errors);
        if(cat.NativeDisabled)lines.Add("游戏设置中的模组总开关已关闭。");
        foreach(var m in All)foreach(string problem in m.Issues)lines.Add(m.Name+" · "+problem);
        return string.Join("\n",lines.Distinct());
    }
    static string UpdateNote(Mod m){
        string source=m.Previous.Hash==m.Hash?"两份清单内容相同":m.Previous.Version+" → "+m.Version;
        return "工坊更新 · "+source+"。\n磁盘上已启用，整理后"+(m.On?"保持启用":"恢复停用")+"。可用列表开关调整。";
    }
    string Preview(List<Mod> scope=null){
        var targets=scope??ToApply;
        var lines=new List<string>();
        foreach(var m in targets.OrderByDescending(x=>x.Previous!=null)){
            string label=m.On==m.Original?"仅归档旧清单    ":m.On?"＋  启用    ":"－  停用    ";
            if(m.Previous!=null)label+="[工坊更新]  ";
            lines.Add(label+m.Name+"    "+m.Source+" "+m.Workshop);
        }
        int outside=IsDashboard?0:targets.Except(shown).Count();
        if(outside>0)lines.Insert(0,"包含当前列表之外的 "+outside+" 项，以下是本次改动。\n");
        return string.Join("\n",lines);
    }
    void Review(){
        if(File.Exists(tx.Pending)){
            if(Confirm("发现未完成的操作","将核对文件内容并恢复到操作前的文件名。","尝试恢复")){tx.Recover();Reload();}return;
        }
        string report=Report();var opts=new List<string>();
        if(UpdateCount>0)opts.Add("查看工坊更新");
        if(All.Any(x=>x.On&&x.Needs.Any(n=>!cat.Enabled(n.Id).Any())))opts.Add("补齐可用前置");
        if(All.Any(x=>x.Drift))opts.Add("恢复上次应用的开关");
        if(All.Any(x=>x.Drift))opts.Add("接受当前磁盘状态");
        if(ToApply.Count>0)opts.Add("查看待应用项");
        if(All.Any(m=>m.Issues.Count>0))opts.Add("查看问题模组");
        if(cat.Errors.Count>0)opts.Add("设置与工具");
        var a=Pick("检查结果",opts,(report==""?"未发现清单冲突或缺失的必要前置。":report)+"\n\n待应用   "+ToApply.Count+"\n"+Preview());
        if(a=="补齐可用前置"){int n=cat.Fix();Draw("已标记启用 "+n+" 个前置");}
        if(a=="恢复上次应用的开关"){foreach(var m in All.Where(x=>x.Drift))m.On=p.Applied[m.Key];Navigate("dirty");}
        if(a=="接受当前磁盘状态"&&Confirm("接受当前磁盘状态？","将停止提示这些开关与上次应用不一致。")){foreach(var m in All.Where(x=>x.Drift))p.Applied.Remove(m.Key);Edited();}
        if(a=="查看工坊更新")Navigate("updates");
        if(a=="查看待应用项")Navigate("dirty");
        if(a=="查看问题模组")Navigate("issue");
        if(a=="设置与工具")Settings();
    }
    bool Apply(bool launch=false){
        bool scoped=section=="updates"&&!launch;
        if(!Rescan(true))return false;
        var pending=ToApply.Where(x=>!scoped||x.Previous!=null).ToList();
        var held=ToApply.Except(pending).ToList();
        if(pending.Count==0)return true;
        Data.RequireClosed();
        // Evaluate dependencies and outfit conflicts against what will actually be written.
        string report;bool duplicated;
        try{
            foreach(var m in held)m.On=m.Original;
            if(held.Count>0)CheckPlan();
            report=Report();
            duplicated=pending.Any(m=>m.On&&cat.Enabled(m.Id).Count()>1);
        }finally{
            foreach(var m in held)m.On=!m.Original;
            if(held.Count>0)CheckPlan();
        }
        if(duplicated){
            Info("请先选择一份清单","有相同 ID 的模组准备同时启用。请选择要使用的来源，再应用更改。");return false;
        }
        if(Dirty.Any(m=>m.Pair)){ShowNotice("发现无法合并的清单。请先还原冲突项的开关，再核对版本。","查看冲突",()=>Navigate("issue"));return false;}
        var changes=pending.SelectMany(Change.Plan).ToList();
        int updates=UpdateCount;
        string title=updates>0&&updates==pending.Count?"整理 "+updates+" 项工坊更新":"应用 "+pending.Count+" 项更改";
        string hint=updates==0?"":"检测到 "+updates+" 组重复清单。保留工坊写入的清单，将旧 .off 归档为备份。默认沿用上次开关，没有记录时按旧 .off 建议停用。取消后可在列表调整。\n\n";
        if(held.Count>0)hint="以下 "+held.Count+" 项手动更改不会写入，仍保留在「待应用」。\n"+string.Join("\n",held.Select(m=>"  ·  "+m.Name+"    保持"+(m.Original?"启用":"停用")))+"\n\n"+hint;
        if(!Confirm(title,hint+Preview(pending)+(report==""?"":"\n\n请先核对以下提醒\n"+report)+"\n\n仅改清单文件名，可用「撤回上次」恢复。","确认应用"))return false;
        if(!Rescan(true))return false;
        tx.Commit(changes);
        foreach(var m in pending)p.Applied[m.Key]=m.On;
        Reload();Save();
        if(held.Count>0){
            int restored=0;
            foreach(var plan in held){
                var match=All.Where(x=>!x.Pair&&Data.Same(RowKey(x),RowKey(plan))).ToList();
                if(match.Count==1){match[0].On=plan.On;restored++;}
            }
            Navigate("dirty");
            ShowNotice("已整理 "+updates+" 项工坊更新。"+(restored==held.Count?"其余 "+held.Count+" 项未写入，启动前请核对。":"有 "+(held.Count-restored)+" 项原计划无法匹配，请重新核对。"),"查看待应用",()=>Navigate("dirty"));
        }else if(updates>0)Draw("已整理 "+updates+" 项工坊更新  ·  可撤回");
        return true;
    }
    static string RevertLine(Change c){
        if(Path.GetFileName(c.To).Contains(".off.bak-"))return "归档旧清单    "+c.Name;
        if(Path.GetFileName(c.From).Contains(".off.bak-"))return "恢复归档清单    "+c.Name;
        return (c.To.EndsWith(".off",StringComparison.OrdinalIgnoreCase)?"－  停用    ":"＋  启用    ")+c.Name;
    }
    void Revert(){
        if(Dirty.Count>0){if(CanReload()){foreach(var m in All)m.On=m.Baseline;Draw();}return;}
        var list=tx.Read(tx.Last).AsEnumerable().Reverse().Select(c=>c.Reverse()).ToList();
        bool pause=p.WorkshopGuard!=0&&list.Any(c=>c.From.IndexOf(".off.bak-",StringComparison.OrdinalIgnoreCase)>=0);
        string action=canRedoFiles?"重做":"撤回";
        if(Confirm(action+"上次文件操作",string.Join("\n",list.Select(RevertLine))+
            (pause?"\n\n恢复双清单会将工坊保护切回手动确认，避免重复处理。":""),pause?action+"并暂停保护":action)){
            Data.RequireClosed();
            if(pause)SetGuard(0);
            tx.Commit(list);foreach(var step in list){
                if(Path.GetFileName(step.From).Contains(".off.bak-")||Path.GetFileName(step.To).Contains(".off.bak-"))continue;
                string key=step.To.EndsWith(".off",StringComparison.OrdinalIgnoreCase)?step.From:step.To;
                if(list.Any(x=>x.To.StartsWith(key+".off.bak-",StringComparison.OrdinalIgnoreCase)))p.Applied[key]=false;
                else p.Applied.Remove(key);
            }Reload();Save();}
    }
    void Archive(Mod mod){
        if(Dirty.Count>0){Info("请先处理待应用项","归档前请先应用或放弃待应用的改动。");return;}
        var off=All.FirstOrDefault(x=>!x.Original&&Data.Same(x.Key,mod.Key));
        var on=All.FirstOrDefault(x=>x.Original&&Data.Same(x.Key,mod.Key));
        if(off==null||on==null||!Data.Same(on.Id,off.Id)){Info("需要手动核对","无法确认两份清单属于同一模组。");return;}
        if(Confirm("归档停用清单","保留启用的 "+on.Version+"，将停用的 "+off.Version+" 改为备份文件。可用「撤回上次」恢复。\n\n"+off.File,"归档")){
            tx.Commit(new List<Change>{Change.Archive(off)});Reload();
        }
    }
    void Launch(){
        Data.RequireClosed();
        if(File.Exists(tx.Pending)){Review();return;}
        if(!File.Exists(Path.Combine(p.Game,"SlayTheSpire2.exe"))){Settings();return;}
        bool wasDirty=ToApply.Count>0;string previous=Report();
        if(section=="updates"&&ToApply.Count>UpdateCount){
            Navigate("dirty");ShowNotice("启动前请核对工坊更新之外的开关。可在详情中还原单项。","查看工坊更新",()=>Navigate("updates"));return;
        }
        if(!Apply(true))return;
        if(wasDirty&&!Rescan(true))return;
        if(UpdateCount>0){Navigate("updates");Info("工坊文件又有变化","请等待 Steam 下载结束，再刷新并整理更新。");return;}
        var report=Report();if(wasDirty&&report==previous)report="";
        if(report!=""&&!Confirm("启动前提醒",report,"仍然启动"))return;
        if(!Rescan(true))return;
        Data.RequireClosed();launchGrace=DateTime.UtcNow.AddSeconds(45);Open("steam://rungameid/2868840");Draw("已向 Steam 发送启动请求");
    }
    bool installing;
    async void Import(string file){
        if(installing)return;
        if(Dirty.Count>0||File.Exists(tx.Pending)){Info("请先处理当前改动","安装前请先应用、放弃或恢复未完成的操作。");return;}
        if(file==null){var dlg=new OpenFileDialog{Filter="模组包|*.zip"};if(dlg.ShowDialog(win)!=true)return;file=dlg.FileName;}
        var panel=Find<Grid>("Shell");
        var progress=Label("正在检查压缩包…",Gold,16,true);
        var bar=new ProgressBar{Width=310,Height=6,Foreground=Ink(Green),Background=Ink(Panel),BorderThickness=new Thickness(0),Margin=new Thickness(0,12,0,14)};
        var stop=new System.Threading.CancellationTokenSource();
        var cancel=ButtonOf("取消安装",()=>stop.Cancel(),null);
        var stack=new StackPanel{Width=310};stack.Children.Add(progress);stack.Children.Add(Wrap(Path.GetFileName(file)));stack.Children.Add(bar);stack.Children.Add(cancel);
        var overlay=new Border{Background=Ink("#C9101318"),Child=new Border{Background=Ink("#212934"),CornerRadius=new CornerRadius(12),Padding=new Thickness(26),Child=stack,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center}};
        Grid.SetColumnSpan(overlay,3);Grid.SetRowSpan(overlay,4);panel.Children.Add(overlay);
        installing=true;
        try {
            var path=await System.Threading.Tasks.Task.Run(()=>Package.Install(file,p.Game,All,
                mods=>win.Dispatcher.Invoke<bool>(()=>!stop.IsCancellationRequested&&Confirm("安装本地模组",string.Join("\n",mods.Select(m=>m.Name+"   "+m.Version))+"\n\n请仅安装可信来源的模组。安装后默认停用，需手动开启。","安装")),
                percent=>win.Dispatcher.BeginInvoke(new Action(()=>{bar.Value=percent;progress.Text=percent<100?"正在解压   "+percent+"%":"正在核对模组清单…";})),stop.Token));
            if(path!=null){tx.Log("安装 "+path);Reload();Navigate("all");filter="本地";Draw("已安装 · 默认停用");}
        }catch(OperationCanceledException){Draw("已取消安装");}
        catch(Exception ex){Info("未能完成安装",ex.Message);}
        finally{installing=false;panel.Children.Remove(overlay);stop.Dispose();}
    }
    void Settings(){
        var a=Pick("设置与工具",new[]{GuardLabel,"选择游戏目录","选择工坊目录","运行日志","对比上次加载列表","导出模组清单","查看操作日志","打开数据目录","使用帮助"},"游戏    "+p.Game+"\n工坊    "+p.Workshop);
        if(a==null)return;
        if(a==GuardLabel){GuardSettings();return;}
        if(a=="运行日志"){Navigate("logs");return;}
        if(a=="对比上次加载列表"){CompareSession();return;}
        if(a.StartsWith("选择")){
            if(File.Exists(tx.Pending)){Review();return;}
            if(!CanReload())return;
            bool game=a=="选择游戏目录";
            var path=Ask(a,game?p.Game:p.Workshop,game?"填写 SlayTheSpire2.exe 所在目录。":"填写 2868840 所在的完整路径，留空关闭工坊扫描。");
            if(path==null)return;path=path.Trim('"').TrimEnd('\\');
            if(!game&&path=="")p.Workshop="";
            else {
                if(!Path.IsPathRooted(path)||!Directory.Exists(path)||(game?!File.Exists(Path.Combine(path,"SlayTheSpire2.exe")):Path.GetFileName(path)!="2868840")){
                    Info("目录无效","请核对路径。");return;
                }
                if(game){p.Game=Path.GetFullPath(path);p.Workshop=Data.Workshop(p.Game);}else p.Workshop=Path.GetFullPath(path);
            }
            Save();Reload();Navigate("all");
        }else if(a=="导出模组清单"){
            var dlg=new SaveFileDialog{FileName="STS2-Mods.txt",Filter="文本文件|*.txt"};
            if(dlg.ShowDialog(win)==true)File.WriteAllLines(dlg.FileName,new[]{"磁盘\t计划\t名称\tID\t版本\t来源\t分组\t套装\t备注"}.Concat(All.Select(m=>string.Join("\t",m.Original?"开":"关",m.On?"开":"关",m.Name,m.Id,m.Version,m.Source+" "+m.Workshop,m.Category,m.Bundle,m.Note))),Encoding.UTF8);
        }else if(a=="打开数据目录")Open(home);
        else if(a=="查看操作日志"){var log=Path.Combine(home,"operations.log");if(File.Exists(log))Open(log);else Info("操作日志","暂无文件操作记录。");}
        else Info("尖塔衣橱  6.6","鼠标侧键或 Alt+左右方向键可返回和前进。\nCtrl+Z 撤销，Ctrl+Y 重做，Ctrl+F 搜索，Ctrl+A 全选，空格切换，Delete 停用，Ctrl+S 应用，F5 刷新并保留可匹配的开关。\n\n双击模组编辑备注。右键管理分组与套装，拖动模组可归组。预设和开关需要应用，分组和备注自动保存。\n\n开关反映清单状态。可在「设置与工具」开启工坊保护。游戏内开关、更新和模组代码也会影响加载。点击底部状态检查前置依赖。");
    }
}
}
