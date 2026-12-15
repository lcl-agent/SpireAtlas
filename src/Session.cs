using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;
namespace Spire {
public class Session {
    public readonly List<string> Order=new List<string>();
    public HashSet<string> Ids=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    public int Total=-1,MenuMs,InvalidTasks,ShutdownMessages,OtherErrors,SkippedOptimizations;
    public string Time="",Problem="";
    public bool Quit,Truncated,Duplicate;
    public List<string> InvalidFiles=new List<string>();
    public int VersionErrors;
    public Dictionary<string,string> WorkshopRequests=new Dictionary<string,string>();
    static readonly Regex Request=new Regex(@"^\[INFO\] \[([^\]]{1,150})\] \[SteamWorkshopUpdate\] Triggered Steam Workshop update for item ([0-9]{1,20})\.");
    public bool Complete {get{return Problem==""&&!Duplicate&&Total>=0&&Total==Ids.Count;}}
    static readonly Regex Init=new Regex(@"^\[INFO\] Finished mod initialization for .* \(([^()]+)\)\.");
    static readonly Regex Summary=new Regex(@"RUNNING MODDED! --- Loaded (\d+) mods");
    static readonly Regex Menu=new Regex(@"^\[INFO\] \[Startup\] Time to main menu: ([0-9,]+)ms");
    static readonly Regex BadFile=new Regex(@"trying to deserialize mod manifest json at path (.+\.json):?$",RegexOptions.IgnoreCase);
    public readonly HashSet<string> Failed=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    public readonly HashSet<string> Disabled=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    static readonly Regex Failure=new Regex(@"\b(?:failed to (?:load|initialize)(?: the)? mod|(?:error|exception) (?:while )?(?:loading|initializing) mod)\s*[:=]?\s*['""]?([\w.-]{1,160})",RegexOptions.IgnoreCase);
    static readonly Regex Skipped=new Regex(@"Skipping loading mod ([^,]+), it is set to disabled in settings",RegexOptions.IgnoreCase);
    // These are provider names, not initialized IDs. Never merge into Ids or Order.
    internal readonly HashSet<string> SkinProviders=new HashSet<string>(StringComparer.Ordinal);
    bool afterManifest;
    void Consume(string line){
        if(afterManifest&&line.Contains("Path: $.version"))VersionErrors++;
        afterManifest=false;
        if(line.StartsWith("[INFO]")){
            var provider=SkinIntegration.ProviderName(line);
            if(provider!=null)SkinProviders.Add(provider);
            var skip=Skipped.Match(line);
            if(skip.Success)Disabled.Add(skip.Groups[1].Value);
            var request=Request.Match(line);
            if(request.Success)WorkshopRequests[request.Groups[2].Value]=request.Groups[1].Value;
            var mod=Init.Match(line);
            if(mod.Success){
                string id=mod.Groups[1].Value;
                if(Ids.Add(id))Order.Add(id);else Duplicate=true;
            }
            var count=Summary.Match(line);
            if(count.Success){
                int n;if(Total!=-1||!int.TryParse(count.Groups[1].Value,out n))Duplicate=true;
                else Total=n;
            }
            var menu=Menu.Match(line);
            if(MenuMs==0&&menu.Success)int.TryParse(menu.Groups[1].Value.Replace(",",""),out MenuMs);
            if(line.Contains("Quit confirmed")||line.Contains("NGame.Quit called"))Quit=true;
        }else if(line.StartsWith("[ERROR]")||line.StartsWith("ERROR:")||line.StartsWith("WARNING:")){
            var failure=Failure.Match(line);
            if(failure.Success)Failed.Add(failure.Groups[1].Value.TrimEnd('.'));
            var bad=BadFile.Match(line);
            if(bad.Success){
                var path=bad.Groups[1].Value.Replace('/','\\');
                int offset=path.LastIndexOf("\\mods\\",StringComparison.OrdinalIgnoreCase);
                InvalidFiles.Add(offset>=0?path.Substring(offset+6):path.Substring(path.LastIndexOf('\\')+1));
                afterManifest=true;
            }else if(line.Contains("Invalid Task ID"))InvalidTasks++;
            else if(line.Contains("Combat hook capacity optimization skipped"))SkippedOptimizations++;
            else if(line.Contains("leaked at exit")||line.Contains("still in use at exit")||
                    (Quit&&(line.Contains("were never freed")||line.Contains("were leaked"))))ShutdownMessages++;
            else if(!line.StartsWith("WARNING:"))OtherErrors++;
        }
    }
    public static Session Read(string file){
        var s=new Session();
        try{
            if(!File.Exists(file)){s.Problem="未找到游戏日志";return s;}
            s.Time=File.GetLastWriteTime(file).ToString("MM-dd HH:mm");
            using(var stream=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
                // Bound the read even for a single huge line or a growing log.
                const int limit=8*1024*1024;
                int length=(int)Math.Min(stream.Length,limit);
                s.Truncated=stream.Length>length;
                byte[] bytes=new byte[length];int n=0,got;
                while(n<length&&(got=stream.Read(bytes,n,length-n))>0)n+=got;
                if(n<length)s.Problem="日志正在切换，请稍后重读";
                using(var reader=new StreamReader(new MemoryStream(bytes,0,n))){
                    string line;
                    while((line=reader.ReadLine())!=null){
                        if(s.Truncated&&reader.Peek()<0)break;
                        if(line.Length<=8192)s.Consume(line);
                        else s.Truncated=true;
                    }
                }
            }
        }catch(IOException){s.Problem="游戏日志暂时无法读取";}catch(UnauthorizedAccessException){s.Problem="无法访问游戏日志";}
        return s;
    }
}
public partial class Manager {
    Session session;
    void CompareSession(){
        session=Session.Read(LogFile);
        if(!session.Complete){Info("上次启动","日志缺失或未能识别完整的加载列表。游戏完成启动后可再试。");return;}
        var previous=session.Ids;
        var enabled=All.Where(x=>x.On).Select(x=>x.Id).ToArray();
        var added=enabled.Except(previous,StringComparer.OrdinalIgnoreCase).ToArray();
        var removed=previous.Except(enabled,StringComparer.OrdinalIgnoreCase).ToArray();
        var missing=previous.Except(All.Select(x=>x.Id),StringComparer.OrdinalIgnoreCase).ToArray();
        var summary="日志时间  "+session.Time+"    ·    上次加载 "+session.Total+"    ·    当前计划 "+enabled.Length+
            "\n\n相较上次新增\n"+(added.Length==0?"无":string.Join("\n",added))+
            "\n\n相较上次移除\n"+(removed.Length==0?"无":string.Join("\n",removed));
        if(missing.Length>0)summary+="\n\n本机未找到\n"+string.Join("\n",missing);
        summary+="\n\n按 ID 对比，差异可能来自主动换装或更新，不代表加载失败。";
        if(added.Length+removed.Length==0){Info("对比上次启动",summary);return;}
        if(All.GroupBy(x=>x.Id,StringComparer.OrdinalIgnoreCase).Any(g=>g.Count()>1)||missing.Length>0){Info("对比上次启动",summary+"\n有重复或缺失的 ID，无法完整还原。");return;}
        var keep=All.Where(m=>KeepUnlistedSkin(m,session)).ToList();
        var plan=All.ToDictionary(m=>m,m=>previous.Contains(m.Id)||keep.Contains(m));
        if(keep.Count>0)summary+="\n\nSkin Changer 上次已初始化。日志未列出不表示已停用，以下候选保持开启\n"+string.Join("\n",keep.Select(m=>m.Name));
        if(plan.All(x=>x.Key.On==x.Value)){Info("对比上次启动",summary);return;}
        if(Confirm("对比上次启动",summary+SkinPlanNote(plan)+"\n载入会替换当前开关计划，不改模组版本。","载入上次组合")){
            EditPlan(plan);
            Navigate("dirty");
        }
    }
    string LogFile {get{return !useGameData?Path.Combine(home,"godot.log"):Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),@"SlayTheSpire2\logs\godot.log");}}
}
}
