using System;
using System.Linq;
using System.IO;
using System.IO.Compression;
using System.Collections.Generic;
using System.Text.RegularExpressions;
namespace Spire {
public class Change {
    public string From,To,Hash,Name,CompanionHash;
    public bool Reversed;
    public string NativeId,Account;
    public bool? Before,After;
    public bool SwitchOnly {get{return NativeId!=null&&Data.Same(From,To);}}
    public bool EnabledAfter {get{return !To.EndsWith(".off",StringComparison.OrdinalIgnoreCase)&&After!=false;}}
    public Change Reverse(){return new Change{From=To,To=From,Hash=Hash,Name=Name,CompanionHash=CompanionHash,NativeId=NativeId,Account=Account,Before=After,After=Before,Reversed=!Reversed};}
    public static IEnumerable<Change> Plan(Mod m){return ForState(m,m.On);}
    internal static IEnumerable<Change> ForState(Mod m,bool enabled) {
        if(m.Previous!=null){
            var archive=Archive(m.Previous);
            if(enabled||m.Native)archive.CompanionHash=m.Hash;
            yield return archive;
        }
        if(m.Original!=enabled)yield return Toggle(m);
    }
    public static Change Toggle(Mod m) {
        if(m.Pair)throw new IOException("请先归档并存的旧清单 · "+m.Name);
        if(m.Native||(m.Account!=null&&m.FileOff&&m.NativeOff))
            return Switch(m,!m.Original);
        return new Change{From=m.File,To=m.Original?m.File+".off":m.Key,Hash=m.Hash,Name=m.Name};
    }
    public static Change Preserve(Mod m){
        if(!m.FileOff||m.Pair||m.Account==null||m.On||m.Previous!=null)throw new IOException("无法迁移此工坊清单 · "+m.Name);
        return Switch(m,false);
    }
    static Change Switch(Mod m,bool state){
        return new Change{From=m.File,To=m.Key,Name=m.Name,Hash=m.Hash,Account=m.Account,NativeId=m.Id,Before=m.NativeState,After=state};
    }
    public static Change Archive(Mod off) {
        if(off.Original || !off.Pair)throw new IOException("找不到对应的停用清单");
        return new Change{From=off.File,To=off.File+".bak-"+Guid.NewGuid().ToString("N"),Hash=off.Hash,Name=off.Name};
    }
}
public class Transactions {
    readonly string dir,local,workshop,steam;
    public string Pending,Last,GuardLast;
    public Transactions(string folder,Prefs p):this(folder,p,NativeOrder.SteamRoot){}
    internal Transactions(string folder,Prefs p,string steamRoot) {
        steam=steamRoot;
        dir=folder;local=string.IsNullOrEmpty(p.Game)?"":Path.Combine(p.Game,"mods");workshop=p.Workshop;
        Pending=Path.Combine(dir,"pending.json");Last=Path.Combine(dir,"last.json");GuardLast=Path.Combine(dir,"guard-last.json");
    }
    void Validate(Change c) {
        string root=Data.Under(c.From,local)?local:Data.Under(c.From,workshop)?workshop:null;
        if(c.NativeId!=null&&(root!=workshop||string.IsNullOrWhiteSpace(c.NativeId)||c.Account==null||
           !Regex.IsMatch(c.From,@"\.json(\.off)?$",RegexOptions.IgnoreCase)||
           !Regex.IsMatch(c.To,@"\.json(\.off)?$",RegexOptions.IgnoreCase)||
           c.SwitchOnly&&!c.From.EndsWith(".json",StringComparison.OrdinalIgnoreCase)))throw new IOException("工坊开关路径不符。");
        if(root==null || !Data.Under(c.To,root) || !Data.Same(Path.GetDirectoryName(c.From),Path.GetDirectoryName(c.To)) ||
            !Regex.IsMatch(c.From,@"\.json(\.off(\.bak-[0-9a-f]{32})?)?$",RegexOptions.IgnoreCase) ||
            !(c.SwitchOnly||Data.Same(c.To,c.From+".off")||Data.Same(c.From,c.To+".off")||
              Regex.IsMatch(c.To,"^"+Regex.Escape(c.From)+@"\.bak-[a-f0-9]{32}$")||
              Regex.IsMatch(c.From,"^"+Regex.Escape(c.To)+@"\.bak-[a-f0-9]{32}$")))
            throw new IOException("清单路径不符 · "+c.From);
        for(var d=Path.GetDirectoryName(c.From);d!=null;d=Path.GetDirectoryName(d)) {
            if(Data.Link(d))throw new IOException("无法在链接目录内改名 · "+d);
            if(Data.Same(d,root.TrimEnd('\\')))break;
        }
    }
    void Check(Change c,bool vacated=false) {
        Validate(c);
        if(c.CompanionHash!=null){
            var off=c.From.EndsWith(".off",StringComparison.OrdinalIgnoreCase)?c.From:c.To;
            if(!off.EndsWith(".json.off",StringComparison.OrdinalIgnoreCase))throw new IOException("归档路径不符");
            string active=off.Substring(0,off.Length-4);
            if(!File.Exists(active)||Data.Link(active)||Data.Hash(active)!=c.CompanionHash)
                throw new IOException("启用清单已变化，请刷新后重新核对。\n"+active);
        }
        if(!File.Exists(c.From)||(!c.SwitchOnly&&!vacated&&File.Exists(c.To))||Directory.Exists(c.To)||Data.Link(c.From)||Data.Hash(c.From)!=c.Hash)
            throw new IOException("文件已变化或目标已存在，请刷新后核对。\n"+c.From);
    }
    void ApplySwitches(List<Change> changes,bool recovery,bool validateOnly=false){
        var selected=changes.Where(c=>c.NativeId!=null).ToList();
        if(selected.Count==0)return;
        var file=NativeOrder.Locate(steam);
        var doc=NativeOrder.Read(file);
        doc.Switches(dir,selected,recovery,()=>{
            Data.RequireClosed();
            if(!Data.Same(file,NativeOrder.Locate(steam)))throw new IOException("当前账号已变化。");
            foreach(var c in selected){
                var path=File.Exists(c.From)?c.From:c.To;
                var mod=Mod.Parse(path,"");
                if(mod==null||mod.Id!=c.NativeId||mod.Hash!=c.Hash||Data.Link(path))
                    throw new IOException("工坊清单已变化 · "+c.Name);
            }
        },validateOnly);
    }
    // Disable in the game before restoring .json. Undo hides the file first.
    static bool HideFirst(List<Change> changes){
        return changes.Any(c=>c.NativeId!=null&&c.To.EndsWith(".off",StringComparison.OrdinalIgnoreCase));
    }
    public List<Change> Read(string path) {
        var changes=Data.Json().Deserialize<List<Change>>(File.ReadAllText(path));
        if(changes==null||changes.Count==0)throw new IOException("操作记录为空");
        foreach(var c in changes)Validate(c);
        return changes;
    }
    public void Log(string message) {
        try { File.AppendAllText(Path.Combine(dir,"operations.log"),DateTime.Now.ToString("[yyyy-MM-dd HH:mm:ss] ")+message+Environment.NewLine); } catch(IOException){} catch(UnauthorizedAccessException){}
    }
    public void Recover() {
        Data.RequireClosed();
        var errors=new List<string>();
        var steps=Read(Pending);
        var undo=steps.Select(c=>c.Reverse()).ToList();
        if(!HideFirst(undo))ApplySwitches(undo,true);
        for(int i=steps.Count-1;i>=0;i--){
            var c=steps[i];
            try {
                if(File.Exists(c.From)){
                    // Before the first rename both .json and .off may still exist.
                    var prior=steps.Take(i).FirstOrDefault(x=>Data.Same(x.From,c.To));
                    if(prior!=null&&File.Exists(c.To)){Check(prior);Check(c,true);}
                    else Check(c);
                    continue;
                }
                Check(c.Reverse()); File.Move(c.To,c.From);
            } catch(Exception e){errors.Add(e.Message);}
        }
        if(errors.Count>0)throw new IOException("未能完整回滚，已保留恢复记录。\n"+string.Join("\n",errors));
        if(HideFirst(undo))ApplySwitches(undo,true);
        File.Delete(Pending); Log("已回滚未完成的操作");
    }
    public void Commit(List<Change> changes,bool guard=false) {
        string receipt=guard?GuardLast:Last;
        Data.RequireClosed();
        if(File.Exists(Pending))throw new IOException("请先恢复未完成的操作。");
        if(changes.Count==0)return;
        // An archive releases its .off path for the incoming manifest. Undo runs
        // the same moves in reverse order. No operation may consume a new output.
        var sources=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var targets=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var c in changes){
            if(targets.Contains(c.From)||!targets.Add(c.To)||!sources.Add(c.From))
                throw new IOException("文件操作存在重复路径，请重新扫描。");
            Check(c,sources.Contains(c.To));
        }
        ApplySwitches(changes,false,true);
        Data.Write(Pending,changes);
        try {
            if(!HideFirst(changes))ApplySwitches(changes,false);
            foreach(var c in changes) {
                Check(c);
                if(!c.SwitchOnly){Data.RequireClosed();File.Move(c.From,c.To);}
            }
            if(HideFirst(changes))ApplySwitches(changes,false);
            if(File.Exists(receipt))File.Replace(Pending,receipt,receipt+".bak");
            else File.Move(Pending,receipt);
        } catch(Exception e) {
            Log("操作中断 "+e.Message);
            Recover();throw new IOException("更改失败，已回滚。\n"+e.Message,e);
        }
        foreach(var c in changes)Log(c.NativeId==null?c.From+" → "+Path.GetFileName(c.To):
            (c.EnabledAfter?"启用":"停用")+" | "+c.Name+" | 游戏开关");
    }
}

