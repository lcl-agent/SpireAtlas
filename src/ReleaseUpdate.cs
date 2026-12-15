using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Security.Cryptography;
namespace Spire {
// Only the official stable tag is read from the API. Never follow links supplied by a manifest.
internal static class ReleaseUpdate {
    const string Site="https://github.com/lcl-agent/SpireAtlas/releases/";
    internal const string Latest=Site+"latest";
    // Legacy Framework builds default to SSL3/TLS1.0, which GitHub rejects.
    internal static HttpWebRequest Request(string url){
        ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
        return (HttpWebRequest)WebRequest.Create(url);
    }
    static byte[] Get(string url,int limit){
        var req=ReleaseUpdate.Request(url);
        req.UserAgent="SpireAtlas/"+Product.Version;
        req.Timeout=15000;req.ReadWriteTimeout=15000;
        using(var response=req.GetResponse())
        using(var stream=response.GetResponseStream())
        using(var buffer=new MemoryStream()){
            if(response.ResponseUri.Scheme!="https")throw new InvalidDataException();
            var bytes=new byte[32768];int read;
            while((read=stream.Read(bytes,0,bytes.Length))>0){
                if(buffer.Length+read>limit)throw new InvalidDataException();
                buffer.Write(bytes,0,read);
            }
            return buffer.ToArray();
        }
    }
    internal static string Parse(string json){
        var row=Data.Json().Deserialize<Dictionary<string,object>>(json);
        string tag=row.Str("tag_name");
        if(!Regex.IsMatch(tag,@"\Av[0-9]{1,6}\.[0-9]{1,6}\.[0-9]{1,6}\z")||
           !false.Equals(row["draft"])||!false.Equals(row["prerelease"]))throw new InvalidDataException("无法确认正式版本。");
        return tag.Substring(1);
    }
    internal static string Check(){
        return Parse(Encoding.UTF8.GetString(Get("https://api.github.com/repos/lcl-agent/SpireAtlas/releases/latest",1048576)));
    }
    internal static bool Verify(string sums,string file,byte[] bytes){
        var matches=sums.Split('\n').Select(x=>x.TrimEnd('\r')).Where(x=>x.EndsWith("  "+file,StringComparison.Ordinal)).ToList();
        using(var sha=SHA256.Create())
            return matches.Count==1&&bytes.Length>0&&Data.Same(matches[0],BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","")+"  "+file);
    }
    internal static string Download(string home,string version,bool portable){
        if(!Regex.IsMatch(version,@"\A[0-9]{1,6}\.[0-9]{1,6}\.[0-9]{1,6}\z"))throw new InvalidDataException();
        var url=Site+"download/v"+version+"/";
        var file="SpireAtlas-"+version+(portable?"-Portable.zip":"-Setup.exe");
        var sums=Encoding.ASCII.GetString(Get(url+"SHA256SUMS.txt",16384));
        var data=Get(url+file,33554432);
        if(!Verify(sums,file,data))throw new InvalidDataException("下载校验失败，未保存文件。");
        string root=Path.Combine(home,"updates");
        Directory.CreateDirectory(root);
        if(Data.Link(root))throw new IOException("更新目录为链接。");
        string folder=Path.Combine(root,Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        using(var s=new FileStream(Path.Combine(folder,file),FileMode.CreateNew,FileAccess.Write))s.Write(data,0,data.Length);
        return folder;
    }
}
public partial class Manager {
    bool updating;
    void UpdateOptions(){
        var toggle=p.CheckUpdates?"关闭启动检查":"开启启动检查";
        var a=Pick("管理器更新",new[]{"立即检查",toggle,"打开发布页"},
            "当前版本 "+Product.Version+"    ·    启动检查已"+(p.CheckUpdates?"开启":"关闭")+
            "\n检查时仅向 GitHub 查询正式版，不上传模组清单。下载需确认，不会自动执行。");
        if(a==toggle){p.CheckUpdates=!p.CheckUpdates;Save();Draw("启动检查已"+(p.CheckUpdates?"开启":"关闭"));}
        if(a=="打开发布页")Open(ReleaseUpdate.Latest);
        if(a=="立即检查")CheckRelease(false);
    }
    async void CheckRelease(bool background){
        if(updating||readOnly)return;
        updating=true;
        try{
            if(!background)Draw("正在查询正式版…");
            string v=await Task.Run(()=>ReleaseUpdate.Check());
            if(closed)return;
            if(ModVersion.Compare(v,Product.Version)>0){
                if(background){
                    if(p.CheckUpdates&&!Busy&&noticeAction==null&&!File.Exists(tx.Pending)&&UpdateCount==0&&!All.Any(m=>m.Drift))
                        ShowNotice("尖塔万象 "+v+" 已发布","查看更新",()=>DownloadRelease(v));
                }else{Draw();DownloadRelease(v);}
            }else if(!background)Draw("当前版本已是最新    ·    "+Product.Version);
        }catch(Exception){if(!closed&&!background)ShowNotice("未能获取正式版本，请检查网络或稍后重试。","查看发布页",()=>Open(ReleaseUpdate.Latest));}
        finally{updating=false;}
    }
    bool downloading;
    async void DownloadRelease(string v){
        if(downloading||readOnly)return;
        var a=Pick("尖塔万象 "+v,new[]{"下载安装包","下载便携版","查看更新说明"},"下载后将核对同一发布页的 SHA-256。安装包未签名，请退出管理器后手动更新。");
        if(a==null)return;
        if(a=="查看更新说明"){Open(ReleaseUpdate.Latest);return;}
        downloading=true;
        try{
            Draw("正在下载并校验 "+v+"…");
            string folder=await Task.Run(()=>ReleaseUpdate.Download(home,v,a=="下载便携版"));
            if(!closed){Draw("SHA-256 校验通过，已保存至数据目录的 updates 文件夹");Open(folder);}
        }catch(Exception e){if(!closed)ShowNotice("更新下载失败 · "+e.Message,"查看发布页",()=>Open(ReleaseUpdate.Latest));}
        finally{downloading=false;}
    }
}
}
