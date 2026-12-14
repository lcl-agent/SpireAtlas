using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Threading;
namespace Spire {
// Read only the pack directory. Never extract or execute a resource.
internal sealed class ResourceScan {
    internal sealed class Hit {
        internal Mod Owner;internal string Digest,Raw;
    }
    internal int Packs,Paths,WithoutPack,Identical;
    internal readonly List<string> Skipped=new List<string>();
    internal readonly List<string> Metadata=new List<string>();
    internal readonly List<string> Conflicts=new List<string>();
    internal sealed class Overlap {
        internal readonly List<Mod> Mods=new List<Mod>();
        internal readonly List<string> Paths=new List<string>();
        internal int Different,Unknown;
        internal string Title(){
            var names=Mods.Select(m=>m.Name).ToList();
            return Paths.Count+" 条  ·  "+string.Join(" / ",names.Take(2))+(names.Count>2?" 等 "+names.Count+" 项":"");
        }
    }
    internal readonly List<Overlap> Groups=new List<Overlap>();
    const int MaxPaths=240000;
    static readonly UTF8Encoding Strict=new UTF8Encoding(false,true);
    static InvalidDataException Invalid(){return new InvalidDataException("索引损坏、加密或格式不支持");}
    internal static Dictionary<string,string> Index(Stream stream,CancellationToken token){
        var result=new Dictionary<string,string>(StringComparer.Ordinal);
        using(var r=new BinaryReader(stream,Strict,true)){
            if(r.ReadUInt32()!=0x43504447)throw Invalid();
            int version=r.ReadInt32();if(version!=2&&version!=3)throw Invalid();
            stream.Position=20;var flags=r.ReadUInt32();
            if((flags&1)!=0)throw Invalid();
            ulong start=r.ReadUInt64();
            long dir=version==3?r.ReadInt64():96;
            if(dir<96||dir>stream.Length-4||start>(ulong)stream.Length)throw Invalid();
            stream.Position=dir;
            int count=r.ReadInt32();if(count<0||count>80000)throw Invalid();
            for(int i=0;i<count;i++){
                token.ThrowIfCancellationRequested();
                int n=r.ReadInt32();
                if(n<=0||n>4096||stream.Position+n+36>stream.Length||stream.Position-dir>16777216)throw Invalid();
                string path=Strict.GetString(r.ReadBytes(n)).TrimEnd('\0').Replace('\\','/');
                if(path.StartsWith("res://",StringComparison.Ordinal))path=path.Substring(6);
                ulong offset=r.ReadUInt64(),size=r.ReadUInt64();
                byte[] hash=r.ReadBytes(16);var entryFlags=r.ReadUInt32();
                if((entryFlags&2)!=0)continue;
                ulong max=(ulong)stream.Length-start;
                if(offset>max||size>max-offset||path==""||path.Any(char.IsControl))throw Invalid();
                if(path.StartsWith(".godot/editor/",StringComparison.Ordinal)||path=="project.godot")continue;
                if(result.ContainsKey(path))throw Invalid();
                result.Add(path,hash.All(x=>x==0)?null:BitConverter.ToString(hash)+"/"+size);
            }
        }
        return result;
    }
    internal static string Pack(Mod m){
        if(Data.Link(m.File)||Data.Hash(m.File)!=m.Hash)throw new IOException("清单已变化");
        return PackPath(m,Data.Read(m.File));
    }
    internal static string Stamp(string path){
        if(path==null)return "";
        var f=new FileInfo(path);
        return f.Length+"/"+f.LastWriteTimeUtc.Ticks;
    }
    internal static string PackPath(Mod m,Dictionary<string,object> data){
        object flag;
        if(data.TryGetValue("has_pck",out flag)&&false.Equals(flag))return null;
        string name=data.Str("pck_name");
        if(string.IsNullOrEmpty(name))name=m.Id;
        if(name.IndexOfAny(Path.GetInvalidFileNameChars())>=0||name=="."||name=="..")throw Invalid();
        if(!name.EndsWith(".pck",StringComparison.OrdinalIgnoreCase))name+=".pck";
        var path=Path.Combine(Path.GetDirectoryName(m.File),name);
        if(!File.Exists(path)&&!true.Equals(flag)&&data.Str("pck_name")=="")return null;
        if(!File.Exists(path)||Data.Link(path))throw new IOException("找不到可读取的 PCK");
        return path;
    }
    internal static ResourceScan Run(IEnumerable<Mod> mods,CancellationToken token){
        var scan=new ResourceScan();
        var paths=new Dictionary<string,List<Hit>>(StringComparer.Ordinal);
        foreach(var m in mods){
            token.ThrowIfCancellationRequested();
            try{
                string file=Pack(m);
                if(file==null){scan.WithoutPack++;continue;}
                Dictionary<string,string> index;
                using(var s=File.OpenRead(file))index=Index(s,token);
                if(m.PackStamp!=""&&Stamp(file)!=m.PackStamp)throw new IOException("资源包已变化，请刷新");
                if(scan.Paths+index.Count>MaxPaths)throw new InvalidDataException("已达扫描上限");
                scan.Packs++;scan.Paths+=index.Count;
                foreach(var pair in index){
                    List<Hit> owners;
                    string key=ResourceProfile.Logical(pair.Key);
                    if(!paths.TryGetValue(key,out owners))paths.Add(key,owners=new List<Hit>());
                    owners.Add(new Hit{Owner=m,Digest=pair.Value,Raw=pair.Key});
                }
            }catch(OperationCanceledException){throw;}
            catch(Exception e){scan.Skipped.Add(m.Name+" · "+(e is IOException||e is InvalidDataException?e.Message:"无法读取清单或索引"));}
        }
        var groups=new Dictionary<string,Overlap>();
        var ownerIds=new Dictionary<Mod,int>();
        foreach(var p in paths.Where(k=>k.Value.Count>1).OrderBy(x=>x.Key,StringComparer.Ordinal)){
            token.ThrowIfCancellationRequested();
            var modsHere=p.Value.Select(v=>v.Owner).Distinct().ToList();
            if(modsHere.Count<2)continue;
            bool differentForms=p.Value.Select(v=>v.Raw).Distinct().Skip(1).Any();
            bool indirect=differentForms||p.Value[0].Raw!=p.Key;
            var hashes=p.Value.Select(v=>v.Digest).Distinct().ToArray();
            if(!differentForms&&hashes.Length==1&&hashes[0]!=null){scan.Identical++;continue;}
            bool different=!indirect&&hashes.Count(x=>x!=null)>1;
            string note=indirect?"导入路径重合":different?"摘要不同":"摘要不足";
            var group=p.Key=="project.binary"||p.Key==".godot/uid_cache.bin"?scan.Metadata:scan.Conflicts;
            group.Add(note+" · "+p.Key+"\n"+string.Join("  /  ",modsHere.Select(v=>v.Name)));
            if(group==scan.Metadata)continue;
            foreach(var m in modsHere)if(!ownerIds.ContainsKey(m))ownerIds[m]=ownerIds.Count;
            string id=string.Join("/",modsHere.Select(m=>ownerIds[m]));
            Overlap related;
            if(!groups.TryGetValue(id,out related)){
                related=new Overlap();related.Mods.AddRange(modsHere);groups.Add(id,related);scan.Groups.Add(related);
            }
            related.Paths.Add(note+" · "+p.Key);
            if(different)related.Different++;else related.Unknown++;
        }
        return scan;
    }
    internal string Summary(bool list=true){
        return Packs+" 个资源包 · "+Paths+" 条索引 · "+Conflicts.Count+" 条潜在覆盖\n"+
            "同路径且摘要一致 "+Identical+" 条，未声明资源包 "+WithoutPack+" 项，未能检查 "+Skipped.Count+" 项。\n\n"+
            "只检查计划启用的 PCK 索引。导入映射按逻辑路径核对，摘要一致也只代表对应索引记录一致。不能判定实际画面或代码冲突。"+
            (Skipped.Count==0?"":"\n\n未检查\n"+string.Join("\n",Skipped.Take(15)))+
            (!list||Conflicts.Count==0?"":"\n\n"+string.Join("\n\n",Conflicts.Take(50))+(Conflicts.Count>50?"\n\n仅显示前 50 条。":""))+
            (Metadata.Count==0?"":"\n\n引擎元数据（单独列出，不计入潜在覆盖）\n"+string.Join("\n\n",Metadata));
    }
}
}
