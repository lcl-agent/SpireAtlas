using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Threading;
using System.Threading.Tasks;

namespace Spire {
public sealed class AtlasSnapshot {
    public string Label,Code,Time;
    public int Count;
    public bool Automatic;
    internal static AtlasSnapshot Capture(Catalog catalog,string label,bool automatic){
        return new AtlasSnapshot{Label=label,Code=ShareCode.Encode(catalog,automatic),Automatic=automatic,
            Time=DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),Count=catalog.All.Count(m=>automatic?m.Original:m.On)};
    }
}
public partial class Manager {
    string SnapshotFile {get{return Path.Combine(home,"snapshots.json");}}
    List<AtlasSnapshot> Snapshots(){
        if(!File.Exists(SnapshotFile))return new List<AtlasSnapshot>();
        if(new FileInfo(SnapshotFile).Length>8388608)throw new IOException("快照文件过大，请先备份并检查。");
        var list=Data.Json().Deserialize<List<AtlasSnapshot>>(File.ReadAllText(SnapshotFile));
        if(list==null||list.Any(s=>s==null||s.Label==null||s.Code==null))throw new InvalidDataException("快照记录异常，未覆盖文件。");
        return list;
    }
    void SaveSnapshot(string label,bool automatic){
        var snap=AtlasSnapshot.Capture(cat,label,automatic);
        var list=Snapshots();
        if(automatic&&list.Count>0&&list[0].Code==snap.Code)return;
        list.Insert(0,snap);
        int n=0;
        list.RemoveAll(s=>s.Automatic&&++n>20);
        if(Data.Json().Serialize(list).Length>7000000)throw new IOException("快照容量已满，请先删除不需要的快照。");
        Data.Write(SnapshotFile,list);
    }
    bool SnapshotBeforeApply(){
        if(readOnly)return true;
        try{SaveSnapshot("应用前",true);}
        catch(Exception e){
            if(!Confirm("未能创建开关快照",e.Message+"\n\n仍可使用最近一次操作的撤回记录。","继续应用"))
                return false;
        }
        return true;
    }
    void CompareCode(string code,string name){
        ShareCode share;
        try{share=ShareCode.Decode(code);}
        catch(Exception){Info("无法读取组合","请复制完整的 STA1- 分享码。开关没有改变。");return;}
        var result=share.Compare(cat);
        var changes=result.Changes;
        string summary=name+"    ·    "+share.Entries.Count+" 个启用项\n"+
            "将启用 "+changes.Count(x=>x.Value)+" 项，停用 "+changes.Count(x=>!x.Value)+" 项。\n"+
            "按 ID、来源和版本核对，不核对文件内容、加载顺序和模组内部设置。";
        if(result.Versions.Count>0)summary+="\n\n版本差异（本机 → 目标）\n"+string.Join("\n",result.Versions);
        if(result.Problems.Count>0){
            var links=result.Missing.GroupBy(x=>x.Workshop).ToDictionary(x=>"查看工坊 · "+x.First().Id+"  #"+x.Key,x=>x.Key);
            var pick=Pick("需要先补齐或核对",links.Keys,summary+"\n\n"+string.Join("\n",result.Problems)+"\n\n未修改当前计划。");
            if(pick!=null)Open("https://steamcommunity.com/sharedfiles/filedetails/?id="+links[pick]);
            return;
        }
        if(changes.Count==0){
            Info(result.Compatible?"组合一致":"开关一致，版本不同",summary);return;
        }
        summary+="\n\n"+string.Join("\n",changes.OrderByDescending(x=>x.Value).Select(x=>(x.Value?"＋  ":"－  ")+x.Key.Name));
        var checks=InspectPlan(m=>changes.ContainsKey(m)?changes[m]:m.On).Report();
        if(checks!="")summary+="\n\n请先核对\n"+checks;
        summary+="\n\n将替换当前开关计划，未列入的模组会计划停用。不会安装文件或更换版本。点「应用更改」才会写入。";
        if(!Confirm("组合对比",summary+SkinPlanNote(changes),result.Compatible?"载入待应用":"仅载入开关"))return;
        EditPlan(changes);Navigate("dirty");
    }
    void SharePage(){
        Txt("Title").Text="分享与快照";
        var top=Stack("StudioTop");var body=Stack("Looks");var side=Stack("Details");
        top.Children.Clear();body.Children.Clear();side.Children.Clear();
        var head=new DockPanel{Margin=new Thickness(0,0,6,12)};
        DockIn(head,ButtonOf("＋  新建快照",()=>{
            string title=Ask("保存开关快照","我的组合","保存当前计划，包括尚未应用的开关。");
            if(!string.IsNullOrWhiteSpace(title)){SaveSnapshot(title,false);Draw("已保存开关快照");}
        },"Gold"),Dock.Right);
        DockIn(head,Label("开关快照",Light,16,true),Dock.Left);
        top.Children.Add(head);
        side.Children.Add(Label("联机核对",Gold,17,true));
        side.Children.Add(Wrap("当前计划启用 "+All.Count(m=>m.On)+" 项。分享码仅含模组 ID、来源、版本和游戏版本。",Muted,12));
        ActionButton(side,"复制当前分享码",()=>{Clipboard.SetText(ShareCode.Encode(cat));Draw("分享码已复制");});
        ActionButton(side,"粘贴分享码并对比",()=>{
            var input=new TextBox{MaxLength=ShareCode.MaxCode+2,MinHeight=60,MaxHeight=110,TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
            string code=Dialog("对比分享码","粘贴以 STA1- 开头的分享码。比较过程不会下载或修改模组。",null,"对比",input);
            if(code!=null)CompareCode(code,"联机组合");
        });
        Divider(side);
        side.Children.Add(Label("启动前检查",Light,14,true));
        ActionButton(side,"检查资源覆盖",ScanResources);
        ActionButton(side,"查看启动诊断",()=>Navigate("logs"));
        ActionButton(side,"本次以原版启动",Vanilla);
        Divider(side);
        side.Children.Add(Wrap("普通应用前自动保留最近 20 份开关快照。快照不包含游戏存档、模组文件或加载顺序。",Muted,12));
        List<AtlasSnapshot> list;
        try{list=Snapshots();}catch(Exception ex){LogCard(body,"快照读取失败",ex.Message,Warn);return;}
        if(list.Count==0){
            LogCard(body,"先存一份常用组合","切换模组前保存快照。以后选中快照就能预览差异，再决定是否恢复。",Light);
            LogCard(body,"和朋友核对版本","一人复制当前分享码，另一人粘贴并对比。缺少工坊模组时，可打开相应的订阅页面。",Green);
        }
        foreach(var snap in list){
            LogCard(body,snap.Label+"   ·   "+snap.Count+" 项",snap.Time+"    "+(snap.Automatic?"自动":"手动")+"快照",
                snap.Automatic?Muted:Light,()=>{
                    string a=Pick(snap.Label,new[]{"对比与恢复","复制分享码","删除快照"},snap.Time+"    "+snap.Count+" 个启用项");
                    if(a=="对比与恢复")CompareCode(snap.Code,snap.Label);
                    if(a=="复制分享码"){ShareCode.Decode(snap.Code);Clipboard.SetText(snap.Code);Draw("分享码已复制");}
                    if(a=="删除快照"&&Confirm("删除快照",snap.Label+" · 仅删除此条记录。","删除")){
                        list.Remove(snap);Data.Write(SnapshotFile,list);Draw("快照已删除");
                    }
                });
        }
    }
    bool scanningResources;
    async void ScanResources(){
        if(scanningResources)return;
        var source=cat;var mods=All.Where(m=>m.On).ToArray();
        if(mods.Any(m=>m.Pair)){Info("请先核对清单","存在未解决的双清单，暂不推断资源归属。");return;}
        scanningResources=true;
        try{
            Draw("正在读取 "+mods.Length+" 个模组的资源索引…");
            using(var cancel=new CancellationTokenSource(TimeSpan.FromSeconds(30))){
                var scan=await Task.Run(()=>ResourceScan.Run(mods,cancel.Token));
                if(closed)return;
                if(source!=cat||!mods.SequenceEqual(All.Where(m=>m.On))){
                    Draw("列表已变化，请重新检查资源");return;
                }
                Draw();ResourceResults(scan);
            }
        }catch(OperationCanceledException){if(!closed)Draw("扫描超时，请分批检查");}
        catch(Exception e){if(!closed)ActionError(e);}
        finally{scanningResources=false;}
    }
    void ResourceResults(ResourceScan scan){
        var advice=SkinAdvice();
        string intro=scan.Summary(false)+(advice==""?"":"\n\n"+advice);
        if(scan.Groups.Count==0){Info("资源覆盖检查",intro);return;}
        var list=scan.Groups.OrderByDescending(g=>g.Different).ThenByDescending(g=>g.Paths.Count).ToList();
        var labels=list.Select((g,i)=>(i+1)+"   "+g.Title()).ToList();
        while(true){
            string selected=Pick("资源覆盖  ·  "+list.Count+" 组",labels,intro+"\n\n选择一组核对路径及对应模组。");
            if(selected==null)return;
            var group=list[labels.IndexOf(selected)];
            var names=group.Mods.Select((m,i)=>(i+1)+"   查看 "+m.Name+"  ·  "+(m.Workshop==""?"本地":"工坊 "+m.Workshop)).ToList();
            string msg="摘要不同 "+group.Different+" 条    ·    待核对 "+group.Unknown+" 条\n"+
                "同名导入映射可能指向不同内容。这里不会自动调整加载顺序或开关。\n\n"+
                string.Join("\n",group.Paths.Take(36))+(group.Paths.Count>36?"\n仅显示前 36 条。":"");
            string action=Pick("涉及 "+group.Mods.Count+" 个模组",names.Concat(new[]{"返回检查结果"}),msg);
            if(action==null)return;
            if(action=="返回检查结果")continue;
            FocusMod(group.Mods[names.IndexOf(action)]);return;
        }
    }
    void Vanilla(){
        Data.RequireClosed();
        if(File.Exists(tx.Pending)){Review();return;}
        if(!Confirm("本次以原版启动","请 Steam 本次跳过模组。保留所有开关和未应用计划，不复制存档。下次正常启动仍使用原来的设置。","启动原版"))return;
        Data.RequireClosed();launchGrace=DateTime.UtcNow.AddSeconds(45);
        Open("steam://run/2868840//-nomods/");Draw("已向 Steam 发送原版启动请求");
    }
}
}
