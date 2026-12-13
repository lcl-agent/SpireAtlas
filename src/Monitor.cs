using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
namespace Spire {
public partial class Manager {
    Action noticeAction;
    bool dismissed,checking,closed;
    FileSystemWatcher watcher;
    DispatcherTimer monitor;
    int revision,seen;
    DateTime due=DateTime.MaxValue,probe=DateTime.MaxValue;
    void ShowNotice(string text,string label,Action action){
        noticeAction=action;dismissed=false;
        Txt("NoticeText").Text=text;Txt("NoticeText").ToolTip=text;
        Btn("NoticeAction").Content=label;
        Find<FrameworkElement>("NoticeBar").Visibility=Visibility.Visible;
    }
    void RenderNotice(){
        if(noticeAction!=null)return;
        Find<FrameworkElement>("NoticeBar").Visibility=Visibility.Collapsed;
        if(dismissed||UpdateCount==0||section=="updates"||File.Exists(tx.Pending))return;
        int off=All.Count(m=>m.Previous!=null&&!m.On);
        Txt("NoticeText").Text="工坊更新  ·  "+UpdateCount+" 项待整理。"+
            (off==0?"请核对更新后的开关。":off+" 项现已在磁盘上启用，确认整理后才会停用。");
        Txt("NoticeText").ToolTip="游戏运行期间不会自动改名。已加载的模组需要退出游戏后再调整。";
        Btn("NoticeAction").Content="核对更新";
        Find<FrameworkElement>("NoticeBar").Visibility=Visibility.Visible;
    }
    void ActionError(Exception error){
        if(tx==null||closed)return;
        tx.Log("操作中断 · "+section+" · "+error.GetType().Name);
        ShowNotice("操作未完成 · "+error.Message,"重新核对",Refresh);
    }
    void BindMonitor(){
        Wire("DismissNote",()=>{noticeAction=null;dismissed=true;RenderNotice();});
        Wire("NoticeAction",()=>{
            var act=noticeAction;noticeAction=null;dismissed=false;RenderNotice();
            if(act!=null)act();else Navigate("updates");
        });
        win.Closed+=(s,e)=>{
            closed=true;
            if(monitor!=null)monitor.Stop();
            if(watcher!=null)watcher.Dispose();
        };
        if(!useGameData)return;
        win.Loaded+=(s,e)=>StartMonitor();
        win.Activated+=(s,e)=>{if(monitor!=null)Interlocked.Increment(ref revision);};
    }
    void StartMonitor(){
        if(monitor==null){
            monitor=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(500)};
            monitor.Tick+=(s,e)=>CheckWorkshopFiles();
            monitor.Start();
        }
        WatchDirectory();
        Interlocked.Increment(ref revision);
    }
    void WatchDirectory(){
        if(watcher!=null&&Data.Same(watcher.Path,p.Workshop))return;
        if(watcher!=null){watcher.Dispose();watcher=null;}
        if(string.IsNullOrWhiteSpace(p.Workshop)||!Directory.Exists(p.Workshop))return;
        try{
            watcher=new FileSystemWatcher(p.Workshop){
                NotifyFilter=NotifyFilters.FileName|NotifyFilters.DirectoryName|NotifyFilters.LastWrite,
                IncludeSubdirectories=true
            };
            watcher.Created+=ChangedFile;watcher.Deleted+=ChangedFile;
            watcher.Renamed+=ChangedFile;watcher.Changed+=ChangedFile;
            watcher.Error+=(s,e)=>Interlocked.Increment(ref revision);
            watcher.EnableRaisingEvents=true;
        }catch(Exception){if(watcher!=null)watcher.Dispose();watcher=null;}
    }
    void ChangedFile(object sender,FileSystemEventArgs args){
        string name=args.Name??"";
        if(args.ChangeType!=WatcherChangeTypes.Changed||
           name.EndsWith(".json",StringComparison.OrdinalIgnoreCase)||
           name.EndsWith(".json.off",StringComparison.OrdinalIgnoreCase))
            Interlocked.Increment(ref revision);
    }
    bool Busy {get{return closed||installing||drawing||win.OwnedWindows.Count>0||
        System.Windows.Input.Mouse.LeftButton==System.Windows.Input.MouseButtonState.Pressed;}}
    // Watcher threads only invalidate. Wait for Steam's writes to settle before scanning a
    // separate snapshot. The UI thread alone may update the plan. Never commit here.
    async void CheckWorkshopFiles(){
        if(Busy||checking||File.Exists(tx.Pending))return;
        var now=DateTime.UtcNow;
        int token=Volatile.Read(ref revision);
        if(token!=seen){seen=token;due=now.AddMilliseconds(1000);return;}
        if(now<due&&now<probe)return;
        due=DateTime.MaxValue;probe=now.AddMinutes(1);
        checking=true;
        try{
            if(watcher==null||!Data.Same(watcher.Path,p.Workshop))WatchDirectory();
            var source=cat;
            var snapshot=Data.Json().Deserialize<Prefs>(Data.Json().Serialize(p));
            snapshot.Applied=new System.Collections.Generic.Dictionary<string,bool>(p.Applied,StringComparer.OrdinalIgnoreCase);
            var fresh=await Task.Run(()=>Catalog.Load(snapshot,useGameData));
            if(closed)return;
            if(Busy||cat!=source||Volatile.Read(ref revision)!=token||File.Exists(tx.Pending)){
                Interlocked.Increment(ref revision);return;
            }
            foreach(var m in fresh.All)m.Decorate(p);
            Rescan(false,fresh);
        }catch(Exception){
            if(!closed)ShowNotice("自动检查未完成，当前计划已保留。","手动刷新",Refresh);
        }finally{checking=false;}
    }
}
}
