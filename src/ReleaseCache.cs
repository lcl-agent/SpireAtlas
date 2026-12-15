using System;
using System.IO;
using System.Net;
using System.Collections.Generic;
using System.Linq;

namespace Spire {
internal sealed class ReleaseCache {
    public long RetryTicks;
    public Dictionary<string,Entry> Items=new Dictionary<string,Entry>();
    public sealed class Entry {
        public long Ticks;
        public string Tag,Name,Digest;
    }
    static string PathFor(string home){return Path.Combine(home,"local-releases.json");}
    internal static ReleaseCache Load(string home){
        try{
            string file=PathFor(home);
            if(File.Exists(file)&&new FileInfo(file).Length<1048576){
                var cache=Data.Json().Deserialize<ReleaseCache>(File.ReadAllText(file));
                if(cache!=null&&cache.Items!=null)return cache;
            }
        }catch(Exception){}
        return new ReleaseCache();
    }
    internal void Save(string home){
        try{Data.Write(PathFor(home),this);}catch(Exception){}
    }
    internal static DateTime Retry(WebHeaderCollection headers,DateTime now){
        long epoch;int seconds;
        var until=now;
        if(headers!=null){
            if(headers["X-RateLimit-Remaining"]=="0"&&long.TryParse(headers["X-RateLimit-Reset"],out epoch)&&epoch>0&&epoch<253402300799L)
                until=new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc).AddSeconds(epoch);
            if(int.TryParse(headers["Retry-After"],out seconds)&&seconds>0&&now.AddSeconds(seconds)>until)
                until=now.AddSeconds(seconds);
        }
        return until>now?until.AddSeconds(2):now.AddMinutes(1);
    }
    internal void Remember(string repo,LocalRelease result){
        if(result.Error!="")return;
        var pkg=result.Package;
        Items[repo]=new Entry{Ticks=result.Checked.ToUniversalTime().Ticks,Tag=result.Tag,
            Name=pkg==null?null:pkg.Name,Digest=pkg==null?null:pkg.Digest};
    }
    internal LocalRelease Recall(string repo){
        Entry e;
        if(!Items.TryGetValue(repo,out e)||e==null||e.Ticks>DateTime.UtcNow.Ticks||e.Ticks<DateTime.UtcNow.AddDays(-7).Ticks)return null;
        try{
            var data=new {tag_name=e.Tag,draft=false,prerelease=false,assets=new[]{new{name=e.Name,digest="sha256:"+e.Digest}}};
            var r=LocalRelease.Parse(Data.Json().Serialize(data));
            r.Checked=new DateTime(e.Ticks,DateTimeKind.Utc).ToLocalTime();r.Cached=true;return r;
        }catch(Exception){return null;}
    }
}
public partial class Manager {
    ReleaseCache releaseCache;
    DateTime localRetry;
    void LoadReleaseCache(){
        if(releaseCache!=null)return;
        releaseCache=ReleaseCache.Load(home);
        if(releaseCache.RetryTicks>DateTime.UtcNow.Ticks&&releaseCache.RetryTicks<DateTime.UtcNow.AddDays(1).Ticks)
            localRetry=new DateTime(releaseCache.RetryTicks,DateTimeKind.Utc);
        foreach(var repo in releaseCache.Items.Keys){
            var r=releaseCache.Recall(repo);
            if(r!=null&&!localResults.ContainsKey(repo))localResults[repo]=r;
        }
    }
    bool UseRecent(string repo,bool startup){
        LocalRelease r;
        return localResults.TryGetValue(repo,out r)&&r.Error==""&&r.Checked.ToUniversalTime()>DateTime.UtcNow.AddMinutes(startup?-360:-1);
    }
}
}
