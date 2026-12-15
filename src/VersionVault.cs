using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;

namespace Spire {
// The only replaceable unit is an entire local, dedicated mods/<package> directory.
// All paths are derived from the current selection and fresh GUIDs, never from backup metadata.
internal sealed partial class VersionVault {
    internal readonly string Root;
    readonly string game,mods,active;
    readonly Mod mod;
    internal VersionVault(string path,Mod m){
        game=Path.GetFullPath(path).TrimEnd('\\');
        mods=Path.Combine(game,"mods");Root=Path.Combine(game,"SpireAtlas-Backups");
        active=Path.GetDirectoryName(Path.GetFullPath(m.File));mod=m;
        if(m.Workshop!=""||m.Pair||!Data.Same(Path.GetDirectoryName(active),mods)||!File.Exists(Path.Combine(game,"SlayTheSpire2.exe")))
            throw new IOException("仅支持 mods 下独立文件夹内的单个本地模组。");
        Check();
    }
    static void NoLink(string path){
        if(Data.Link(path))throw new IOException("目录包含链接，未执行版本切换。");
    }
    void Check(){
        NoLink(game);NoLink(mods);NoLink(active);NoLink(mod.File);
        if(Directory.Exists(Root))NoLink(Root);
        if(Data.Hash(mod.File)!=mod.Hash)throw new IOException("清单已变化，请刷新后重试。");
    }
    Mod Single(string folder){
        var cat=new Catalog();cat.Scan(folder,folder,false);
        if(cat.Errors.Count!=0||cat.All.Count!=1||!Data.Same(cat.All[0].Id,mod.Id)||cat.All[0].Pair||
           !Data.Same(Path.GetFileName(cat.All[0].Key),Path.GetFileName(mod.Key))||
           !Data.Same(Path.GetDirectoryName(cat.All[0].File),folder))
            throw new IOException("需使用独立目录、相同 ID 和同名清单，不能混有其他模组或异常文件。");
        return cat.All[0];
    }
    sealed class Tree {
        int count;long length;
        readonly StringBuilder index=new StringBuilder();
        void Walk(string source,string dest,string relative,int depth){
            NoLink(source);
            if(depth>32)throw new IOException("目录层级过深。");
            foreach(var path in Directory.EnumerateFileSystemEntries(source).OrderBy(x=>x,StringComparer.Ordinal)){
                NoLink(path);
                if(++count>12000)throw new IOException("单次备份最多 12000 个文件及目录。");
                string name=Path.GetFileName(path),key=relative+name;
                var copy=dest==null?null:Path.Combine(dest,name);
                if(Directory.Exists(path)){
                    index.AppendLine(key+"/");
                    if(copy!=null)Directory.CreateDirectory(copy);
                    Walk(path,copy,key+"/",depth+1);
                }else{
                    length+=new FileInfo(path).Length;
                    if(length>2147483648L)throw new IOException("单次备份最大 2 GB。");
                    index.AppendLine(key+"\t"+Data.Hash(path));
                    if(copy!=null)File.Copy(path,copy,false);
                }
            }
        }
        internal static string Digest(string folder,string copy=null){
            var tree=new Tree();
            tree.Walk(folder,copy,"",0);
            using(var sha=SHA256.Create())return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(tree.index.ToString())));
        }
    }
    internal sealed class Record {public string Id,Version,Folder,Time,Digest;}
    internal Dictionary<string,Record> History(){
        var result=new Dictionary<string,Record>();
        Check();if(!Directory.Exists(Root))return result;
        foreach(var d in Directory.EnumerateDirectories(Root)){
            Guid value;
            if(!Guid.TryParseExact(Path.GetFileName(d),"N",out value))continue;
            var file=Path.Combine(d,"record.json");
            if(Data.Link(d)||!File.Exists(file)||Data.Link(file)||new FileInfo(file).Length>8192||!Directory.Exists(Path.Combine(d,"package")))continue;
            var r=Data.Json().Deserialize<Record>(File.ReadAllText(file));
            if(r!=null&&Data.Same(r.Id,mod.Id)&&Data.Same(r.Folder,Path.GetFileName(active)))result.Add(d,r);
        }
        return result;
    }
    string Reserve(){
        Directory.CreateDirectory(Root);NoLink(Root);
        string folder=Path.Combine(Root,Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);NoLink(folder);return folder;
    }
    void Receipt(string folder,string digest){
        Data.Write(Path.Combine(folder,"record.json"),new Record{Id=mod.Id,Version=mod.Version,
            Time=DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),Folder=Path.GetFileName(active),Digest=digest});
    }
    internal string Backup(){
        Data.RequireClosed();Check();
        string folder=Reserve(),package=Path.Combine(folder,"package");
        Directory.CreateDirectory(package);
        var digest=Tree.Digest(active,package);
        if(Single(package).Hash!=mod.Hash||digest!=Tree.Digest(package)||digest!=Tree.Digest(active))
            throw new IOException("文件在复制中发生变化，未生成有效备份。");
        Data.RequireClosed();Receipt(folder,digest);return folder;
    }
    internal void Restore(string backup){
        Data.RequireClosed();
        Record r;
        if(!History().TryGetValue(backup,out r))throw new IOException("找不到匹配的版本备份。");
        var source=Path.Combine(backup,"package");
        var stage=Reserve();
        if(Tree.Digest(source,stage)!=r.Digest||Tree.Digest(stage)!=r.Digest)throw new IOException("备份文件已变化，未替换当前版本。");
        var next=Single(stage);
        if(next.Version!=r.Version)throw new IOException("版本记录不一致。");
        if(next.FileOff!=mod.FileOff)File.Move(next.File,mod.FileOff?next.Key+".off":next.Key);
        Swap(stage);
    }
    void Swap(string stage){
        var digest=Tree.Digest(active);Single(active);
        var previous=Reserve();Receipt(previous,digest);
        var keep=Path.Combine(previous,"package");
        Check();Data.RequireClosed();
        Directory.Move(active,keep);
        try{
            if(Tree.Digest(keep)!=digest)throw new IOException("当前目录刚刚发生变化，请重试。");
            Data.RequireClosed();Directory.Move(stage,active);
        }catch{
            try{Directory.Move(keep,active);}
            catch{throw new IOException("原目录无法自动移回，请保留并检查 "+keep);}
            throw;
        }
    }
}
public partial class Manager {
    async void VersionMenu(Mod m){
        if(readOnly||installing)return;
        if(ToApply.Count>0||File.Exists(tx.Pending)){Info("请先处理待应用项","完成或放弃当前开关计划后再管理版本。");return;}
        try{
            var vault=new VersionVault(p.Game,m);
            var records=vault.History().OrderByDescending(x=>x.Value.Time).ToList();
            var items=new List<string>{"备份当前版本"};
            items.AddRange(records.Select((pair,i)=>(i+1)+"  ·  恢复 "+pair.Value.Version+"    "+pair.Value.Time));
            if(Directory.Exists(vault.Root))items.Add("打开备份目录");
            var pick=Pick(m.Name+" · "+m.Version,items,"仅限独立本地模组。备份整个文件夹，包括模组内配置。恢复时先保留现有目录，保持当前开关。备份存放在游戏目录的 SpireAtlas-Backups 中，需自行清理。");
            if(pick==null)return;
            if(pick=="打开备份目录"){Open(vault.Root);return;}
            int index=items.IndexOf(pick)-1;
            if(index>=0&&!Confirm("确认恢复版本",m.Name+"    "+m.Version+" → "+records[index].Value.Version+
                "\n将替换整个模组文件夹，包括其中的设置。当前版本将自动保留。请确认备份来源可信。","备份并恢复"))return;
            if(!All.Contains(m)||ToApply.Count>0||File.Exists(tx.Pending)){Draw("列表已变化，请重新选择");return;}
            Data.RequireClosed();
            installing=true;win.IsEnabled=false;Draw("正在核对并备份文件…");
            try{
                await Task.Run(()=>{if(index<0)vault.Backup();else vault.Restore(records[index].Key);});
            }finally{win.IsEnabled=true;installing=false;}
            Reload();Draw(index<0?"已备份 "+m.Name+" "+m.Version:"已恢复版本，原目录已保留在版本备份中");
        }catch(Exception ex){ActionError(ex);}
    }
}
}
