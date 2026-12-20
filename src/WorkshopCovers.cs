using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;
using System.Windows.Controls;

namespace Spire {
using Map=Dictionary<string,object>;

// Workshop previews belong to a published item, not a manifest name, outfit or account.
internal static class WorkshopCovers {
    const string Api="https://api.steampowered.com/ISteamRemoteStorage/GetPublishedFileDetails/v1/";
    internal static bool ValidId(string id){
        ulong n;
        return id!=null&&Regex.IsMatch(id,@"\A[1-9][0-9]{0,19}\z")&&ulong.TryParse(id,out n);
    }
    internal static string CacheFile(string home,string id){
        if(!ValidId(id))throw new InvalidDataException();
        return Path.Combine(home,"workshop-previews",id+".jpg");
    }
    internal static bool Allowed(string url){
        Uri u;
        return Uri.TryCreate(url,UriKind.Absolute,out u)&&u.Scheme=="https"&&u.UserInfo==""&&u.IsDefaultPort&&
            (u.Host=="images.steamusercontent.com"||u.Host=="steamuserimages-a.akamaihd.net")&&
            u.AbsolutePath.StartsWith("/ugc/",StringComparison.Ordinal);
    }
    internal static Dictionary<string,string> Parse(string json,string[] ids){
        var links=new Dictionary<string,string>();
        var data=Data.Json().Deserialize<Map>(json);
        var response=data["response"] as Map;
        foreach(Map item in (IList)response["publishedfiledetails"]){
            string id=item.Str("publishedfileid"),url=item.Str("preview_url");
            if(ValidId(id)&&ids.Contains(id)&&item.ContainsKey("result")&&object.Equals(item["result"],1)&&
                item.ContainsKey("consumer_app_id")&&object.Equals(item["consumer_app_id"],2868840)&&Allowed(url))
                links[id]=url;
        }
        return links;
    }
    static byte[] Request(string url,string form,int limit,CancellationToken token){
        token.ThrowIfCancellationRequested();
        var req=ReleaseUpdate.Request(url);
        req.UserAgent="SpireAtlas/"+Product.Version;
        req.AllowAutoRedirect=false;req.Timeout=12000;req.ReadWriteTimeout=12000;
        using(token.Register(req.Abort)){
            if(form!=null){
                var bytes=Encoding.ASCII.GetBytes(form);
                req.Method="POST";req.ContentType="application/x-www-form-urlencoded";req.ContentLength=bytes.Length;
                using(var body=req.GetRequestStream())body.Write(bytes,0,bytes.Length);
            }
            using(var response=(HttpWebResponse)req.GetResponse()){
                if(response.StatusCode!=HttpStatusCode.OK||response.ContentLength>limit)throw new InvalidDataException();
                using(var input=response.GetResponseStream())
                using(var output=new MemoryStream()){
                    byte[] buf=new byte[32768];int n;
                    while((n=input.Read(buf,0,buf.Length))>0){
                        if(output.Length+n>limit)throw new InvalidDataException();
                        output.Write(buf,0,n);
                    }
                    return output.ToArray();
                }
            }
        }
    }
    internal static void Store(string home,string id,byte[] bytes){
        string target=CacheFile(home,id),dir=Path.GetDirectoryName(target);
        if(bytes.Length<8||bytes.Length>8388608||!(
            (bytes[0]==255&&bytes[1]==216&&bytes[2]==255)||
            (bytes[0]==137&&bytes[1]==80&&bytes[2]==78&&bytes[3]==71)||
            (bytes[0]==71&&bytes[1]==73&&bytes[2]==70)))throw new InvalidDataException();
        var encoder=new JpegBitmapEncoder{QualityLevel=90};
        using(var input=new MemoryStream(bytes))
            encoder.Frames.Add(BitmapFrame.Create(Manager.DecodeCover(input)));
        Directory.CreateDirectory(dir);
        if(Data.Link(dir)||File.Exists(target)&&Data.Link(target))throw new InvalidDataException();
        string temp=target+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            using(var output=new FileStream(temp,FileMode.CreateNew,FileAccess.Write))encoder.Save(output);
            if(File.Exists(target))File.Replace(temp,target,null);else File.Move(temp,target);
        }finally{if(File.Exists(temp))File.Delete(temp);}
    }
    internal static int Fetch(string home,string[] ids,CancellationToken token){
        ids=ids.Where(ValidId).Distinct().ToArray();
        int saved=0;
        for(int i=0;i<ids.Length;i+=20){
            var batch=ids.Skip(i).Take(20).ToArray();
            var form="itemcount="+batch.Length+string.Concat(batch.Select((id,k)=>"&publishedfileids%5B"+k+"%5D="+id));
            Dictionary<string,string> links;
            try{links=Parse(Encoding.UTF8.GetString(Request(Api,form,4194304,token)),batch);}
            catch(Exception){token.ThrowIfCancellationRequested();break;}
            Parallel.ForEach(links,new ParallelOptions{MaxDegreeOfParallelism=3,CancellationToken=token},pair=>{
                try{
                    var bytes=Request(pair.Value,null,8388608,token);
                    token.ThrowIfCancellationRequested();
                    Store(home,pair.Key,bytes);
                    Interlocked.Increment(ref saved);
                }catch(Exception){token.ThrowIfCancellationRequested();}
            });
        }
        return saved;
    }
}