// Unpack outside mods. Only the final directory rename exposes the disabled package to the game.
public static class Package {
    const long Limit=1024L*1024*1024;
    public static string Install(string zip,string game,List<Mod> current,Func<List<Mod>,bool> confirm, Action<int> progress=null, System.Threading.CancellationToken stop=default(System.Threading.CancellationToken)) {
        Data.RequireClosed();
        if(!File.Exists(Path.Combine(game,"SlayTheSpire2.exe")))throw new IOException("请先选择游戏目录");
        string mods=Path.Combine(game,"mods"),stage=Path.Combine(game,".spire-"+Guid.NewGuid().ToString("N"));
        string target=Path.Combine(mods,Path.GetFileNameWithoutExtension(zip));
        if(!Data.Under(target,mods)||Directory.Exists(target)||File.Exists(target))throw new IOException("目标目录已存在或名称无效，未覆盖文件。");
        if(Directory.Exists(mods)&&Data.Link(mods))throw new IOException("无法安装到链接目录");
        Directory.CreateDirectory(stage);
        try {
            long total=0;
            using(var archive=ZipFile.OpenRead(zip)) {
                if(archive.Entries.Count>10000)throw new IOException("压缩包内文件过多");
                long expected=archive.Entries.Sum(entry=>entry.Length);
                if(expected>Limit)throw new IOException("解压后文件超过 1 GB 上限");
                int percent=-1;
                foreach(var entry in archive.Entries) {
                    stop.ThrowIfCancellationRequested();
                    string name=entry.FullName.Replace('/','\\');
                    if(Path.IsPathRooted(name)||name.Contains(":")||name.Split('\\').Any(n=>n==".."||n=="."||n.EndsWith(" ")||n.EndsWith(".")))
                        throw new IOException("无效路径 · "+name);
                    string path=Path.GetFullPath(Path.Combine(stage,name));
                    if(!Data.Under(path,stage))throw new IOException("路径超出安装范围");
                    if(name.EndsWith("\\"))continue;
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    using(var input=entry.Open())
                    using(var output=new FileStream(path,FileMode.CreateNew,FileAccess.Write)) {
                        byte[] buffer=new byte[65536];int n;
                        while((n=input.Read(buffer,0,buffer.Length))>0) {
                            total+=n;if(total>Limit)throw new IOException("仅支持解压后不超过 1 GB 的压缩包");
                            stop.ThrowIfCancellationRequested();
                            output.Write(buffer,0,n);
                            int value=(int)(total*100/Math.Max(1L,expected));
                            if(progress!=null&&value!=percent){percent=value;progress(value);}
                        }
                    }
                }
            }
            var cat=new Catalog();cat.Scan(stage,stage,false);
            if(cat.Errors.Count>0 || cat.All.Count==0)throw new IOException("无法识别完整的模组清单。\n"+string.Join("\n",cat.Errors));
            foreach(var m in cat.All) {
                if(current.Any(x=>Data.Same(x.Id,m.Id)) || cat.All.Count(x=>Data.Same(x.Id,m.Id))>1)
                    throw new IOException("模组 ID 重复，未安装 · "+m.Id);
                if(m.Original)File.Move(m.File,m.File+".off");
            }
            stop.ThrowIfCancellationRequested();
            if(!confirm(cat.All))return null;
            stop.ThrowIfCancellationRequested();
            Data.RequireClosed();
            Directory.CreateDirectory(mods);
            Directory.Move(stage,target);return target;
        } finally {if(Directory.Exists(stage))Directory.Delete(stage,true);}
    }
}
}
