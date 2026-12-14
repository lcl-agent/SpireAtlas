using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections;
using System.Collections.Generic;
using System.Security.Cryptography;
namespace Spire {
using Map=Dictionary<string,object>;

// Keep the game's JSON intact. Only permute the original object spans in mod_list.
internal sealed partial class NativeOrder {
    internal sealed class Entry {
        internal string Id,Source,Raw;
        internal bool Enabled;
        internal int Slot;
        internal Mod Match;
        internal string Key {get{return Source+"/"+Id;}}
        internal string Name {get{return Match==null?Id:Match.Name;}}
        internal bool Active {get{return Enabled&&Match!=null&&Match.Original;}}
        internal string Origin {get{return Source=="mods_directory"?"本地":Source=="steam_workshop"?"创意工坊":Source;}}
    }
    internal readonly List<Entry> Saved=new List<Entry>();
    internal bool Enabled;
    readonly List<string> gaps=new List<string>();
    static readonly UTF8Encoding Utf8=new UTF8Encoding(false,true);
    byte[] original;
    string path;
    internal static string Locate(string steam){
        var files=Directory.Exists(steam)?Directory.GetDirectories(steam).Select(d=>Path.Combine(d,"settings.save")).Where(File.Exists).ToArray():new string[0];
        if(files.Length==0)throw new IOException("没有找到游戏设置。请先从 Steam 启动游戏，进入主菜单后正常退出。");
        if(files.Length!=1)throw new IOException("检测到多个 Steam 账号的设置，无法确定当前账号。未修改任何顺序。");
        return files[0];
    }
    static void Safe(string file){
        if(Data.Link(file)||Data.Link(Path.GetDirectoryName(file)))throw new IOException("设置路径是链接，已停止操作。");
        if(new FileInfo(file).Length>8388608)throw new IOException("游戏设置文件过大，请先核对。");
    }
    // The serializer validates structure. This small scanner preserves whitespace,
    // escapes, unknown fields, numeric precision and the original UTF-8 BOM.
    sealed class Cursor {
        string s;internal int pos;
        internal Cursor(string text){s=text;pos=text.StartsWith("\uFEFF",StringComparison.Ordinal)?1:0;}
        internal char Peek(){
            while(pos<s.Length&&char.IsWhiteSpace(s[pos]))pos++;
            if(pos>=s.Length)throw Bad();
            return s[pos];
        }
        internal void Take(char c){if(Peek()!=c)throw Bad();pos++;}
        void Skip(){
            char c=Peek();pos++;
            if(c=='"'){
                while(pos<s.Length){char n=s[pos++];if(n=='"')return;if(n=='\\')pos++;}
                throw Bad();
            }
            if(c=='{'||c=='['){
                char close=c=='{'?'}':']';
                while(Peek()!=close){
                    if(c=='{'){Skip();Take(':');}
                    Skip();if(Peek()!=close)Take(',');
                }pos++;return;
            }
            while(pos<s.Length&&",}] \r\n\t".IndexOf(s[pos])<0)pos++;
        }
        internal void Field(string key){
            Take('{');int found=-1;
            while(Peek()!='}'){
                if(Peek()!='"')throw Bad();
                int i=pos;Skip();string name=Data.Json().Deserialize<string>(s.Substring(i,pos-i));Take(':');
                if(name==key){if(found>=0)throw Bad();found=pos;}
                Skip();if(Peek()!='}')Take(',');
            }
            if(found<0)throw Bad();pos=found;
        }
        internal string Item(){if(Peek()!='{')throw Bad();int i=pos;Skip();return s.Substring(i,pos-i);}
    }
    static InvalidDataException Bad(){return new InvalidDataException("游戏的模组列表格式异常或存在重复记录。请先在游戏内核对，再正常退出。");}
    internal static NativeOrder Read(string path){
        Safe(path);return Parse(path,File.ReadAllBytes(path));
    }
    static NativeOrder Parse(string path,byte[] bytes){
        string text=Utf8.GetString(bytes);
        var root=Data.Json().Deserialize<Map>(text.TrimStart('\uFEFF'));
        object value;
        if(root==null||!root.TryGetValue("mod_settings",out value)||!(value is Map))throw Bad();
        var cfg=(Map)value;
        if(!cfg.TryGetValue("mod_list",out value)||!(value is IList))throw Bad();
        var items=(IList)value;
        var doc=new NativeOrder{path=path,original=bytes,Enabled=!cfg.ContainsKey("mods_enabled")||true.Equals(cfg["mods_enabled"])};
        var cursor=new Cursor(text);
        cursor.Field("mod_settings");cursor.Field("mod_list");cursor.Take('[');
        var keys=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int end=0;
        foreach(object obj in items){
            var item=obj as Map;
            if(item==null||string.IsNullOrWhiteSpace(item.Str("id"))||string.IsNullOrWhiteSpace(item.Str("source"))||
                (item.ContainsKey("is_enabled")&&!(item["is_enabled"] is bool)))throw Bad();
            if(doc.Saved.Count>0)cursor.Take(',');
            cursor.Peek();doc.gaps.Add(text.Substring(end,cursor.pos-end));
            var row=new Entry{Id=item.Str("id"),Source=item.Str("source"),Enabled=!false.Equals(item.ContainsKey("is_enabled")?item["is_enabled"]:null),
                Slot=doc.Saved.Count,Raw=cursor.Item()};
            if(!keys.Add(row.Key))throw Bad();
            doc.Saved.Add(row);end=cursor.pos;
        }
        cursor.Peek();doc.listEnd=cursor.pos;
        cursor.Take(']');doc.gaps.Add(text.Substring(end));return doc;
    }
    internal byte[] Render(IList<Entry> rows){
        if(rows.Count!=Saved.Count||rows.Distinct().Count()!=rows.Count||Saved.Except(rows).Any())throw Bad();
        var s=new StringBuilder();
        for(int i=0;i<rows.Count;i++)s.Append(gaps[i]).Append(rows[i].Raw);
        return Utf8.GetBytes(s.Append(gaps.Last()).ToString());
    }
    internal string Backup(string home){
        using(var hash=SHA256.Create()){
            string key=BitConverter.ToString(hash.ComputeHash(Utf8.GetBytes(path.ToUpperInvariant())),0,10).Replace("-","");
            return Path.Combine(home,"load-order-"+key+".bak");
        }
    }
    internal List<Entry> Previous(string home){
        var prior=Read(Backup(home)).Saved;
        var current=Saved.ToDictionary(x=>x.Key,StringComparer.OrdinalIgnoreCase);
        if(prior.Count!=current.Count||prior.Any(x=>!current.ContainsKey(x.Key)))throw new IOException("模组列表已变化，不能套用上次顺序。当前设置保持不变。");
        return prior.Select(x=>current[x.Key]).ToList();
    }
    internal void Save(string home,List<Entry> rows,Action check){
        check();Safe(path);
        byte[] bytes=Render(rows);
        if(!Parse(path,bytes).Saved.Select(x=>x.Raw).SequenceEqual(rows.Select(x=>x.Raw)))throw Bad();
        Replace(bytes,Backup(home),check);
    }
    void Replace(byte[] bytes,string backup,Action check){
        if(bytes.SequenceEqual(original))return;
        string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        if(File.Exists(backup)&&Data.Link(backup))throw new IOException("备份路径异常。");
        try{
            using(var f=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                f.Write(bytes,0,bytes.Length);f.Flush(true);
            }
            check();Safe(path);
            using(var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete)){
                if(f.Length!=original.Length||!File.ReadAllBytes(path).SequenceEqual(original))
                    throw new IOException("游戏设置已被修改，请重新读取，核对后再保存。");
                File.Replace(temp,path,backup);
            }
        }finally{if(File.Exists(temp))File.Delete(temp);}
        if(!File.ReadAllBytes(path).SequenceEqual(bytes))throw new IOException("保存后设置又发生变化，请重新读取并核对。");
    }
}

