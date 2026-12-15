using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Collections;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
namespace Spire {
internal sealed class LocalPackage {
    internal string Name,Digest;
    internal static LocalPackage Find(Dictionary<string,object> obj){
        object items;
        if(!obj.TryGetValue("assets",out items)||!(items is IEnumerable))return null;
        var zips=((IEnumerable)items).OfType<Dictionary<string,object>>()
            .Where(a=>a.Str("name").EndsWith(".zip",StringComparison.OrdinalIgnoreCase)).ToList();
        if(zips.Count!=1)return null;
        string name=zips[0].Str("name"),hash=zips[0].Str("digest");
        if(!Regex.IsMatch(name,@"\A[A-Za-z0-9._-]{1,150}\.zip\z")||!Regex.IsMatch(hash,@"\Asha256:[a-fA-F0-9]{64}\z"))return null;
        return new LocalPackage{Name=name,Digest=hash.Substring(7)};
    }
    internal static string Prefix(string repo,string name){
        if(repo=="hjhxe/spire-review-ingame"&&name.StartsWith("SpireReview-InGame-"))return "SpireReviewInGame/SpireReviewInGame/";
        if(repo=="YuuLuo/spire-advisor"&&name.StartsWith("SpireAdvisor-"))return Path.GetFileNameWithoutExtension(name)+"/mod/SpireAdvisor/";
        return null;
    }
    internal void Download(string repo,string tag,string file){
        if(Prefix(repo,Name)==null||ModVersion.Compare(tag,tag)!=0)throw new InvalidDataException();
        var req=ReleaseUpdate.Request("https://github.com/"+repo+"/releases/download/"+Uri.EscapeDataString(tag)+"/"+Name);
        req.UserAgent="SpireAtlas/"+Product.Version;
        req.Timeout=90000;req.ReadWriteTimeout=30000;
        using(var res=req.GetResponse())
        using(var input=res.GetResponseStream())
        using(var output=File.Open(file,FileMode.CreateNew,FileAccess.Write)){
            if(res.ResponseUri.Scheme!="https")throw new InvalidDataException();
            Copy(input,output,134217728);
        }
    }
    static long Copy(Stream input,Stream output,long remaining){
        byte[] buf=new byte[65536];int n;
        while((n=input.Read(buf,0,buf.Length))>0){
            remaining-=n;if(remaining<0)throw new IOException("更新包过大。");
            output.Write(buf,0,n);
        }
        return remaining;
    }
    internal void Extract(string zip,string folder,string prefix){
        using(var stream=File.OpenRead(zip)){
            using(var sha=System.Security.Cryptography.SHA256.Create())
                if(!Data.Same(BitConverter.ToString(sha.ComputeHash(stream)).Replace("-",""),Digest))throw new IOException("更新包校验失败。");
            stream.Position=0;
            using(var archive=new ZipArchive(stream,ZipArchiveMode.Read)){
                long left=536870912;
                if(prefix==null||archive.Entries.Count>12000)throw new InvalidDataException();
                foreach(var e in archive.Entries){
                    string path=e.FullName.Replace('\\','/');
                    if(!path.StartsWith(prefix,StringComparison.Ordinal)||path.EndsWith("/"))continue;
                    var relative=path.Substring(prefix.Length);
                    if(relative.Split('/').Any(x=>x.Length==0||x.EndsWith(".")||x.EndsWith(" ")||x.IndexOfAny(Path.GetInvalidFileNameChars())>=0||
                       Regex.IsMatch(x,@"^(CON|AUX|NUL|PRN|COM\d|LPT\d)(\.|$)",RegexOptions.IgnoreCase)))throw new InvalidDataException();
                    var dest=Path.GetFullPath(Path.Combine(folder,relative));
                    if(!Data.Under(dest,folder))throw new InvalidDataException();
                    Directory.CreateDirectory(Path.GetDirectoryName(dest));
                    using(var input=e.Open())
                    using(var output=File.Open(dest,FileMode.CreateNew,FileAccess.Write))left=Copy(input,output,left);
                }
            }
        }
    }
}
internal sealed partial class VersionVault {
    internal void Install(LocalPackage package,string repo,string tag,string zip){
        Check();Data.RequireClosed();
        if(LocalSource.Known(mod)!=repo||!(ModVersion.Compare(tag,mod.Version)>0))throw new IOException("来源或版本不匹配。");
        var stage=Reserve();
        package.Extract(zip,stage,LocalPackage.Prefix(repo,package.Name));
        var next=Single(stage);
        if(next.Author!=mod.Author||ModVersion.Compare(tag,next.Version)!=0||!File.Exists(Path.Combine(stage,mod.Id+".dll")))
            throw new IOException("更新包作者、版本或文件不匹配。");
        var config=mod.Id+".config.json";
        var old=Path.Combine(active,config);
        if(File.Exists(old)){NoLink(old);File.Copy(old,Path.Combine(stage,config),true);}
        if(next.FileOff!=mod.FileOff)File.Move(next.File,mod.FileOff?next.Key+".off":next.Key);
        Swap(stage);
    }
}
public partial class Manager {
    async void InstallLocal(Window owner,Mod m,LocalSource source,LocalRelease release){
        if(installing||localChecking||readOnly||!All.Contains(m)||AmbiguousLocal(m))return;
        if(ToApply.Count!=0||File.Exists(tx.Pending)){Dialog("暂不能更新","先处理待应用项。",null,null,null,owner);return;}
        if(Dialog("更新 "+m.Name,m.Version+" → "+release.Tag+"\nGitHub · "+source.Repo+"\n\n请先退出游戏。将校验 ZIP 并替换独立模组目录，保留启停状态和同名配置。旧目录可从「版本备份与恢复」找回。请先核对游戏和前置版本。",null,"下载并更新",null,owner)==null)return;
        var file=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N")+".zip");
        installing=true;owner.IsEnabled=false;
        try{
            Data.RequireClosed();
            var vault=new VersionVault(p.Game,m);
            await Task.Run(()=>{release.Package.Download(source.Repo,release.Tag,file);vault.Install(release.Package,source.Repo,release.Tag,file);});
        }catch(Exception ex){
            owner.IsEnabled=true;
            Dialog("更新未完成",ex.Message,null,null,null,owner);return;
        }finally{
            installing=false;owner.IsEnabled=true;
            try{File.Delete(file);}catch(IOException){}catch(UnauthorizedAccessException){}
        }
        owner.Close();Reload();Draw("已更新 "+m.Name+" · "+release.Tag+"，旧版已备份");
    }
}
}

