using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;
namespace Spire {
public class Session {
    public HashSet<string> Ids=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    public int Total=-1;
    public string Time="";
    public bool Complete {get{return Total>=0&&Total==Ids.Count;}}
    public static Session Read(string file){
        var s=new Session();
        try {
            if(!File.Exists(file))return s;
            s.Time=File.GetLastWriteTime(file).ToString("MM-dd HH:mm");
            using(var stream=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))
            using(var reader=new StreamReader(stream)){
                string line;
                while(stream.Position<=8388608&&(line=reader.ReadLine())!=null){
                    if(!line.StartsWith("[INFO]"))continue;
                    var mod=Regex.Match(line,@"^\[INFO\] Finished mod initialization for .* \(([^()]+)\)\.");
                    if(mod.Success)s.Ids.Add(mod.Groups[1].Value);
                    var count=Regex.Match(line,@"RUNNING MODDED! --- Loaded (\d+) mods");
                    if(count.Success){s.Total=int.Parse(count.Groups[1].Value);break;}
                }
            }
        }catch(IOException){}catch(UnauthorizedAccessException){}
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
        if(Confirm("对比上次启动",summary+"\n载入会替换当前开关计划，不改模组版本。","载入上次组合")){
            foreach(var m in All)m.On=previous.Contains(m.Id);
            Navigate("dirty");
        }
    }
    static string LogFile {get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),@"SlayTheSpire2\logs\godot.log");}}
}
}