internal sealed class OrderPlan {
    internal readonly NativeOrder Doc;
    internal List<NativeOrder.Entry> Rows;
    internal readonly List<Mod> Unlisted;
    internal readonly Dictionary<NativeOrder.Entry,List<NativeOrder.Entry>> Parents=new Dictionary<NativeOrder.Entry,List<NativeOrder.Entry>>();
    internal readonly List<string> Warnings=new List<string>();
    internal readonly Dictionary<string,int> Actual=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
    internal string Block="";
    readonly List<List<NativeOrder.Entry>> undo=new List<List<NativeOrder.Entry>>(),redo=new List<List<NativeOrder.Entry>>();
    internal bool CanUndo {get{return undo.Count>0;}}
    internal bool CanRedo {get{return redo.Count>0;}}
    internal int Changed {get{return Rows.Where((r,i)=>i!=r.Slot).Count();}}
    internal OrderPlan(NativeOrder doc,List<Mod> mods,Session log){
        Doc=doc;Rows=doc.Saved.ToList();
        if(log.Complete)for(int i=0;i<log.Order.Count;i++)Actual[log.Order[i]]=i+1;
        foreach(var r in Rows){
            var matches=mods.Where(x=>Data.Same(x.Id,r.Id)&&r.Source==(x.Workshop==""?"mods_directory":"steam_workshop")).ToList();
            var on=matches.Where(x=>x.Original).ToList();
            if(on.Count>1||matches.Any(x=>x.Pair))Block="请先在「需要处理」解决重复清单 · "+r.Id;
            r.Match=on.FirstOrDefault()??matches.FirstOrDefault();
            Parents[r]=new List<NativeOrder.Entry>();
        }
        Unlisted=mods.Where(x=>x.Original&&!Rows.Any(r=>r.Match==x)).ToList();
        foreach(var r in Rows.Where(x=>x.Active)){
            if(Rows.Any(x=>x!=r&&x.Active&&Data.Same(x.Id,r.Id)))Block="同一 ID 有多个启用来源，请先核对 · "+r.Id;
            foreach(var need in r.Match.Needs){
                var parent=Rows.FirstOrDefault(x=>x.Active&&Data.Same(x.Id,need.Id));
                if(parent==null){Warnings.Add(r.Name+" 缺少已启用的前置 "+need.Id);continue;}
                if(Catalog.Older(parent.Match.Version,need.Min))Warnings.Add(need.Id+" 需要 ≥ "+need.Min);
                Parents[r].Add(parent);
            }
        }
        if(!doc.Enabled)Warnings.Add("游戏内模组总开关已关闭。");
        if(Rows.Count<2)Block="游戏至少记录两个模组后才能调整顺序。";
    }
    // This is an optional order suggestion, separate from the dependency graph.
    internal NativeOrder.Entry Switcher(){
        var controllers=Rows.Where(x=>x.Active&&SkinIntegration.Selector(x.Match)).ToList();
        if(controllers.Count!=1||!SkinIntegration.Primary(controllers[0].Match)||
            Unlisted.Any(SkinIntegration.Selector))return null;
        return controllers[0];
    }
    internal List<NativeOrder.Entry> EarlySkins(Func<Mod,bool> target){
        var tool=Switcher();
        if(tool==null)return new List<NativeOrder.Entry>();
        return Rows.TakeWhile(x=>x!=tool).Where(x=>x.Active&&SkinIntegration.Eligible(x.Match)&&target(x.Match)).ToList();
    }
    internal void PrioritizeSwitcher(Func<Mod,bool> target){
        var tool=Switcher();var early=EarlySkins(target);
        if(tool==null||early.Count==0)return;
        if(!Doc.Enabled||Block!=""||Conflicts().Count!=0||Warnings.Count>0)
            throw new IOException("请先核对模组开关、前置与版本。");
        var first=Rows.IndexOf(early[0]);
        if(Parents[tool].Any(row=>Rows.IndexOf(row)>=first))
            throw new IOException("提前切换器会越过它的前置，请先手动核对。");
        Move(tool,first);
    }
    internal List<string> Conflicts(){
        var result=new List<string>();
        var done=new HashSet<NativeOrder.Entry>();
        foreach(var r in Rows){
            foreach(var parent in Parents[r])if(!done.Contains(parent))result.Add(parent.Name+" 应先于 "+r.Name);
            done.Add(r);
        }
        return result;
    }
    internal void Set(List<NativeOrder.Entry> next){
        if(next.SequenceEqual(Rows))return;
        undo.Add(Rows);if(undo.Count>60)undo.RemoveAt(0);redo.Clear();Rows=next;
    }
    internal void Move(NativeOrder.Entry row,int index){
        var next=Rows.ToList();if(!next.Remove(row))return;
        next.Insert(Math.Max(0,Math.Min(index,next.Count)),row);Set(next);
    }
    internal void Step(bool back){
        var from=back?undo:redo;if(from.Count==0)return;
        (back?redo:undo).Add(Rows);Rows=from.Last();from.RemoveAt(from.Count-1);
    }
    internal bool Fix(){
        var result=new List<NativeOrder.Entry>();
        var seen=new HashSet<NativeOrder.Entry>();
        var pending=new HashSet<NativeOrder.Entry>();
        foreach(var r in Rows)if(!Visit(r,seen,pending,result))return false;
        Set(result);return true;
    }
    bool Visit(NativeOrder.Entry r,HashSet<NativeOrder.Entry> seen,HashSet<NativeOrder.Entry> pending,List<NativeOrder.Entry> result){
        if(seen.Contains(r))return true;
        if(!pending.Add(r))return false;
        foreach(var parent in Parents[r])if(!Visit(parent,seen,pending,result))return false;
        pending.Remove(r);seen.Add(r);result.Add(r);return true;
    }
}
}
