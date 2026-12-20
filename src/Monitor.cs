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
    bool dismissed,checking,closed,hadEdits;
    void EditStateChanged(bool edited){
        if(hadEdits==edited)return;
        hadEdits=edited;
        candidate=null;guardWaiting=false;
        if(!edited&&p.WorkshopGuard!=0)Interlocked.Increment(ref revision);
    }
    DateTime launchGrace;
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
        if(dismissed||File.Exists(tx.Pending))return;
        if(UpdateCount==0){
            var drift=All.Where(m=>m.Drift&&!m.Pair&&!m.Dirty&&m.Original).ToList();
            if(drift.Count>0&&section!="issue"){
                Txt("NoticeText").Text=drift[0].Name+(drift.Count==1?"":" 等 "+drift.Count+" 项")+" 已重新启用，缺少旧清单，需手动核对。";
                Txt("NoticeText").ToolTip=Txt("NoticeText").Text;
                Btn("NoticeAction").Content="核对开关";
                Find<FrameworkElement>("NoticeBar").Visibility=Visibility.Visible;
            }
            return;
        }
        if(section=="updates"&&!guardWaiting&&candidate==null)return;
        int off=All.Count(m=>m.Previous!=null&&!m.On);
        Txt("NoticeText").Text="工坊更新  ·  "+UpdateCount+" 项待整理。"+
            (off==0?"请核对更新后的开关。":off+" 项现已在磁盘上启用，确认整理后才会停用。");
        if(p.WorkshopGuard!=0&&guardWaiting)Txt("NoticeText").Text="工坊保护  ·  等待游戏退出，随后复查更新。游戏运行期间不会改动文件。";
        else if(p.WorkshopGuard!=0&&candidate!=null)Txt("NoticeText").Text="工坊保护  ·  等待下载稳定，再恢复符合条件的停用项。";
        else if(p.WorkshopGuard!=0&&hadEdits)Txt("NoticeText").Text="有 "+UpdateCount+" 项工坊更新。请先处理手动开关，自动保护已暂缓。";
        Txt("NoticeText").ToolTip="游戏运行期间不会自动改名。已加载的模组需要退出游戏后再调整。";
        Btn("NoticeAction").Content=guardWaiting||candidate!=null?"保护设置":"核对更新";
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
            if(act!=null)act();else if(UpdateCount==0)Navigate("issue");else if(guardWaiting||candidate!=null)GuardSettings();else Navigate("updates");
        });
        win.Closed+=(s,e)=>{
            closed=true;if(profileTask!=null)profileTask.Cancel();
            if(coverJob!=null)coverJob.Cancel();
            if(monitor!=null)monitor.Stop();
            if(watcher!=null)watcher.Dispose();
        };
        if(!useGameData||readOnly)return;
        win.Loaded+=(s,e)=>{StartMonitor();if(Editing||section=="studio")Details();};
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
           name.EndsWith(".pck",StringComparison.OrdinalIgnoreCase)||
           name.EndsWith(".json",StringComparison.OrdinalIgnoreCase)||
           name.EndsWith(".json.off",StringComparison.OrdinalIgnoreCase))
            Interlocked.Increment(ref revision);
    }
    bool Busy {get{return closed||InOrder||installing||drawing||activeMenu!=null||win.OwnedWindows.Count>0||
        System.Windows.Input.Mouse.LeftButton==System.Windows.Input.MouseButtonState.Pressed;}}
    // Watcher threads only invalidate. Wait for Steam's writes to settle before scanning a
    // separate snapshot. Only the dispatcher evaluates opt-in protection after validation.
    async void CheckWorkshopFiles(){
        if(Busy||checking||File.Exists(tx.Pending))return;
        var now=DateTime.UtcNow;
        int token=Volatile.Read(ref revision);
        if(token!=seen){seen=token;due=now.AddMilliseconds(1000);return;}
        if(due!=DateTime.MaxValue?now<due:now<probe)return;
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
            if(!Rescan(false,fresh)){candidate=null;return;}
            if(p.WorkshopGuard!=0&&!readOnly){
                var stamp=DateTime.UtcNow;
                bool running=UpdateCount>0&&Data.GameRunning();
                if(running)launchGrace=DateTime.MinValue;
                ProtectAfterScan(stamp,running||stamp<launchGrace);
            }
        }catch(Exception){
            if(!closed)ShowNotice("自动检查未完成，当前计划已保留。","手动刷新",Refresh);
        }finally{checking=false;}
    }
}
}
