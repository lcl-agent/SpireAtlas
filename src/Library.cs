using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Security.Cryptography;
using Microsoft.Win32;
namespace Spire {
using Map=Dictionary<string,object>;
public static class Data {
    public static JavaScriptSerializer Json() { return new JavaScriptSerializer {MaxJsonLength=8388608}; }
    public static string Str(this Map d,string k) {
        object v; return d!=null && d.TryGetValue(k,out v) && v is string ? (string)v : "";
    }
    public static Map Read(string file) {
        var d=Json().Deserialize<Map>(File.ReadAllText(file));
        if(d==null) throw new InvalidDataException("无法读取 "+file);
        return d;
    }
    public static void Write(string path,object value) {
        var temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try {
            var bytes=Encoding.UTF8.GetBytes(Json().Serialize(value));
            using(var s=new FileStream(temp,FileMode.CreateNew,FileAccess.Write)) {
                s.Write(bytes,0,bytes.Length); s.Flush(true);
            }
            if(File.Exists(path)) File.Replace(temp,path,path+".bak");
            else File.Move(temp,path);
        } finally { if(File.Exists(temp)) File.Delete(temp); }
    }
    public static string Hash(string file) {
        using(var sha=SHA256.Create())
        using(var s=File.OpenRead(file)) return Convert.ToBase64String(sha.ComputeHash(s));
    }
    public static bool Same(string a,string b) { return string.Equals(a,b,StringComparison.OrdinalIgnoreCase); }
    public static bool Link(string path) { return (File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0; }
    public static bool Under(string file,string root) {
        return !String.IsNullOrWhiteSpace(root) && Path.GetFullPath(file).StartsWith(Path.GetFullPath(root).TrimEnd('\\')+"\\",StringComparison.OrdinalIgnoreCase);
    }
    public static string Discover() {
        var steam=Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam","SteamPath","") as string;
        var libs=new List<string>();
        if(!String.IsNullOrEmpty(steam)) {
            libs.Add(steam);
            var file=Path.Combine(steam,"steamapps","libraryfolders.vdf");
            if(File.Exists(file)) foreach(Match m in Regex.Matches(File.ReadAllText(file),"\"path\"\\s*\"([^\"]+)\""))
                libs.Add(m.Groups[1].Value.Replace(@"\\",@"\"));
        }
        libs.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),"Steam"));
        foreach(string lib in libs) {
            var g=Path.GetFullPath(Path.Combine(lib,@"steamapps\common\Slay the Spire 2"));
            if(File.Exists(Path.Combine(g,"SlayTheSpire2.exe")))return g;
        }
        return "";
    }
    public static string Workshop(string game) {
        if(String.IsNullOrWhiteSpace(game)) return "";
        var common=Directory.GetParent(game.TrimEnd('\\'));
        if(common==null || common.Parent==null || !Same(common.Name,"common"))return "";
        return Path.Combine(common.Parent.FullName,@"workshop\content\2868840");
    }
    public static bool GameRunning(){
        var games=Process.GetProcessesByName("SlayTheSpire2");
        foreach(var game in games)game.Dispose();
        return games.Length>0;
    }
    public static void RequireClosed() {
        if(GameRunning()) throw new IOException("游戏正在运行。请退出游戏后再操作。");
    }
}
public class Prefs {
    public string Game="",Workshop="";
    public Dictionary<string,string> notes=new Dictionary<string,string>(),cats=new Dictionary<string,string>(),bundles=new Dictionary<string,string>();
    public Dictionary<string,bool> stars=new Dictionary<string,bool>();
    public Dictionary<string,string[]> presets=new Dictionary<string,string[]>();
    public Dictionary<string,List<string>> categories=new Dictionary<string,List<string>>();
    public List<string> Closed=new List<string>();
    public double Width=1320,Height=840;
    public bool Max,CheckUpdates,CheckLocalMods;
    public Dictionary<string,string> LocalPages=new Dictionary<string,string>();
    public int WorkshopGuard; // 0 manual, 1 identical re-downloads, 2 also verified upgrades
    public string Start="all";
    public Dictionary<string,bool> Body=new Dictionary<string,bool>();
    // Snapshot only the old fallback hints on first migration. Moving a group
    // later must never add/remove an appearance or change an assigned hero.
    public Dictionary<string,string> LegacyHints;
    public Dictionary<string,string> Heroes=new Dictionary<string,string>();
    public Dictionary<string,bool> Applied=new Dictionary<string,bool>();
    public string Sort="默认",Facet="用途";
    public Dictionary<string,string> Kinds=new Dictionary<string,string>();
    public string Get(Dictionary<string,string> d,string key) { string s; return d.TryGetValue(key,out s)?s??"":""; }
    public static Prefs Load(string dir) {
        string path=Path.Combine(dir,"library-v6.json"), old=Path.Combine(dir,"data.json");
        bool first=!File.Exists(path);
        if(first) path=old;
        var p=new Prefs();
        if(File.Exists(path)) {
            var raw=Data.Read(path);
            if(raw.Count==0)throw new InvalidDataException("配置为空，已停止自动写入。请核对 "+path);
            if(raw.ContainsKey("categories") && raw["categories"] is System.Collections.IList) {
                raw["categories"]=((System.Collections.IList)raw["categories"]).OfType<string>().Distinct().ToDictionary(k=>k,k=>new string[0]);
            }
            p=Data.Json().ConvertToType<Prefs>(raw);
            if(p==null || p.notes==null || p.cats==null || p.categories==null || p.bundles==null || p.stars==null || p.presets==null || p.Closed==null||p.Heroes==null||p.Body==null||p.Applied==null)
                throw new InvalidDataException("配置不完整，请检查 "+path);
        }
        if(p.LegacyHints==null)p.LegacyHints=p.cats.Where(x=>!string.IsNullOrEmpty(x.Value))
            .ToDictionary(x=>x.Key,x=>x.Value);
        // Manifest paths on Windows are case insensitive, including old preferences.
        var applied=new Dictionary<string,bool>(StringComparer.OrdinalIgnoreCase);
        foreach(var item in p.Applied)applied[item.Key]=item.Value;
        p.Applied=applied;
        if(p.WorkshopGuard<0||p.WorkshopGuard>2)p.WorkshopGuard=0;
        if(p.Kinds==null)p.Kinds=new Dictionary<string,string>();
        if(p.LocalPages==null)p.LocalPages=new Dictionary<string,string>();
        if(p.Facet!="角色"&&p.Facet!="自定义")p.Facet="用途";
        if(first || String.IsNullOrWhiteSpace(p.Game)) {
            p.Game=Data.Discover(); p.Workshop=Data.Workshop(p.Game);
            if(first)p.Closed=p.categories.Where(x=>x.Value.Count>0).Select(x=>x.Key).ToList();
        }
        return p;
    }
    public void Save(string dir) { Data.Write(Path.Combine(dir,"library-v6.json"),this); }
}
public class Need { public string Id,Min; }
public class Mod {
    public string File,Id,Name,Version,Author,Description,Workshop,MinGame,Hash;
    public bool Original,NativeOff,Pair,Drift;
    internal string SkinHint="";
    internal ResourceProfile Profile;
    internal string PackStamp="";
    internal bool HasCode,Gameplay;
    public bool On {get;internal set;}
    internal string RowKey {get{return (Pair?File:Key)+"\0"+Workshop+"\0"+Id;}}
    internal string PlanKey {get{return RowKey+"\0"+Account;}}
    public string Account;
    public bool? NativeState;
    public bool FileOff {get{return File!=null&&File.EndsWith(".off",StringComparison.OrdinalIgnoreCase);}}
    public bool Native {get{return Account!=null&&!FileOff;}}
    public List<Need> Needs=new List<Need>();
    public List<string> Issues=new List<string>();
    public string Category,Bundle,Note;
    public bool Star;
    public Mod Previous;
    public bool KeepEnabled;
    public bool Baseline {get{return Previous==null?Original:KeepEnabled;}}
    public bool Dirty {get{return Baseline!=On;}}
    public bool NeedsApply {get{return Dirty||Previous!=null;}}
    public string Source {get{return Workshop==""?"本地":"创意工坊";}}
    public string Key {get{return FileOff?File.Substring(0,File.Length-4):File;}}
    public void Decorate(Prefs p) {
        Category=p.Get(p.cats,Id); Bundle=p.Get(p.bundles,Id); Note=p.Get(p.notes,Id);
        Drift=Previous==null&&p.Applied.ContainsKey(Key)&&p.Applied[Key]!=Original;
        Star=p.stars.ContainsKey(Id)&&p.stars[Id];
    }
    public static Mod Parse(string path,string workshop) {
        bool unused;return Parse(path,workshop,out unused);
    }
    internal static Mod Parse(string path,string workshop,out bool dataFile) {
        dataFile=false;
        if(new FileInfo(path).Length>1048576) return null;
        var snapshot=Data.Hash(path);
        var raw=System.IO.File.ReadAllText(path);
        if(!raw.Contains("\"id\"") || !raw.Contains("\"name\"") || !raw.Contains("\"version\"")){
            if(raw.Contains("\"version\"")&&workshop==""){
                try{
                    var data=Data.Json().Deserialize<Map>(raw);
                    dataFile=data!=null&&data.ContainsKey("version")&&data.Count>1&&
                        !new[]{"id","name","has_pck","has_dll","pck_name","dependencies","author"}.Any(data.ContainsKey);
                }catch(ArgumentException){}catch(InvalidOperationException){}
            }
            return null;
        }
        var o=Data.Json().Deserialize<Map>(raw);
        if(o==null || String.IsNullOrWhiteSpace(o.Str("id")) || String.IsNullOrWhiteSpace(o.Str("name")) || o.Str("version")=="")return null;
        if(!o.ContainsKey("has_pck")&&!o.ContainsKey("has_dll")&&!o.ContainsKey("pck_name")&&!(o.ContainsKey("author")&&o.ContainsKey("dependencies")))return null;
        var m=new Mod{File=path,Id=o.Str("id"),Name=o.Str("name"),Version=o.Str("version"),Author=o.Str("author"),
            Description=o.Str("description"),Workshop=workshop,MinGame=o.Str("min_game_version"),Hash=Data.Hash(path)};
        if(snapshot!=m.Hash)throw new IOException("清单正在更新，请稍后刷新");
        object gameplay;m.Gameplay=o.TryGetValue("affects_gameplay",out gameplay)&&true.Equals(gameplay);
        object code;m.HasCode=o.TryGetValue("has_dll",out code)&&true.Equals(code);
        try{m.PackStamp=ResourceScan.Stamp(ResourceScan.PackPath(m,o));}
        catch(Exception){m.PackStamp="unavailable";}
        m.Original=m.On=!path.EndsWith(".off",StringComparison.OrdinalIgnoreCase);
        m.Pair=System.IO.File.Exists(m.Original?path+".off":m.Key);
        object deps;
        if(o.TryGetValue("dependencies",out deps)&&deps is System.Collections.IList) foreach(var item in (System.Collections.IList)deps) {
            var obj=item as Map;
            var id=item as string ?? obj.Str("id");
            if(id!="" && !(obj!=null && obj.ContainsKey("optional") && true.Equals(obj["optional"])))
                m.Needs.Add(new Need{Id=id,Min=obj.Str("min_version")});
        }
        return m;
    }
}
public class Catalog {
    public List<Mod> All=new List<Mod>();
    public List<string> Errors=new List<string>();
    public string GameVersion="";
    // Match diagnostics against scanned files only. Never open a path supplied by the log.
    internal readonly HashSet<string> DataFiles=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    public bool NativeDisabled;
    public IEnumerable<Mod> Enabled(string id){return All.Where(m=>m.On&&Data.Same(m.Id,id));}
    public static bool Older(string current,string minimum) {
        if(String.IsNullOrEmpty(minimum))return false;
        return ModVersion.Compare(current,minimum)<0;
    }
    public void Check(){new PlanReview(this,m=>m.On).Publish();}
    public void Scan(string root,string dir,bool workshop) {
        try {
            if(Data.Link(dir)){Errors.Add("已跳过链接 "+dir);return;}
            foreach(string f in Directory.GetFiles(dir,"*.json*")) {
                if(!Regex.IsMatch(f,@"\.json(\.off)?$",RegexOptions.IgnoreCase))continue;
                try {
                    if(Data.Link(f))continue;
                    string src=workshop?f.Substring(root.TrimEnd('\\').Length+1).Split('\\')[0]:"";
                    bool dataFile;
                    var m=Mod.Parse(f,src,out dataFile);
                    if(!workshop&&dataFile)DataFiles.Add(f.Substring(root.TrimEnd('\\').Length+1));
                    if(m!=null)All.Add(m);
                } catch(Exception e){Errors.Add(f+" · "+e.Message);}
            }
            foreach(string sub in Directory.GetDirectories(dir))Scan(root,sub,workshop);
        } catch(Exception e){Errors.Add(dir+" · "+e.Message);}
    }
    // Only collapse a proven active/off pair from the same Steam item and path.
    // Keep the actual active file as the source for the next transaction.
    void WorkshopUpdates(Prefs p) {
        foreach(var pair in All.Where(x=>x.Pair&&Regex.IsMatch(x.Workshop,@"^[0-9]+$"))
                              .GroupBy(x=>x.Key,StringComparer.OrdinalIgnoreCase).ToList()){
            if(pair.Count()!=2)continue;
            var on=pair.FirstOrDefault(x=>x.Original);
            var off=pair.FirstOrDefault(x=>!x.Original);
            if(on==null||off==null||on.Workshop!=off.Workshop||!Data.Same(on.Id,off.Id))continue;
            if(on.Hash!=off.Hash){
                var order=ModVersion.Compare(on.Version,off.Version);
                if(!order.HasValue||order.Value<0)continue;
                try {if(File.GetLastWriteTimeUtc(on.File)<=File.GetLastWriteTimeUtc(off.File))continue;}
                catch(IOException){continue;}catch(UnauthorizedAccessException){continue;}
            }
            bool enabled;
            on.KeepEnabled=p.Applied.TryGetValue(on.Key,out enabled)&&enabled;
            on.Previous=off;on.Pair=false;on.On=on.Baseline;
            All.Remove(off);
        }
    }
    public void ReadNative(string steam) {
        try {
            if(!Directory.Exists(steam))return;
            var files=Directory.GetDirectories(steam).Select(d=>Path.Combine(d,"settings.save")).Where(File.Exists).ToList();
            if(files.Count!=1)return;
            var doc=NativeOrder.Read(files[0]);
            NativeDisabled=!doc.Enabled;
            var rows=doc.Saved.ToDictionary(x=>x.Key,StringComparer.OrdinalIgnoreCase);
            var groups=All.Where(m=>m.Workshop!="").ToLookup(m=>m.Id,StringComparer.OrdinalIgnoreCase);
            string account=doc.Account;
            foreach(var m in All){
                NativeOrder.Entry row;
                rows.TryGetValue((m.Workshop==""?"mods_directory/":"steam_workshop/")+m.Id,out row);
                m.NativeOff=row!=null&&!row.Enabled;
                if(!Regex.IsMatch(m.Workshop,@"^[0-9]+$")||m.Pair||groups[m.Id].Count()!=1||
                   (row!=null&&(row.Id!=m.Id||row.Source!="steam_workshop")))continue;
                m.Account=account;
                m.NativeState=row==null?(bool?)null:row.Enabled;
                if(m.Native){
                    m.Original=!m.NativeOff;
                    m.On=m.Baseline;
                }
            }
        } catch(Exception e){Errors.Add("游戏内开关读取失败 · "+e.Message);}
    }
    public static Catalog Load(Prefs p,bool native=true) {
        var c=new Catalog();
        if(String.IsNullOrEmpty(p.Game)||!File.Exists(Path.Combine(p.Game,"SlayTheSpire2.exe"))) c.Errors.Add("未找到游戏，请在设置中选择游戏目录。");
        else {
            string local=Path.Combine(p.Game,"mods");
            if(Directory.Exists(local))c.Scan(local,local,false);
            var release=Path.Combine(p.Game,"release_info.json");
            try {if(File.Exists(release))c.GameVersion=Data.Read(release).Str("version");}catch(Exception e){c.Errors.Add(e.Message);}
        }
        if(Directory.Exists(p.Workshop))c.Scan(p.Workshop,p.Workshop,true);
        else if(!String.IsNullOrEmpty(p.Workshop)) c.Errors.Add("未找到工坊目录 · "+p.Workshop);
        c.WorkshopUpdates(p);
        if(native)c.ReadNative(NativeOrder.SteamRoot);
        foreach(var m in c.All)m.Decorate(p);
        c.Check();return c;
    }
}
}