public partial class Manager {
    CancellationTokenSource coverJob;
    readonly Dictionary<string,DateTime> coverAttempts=new Dictionary<string,DateTime>();
    int missingCovers;
    void CoverStatus(Panel box){
        if(p.OfflineCovers||readOnly)return;
        if(coverJob!=null)box.Children.Add(Wrap("正在从 Steam 补全封面…",Gold,12));
        else if(missingCovers>0)box.Children.Add(Wrap(missingCovers+" 个工坊项目的封面未更新，可按 F5 重试。",Muted,12));
    }
    IEnumerable<string> PendingCovers(Mod selected=null){
        var bodies=Heroes.SelectMany(Outfits).ToList();
        var grouped=new HashSet<Mod>(bodies.SelectMany(g=>g));
        var requested=selected==null
            ?bodies.Where(g=>!covers.ContainsKey(CoverKey(g))).Select(g=>g.First(IsBody))
                .Concat(assigned.Where(m=>!grouped.Contains(m)))
            :new[]{selected}.Where(m=>!bodies.Any(g=>g.Contains(m)&&covers.ContainsKey(CoverKey(g))));
        foreach(var m in requested){
            if(m.Pair||!WorkshopCovers.ValidId(m.Workshop))continue;
            DateTime retry;
            if(coverAttempts.TryGetValue(m.Workshop,out retry)&&retry>DateTime.UtcNow)continue;
            if(LocalPicture(m)!=null)continue;
            string file=WorkshopCovers.CacheFile(home,m.Workshop);
            if(File.GetLastWriteTimeUtc(file)>DateTime.UtcNow.AddDays(-7)&&CachedPicture(m)!=null){
                coverAttempts[m.Workshop]=File.GetLastWriteTimeUtc(file).AddDays(7);
                continue;
            }
            yield return m.Workshop;
        }
    }
    // Only fetch a library preview after an explicit selection has settled. Drawing the
    // initial library automatically selects a row and must not start a network request.
    Mod previewSelection;
    async void InspectWorkshopCover(){
        var selected=previewSelection=rows.SelectedItems.Count==1?Selected[0]:null;
        if(!useGameData||readOnly||p.OfflineCovers||selected==null||!WorkshopCovers.ValidId(selected.Workshop))return;
        await Task.Delay(350);
        if(!closed&&previewSelection==selected&&!IsDashboard&&rows.SelectedItems.Count==1&&Selected[0]==selected)EnsureWorkshopCovers(selected);
    }
    async void EnsureWorkshopCovers(Mod selected=null){
        if(closed||readOnly||!useGameData||!win.IsLoaded||p.OfflineCovers||coverJob!=null)return;
        if(selected==null&&!Editing&&section!="studio")return;
        string[] ids;
        try{ids=PendingCovers(selected).Distinct().ToArray();}catch(IOException){return;}catch(UnauthorizedAccessException){return;}
        if(ids.Length==0)return;
        foreach(string id in ids)coverAttempts[id]=DateTime.UtcNow.AddMinutes(10);
        var job=new CancellationTokenSource();
        coverJob=job;
        int saved=0;
        try{saved=await Task.Run(()=>WorkshopCovers.Fetch(home,ids,job.Token));}
        catch(OperationCanceledException){}
        catch(Exception){saved=0;}
        finally{coverJob=null;job.Dispose();}
        if(closed||p.OfflineCovers)return;
        if(selected==null)missingCovers=ids.Length-saved;
        if(Editing||section=="studio")Details();
        else if(!IsDashboard&&rows.SelectedItems.Count==1){
            var current=Selected[0];
            if(ids.Contains(current.Workshop)&&saved>0){
                var scroll=Find<ScrollViewer>("DetailScroll");
                var offset=scroll.VerticalOffset;
                Details();scroll.ScrollToVerticalOffset(offset);
            }
            if(current==previewSelection&&current!=selected)EnsureWorkshopCovers(current);
        }
    }
}
}
