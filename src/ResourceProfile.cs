using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Spire {
// Only names from the index. No resource payloads or third-party code are loaded.
internal sealed class ResourceProfile {
    static readonly Dictionary<string,string> Heroes=new Dictionary<string,string>{
        {"ironclad","铁甲战士"},{"silent","静默猎手"},{"defect","故障机器人"},
        {"regent","储君"},{"necrobinder","骨妹"},{"fool","愚者"}
    };
    internal readonly Dictionary<string,int> Counts=new Dictionary<string,int>();
    readonly Dictionary<string,string> samples=new Dictionary<string,string>();
    readonly HashSet<string> bodies=new HashSet<string>(),cards=new HashSet<string>();
    internal string Error="";
    internal int Paths;
    internal bool Multiple {get{return bodies.Count>1||bodies.Count==0&&cards.Count>1;}}
    internal string Hero {get{return Multiple?"":bodies.Count==1?bodies.Single():cards.Count==1?cards.Single():"";}}
    internal string Kind {
        get{
            if(bodies.Count>0)return "角色外观";
            if(Counts.ContainsKey("卡图"))return "卡牌插画";
            if(Counts.ContainsKey("特效")||Counts.ContainsKey("动画帧"))return "特效与动画";
            if(Counts.ContainsKey("图标"))return "界面与图标";
            if(Counts.Count==1&&Counts.ContainsKey("文本"))return "文本与翻译";
            return "";
        }
    }
    internal string Brief {
        get{
            if(Error!="")return Error;
            return Counts.Count==0?"未识别类型":string.Join(" · ",Counts.Keys.Take(2))+(Counts.Count>2?" 等":"");
        }
    }
    internal string Details(){
        if(Error!="")return "资源索引    "+Error+"，已保留清单推断。";
        return "PCK 索引    "+Paths+" 条。下列数字为匹配的文件条目数，不能直接换算成皮肤或卡牌数量。"+
            (Counts.Count==0?"\n未发现可确认的资源类型。":"\n\n"+string.Join("\n\n",Counts.Select(x=>x.Key+"    "+x.Value+" 条\n"+samples[x.Key])))+
            (Multiple?"\n\n涉及多个角色，请手动核对归属。":"")+
            "\n\n索引不能反映代码运行后加载的全部内容。";
    }
    static bool Image(string path){
        return path.EndsWith(".png")||path.EndsWith(".jpg")||path.EndsWith(".jpeg")||path.EndsWith(".webp")||path.EndsWith(".ctex");
    }
    void Add(string kind,string path){
        if(!Counts.ContainsKey(kind)){Counts.Add(kind,0);samples.Add(kind,path.Length>140?"…"+path.Substring(path.Length-139):path);}
        Counts[kind]++;
    }
    internal static string Logical(string path){
        if(path.EndsWith(".import",StringComparison.Ordinal))return path.Substring(0,path.Length-7);
        if(path.EndsWith(".remap",StringComparison.Ordinal))return path.Substring(0,path.Length-6);
        return path;
    }
    internal static ResourceProfile Analyze(IEnumerable<string> paths,CancellationToken token){
        var result=new ResourceProfile();
        foreach(var raw in paths){
            token.ThrowIfCancellationRequested();result.Paths++;
            if(raw.StartsWith(".godot/",StringComparison.Ordinal)||raw.Length>1024)continue;
            var path=Logical(raw).ToLowerInvariant();
            var segments=path.Split('/');
            if(segments.Length<2||segments.Any(x=>x==".."||x=="."||x==""))continue;
            bool image=Image(path);
            for(int i=0;i<segments.Length-1;i++){
                string part=segments[i],next=segments[i+1],hero;
                if(part=="characters"&&i+2<segments.Length&&Heroes.TryGetValue(next,out hero)&&
                    (path.EndsWith(".skel")||path.EndsWith(".spine")||path.EndsWith(".spineskel"))){
                    result.bodies.Add(hero);result.Add("角色骨骼",raw);break;
                }
                if((part=="card_portraits"||part=="card_art"||part=="card_atlas.sprites")&&image){
                    if(Heroes.TryGetValue(next,out hero))result.cards.Add(hero);
                    result.Add("卡图",raw);break;
                }
                if((part=="char_select"||part=="character_select")&&(image||path.EndsWith(".skel")||path.EndsWith(".tscn"))){result.Add("选角",raw);break;}
                if(part=="vfx"&&(image||path.EndsWith(".tscn")||path.EndsWith(".tres"))){result.Add("特效",raw);break;}
                if(part=="frames"&&image){result.Add("动画帧",raw);break;}
                if(part=="localization"&&path.EndsWith(".json")){result.Add("文本",raw);break;}
                if((part=="relics"||part=="relic_atlas.sprites"||part=="icons"||part=="hands")&&image){result.Add("图标",raw);break;}
                if((part=="events"||part=="ancients")&&image){result.Add("场景",raw);break;}
                if(part=="sfx"&&(path.EndsWith(".ogg")||path.EndsWith(".wav")||path.EndsWith(".mp3"))){result.Add("音效",raw);break;}
            }
        }
        return result;
    }
    internal static ResourceProfile Read(Mod m,CancellationToken token){
        try{
            var path=ResourceScan.Pack(m);
            if(path==null)return null;
            using(var input=File.OpenRead(path)){
                var result=Analyze(ResourceScan.Index(input,token).Keys,token);
                if(ResourceScan.Stamp(path)!=m.PackStamp)throw new IOException();
                return result;
            }
        }catch(OperationCanceledException){throw;}
        catch(Exception){return new ResourceProfile{Error="暂时无法读取"};}
    }
}
public partial class Manager {
    CancellationTokenSource profileTask;
    void PrepareProfiles(Catalog next){
        if(profileTask!=null)profileTask.Cancel();
        var previous=cat==null?null:cat.All.ToLookup(m=>m.RowKey,StringComparer.OrdinalIgnoreCase);
        foreach(var m in next.All){
            if(m.Pair||m.PackStamp=="")continue;
            var old=previous==null?null:previous[m.RowKey].FirstOrDefault();
            if(old!=null&&old.Hash==m.Hash&&old.PackStamp==m.PackStamp&&old.Profile!=null&&old.Profile.Error=="")
                m.Profile=old.Profile;
        }
        if(next.All.Any(m=>m.Profile==null&&!m.Pair&&m.PackStamp!=""))
            win.Dispatcher.BeginInvoke(new Action(()=>ReadProfiles(next)));
    }
    async void ReadProfiles(Catalog source){
        if(closed||cat!=source)return;
        var cancel=new CancellationTokenSource(TimeSpan.FromSeconds(30));profileTask=cancel;
        var mods=source.All.Where(m=>m.Profile==null&&!m.Pair&&m.PackStamp!="").ToArray();
        try{
            var records=await Task.Run(()=>mods.Select(m=>ResourceProfile.Read(m,cancel.Token)).ToArray());
            while(!closed&&source==cat&&Busy)await Task.Delay(180,cancel.Token);
            if(closed||source!=cat||cancel.IsCancellationRequested)return;
            for(int i=0;i<mods.Length;i++)mods[i].Profile=records[i];
            Reclassify();UpdatePlan();Draw(notice);
        }catch(OperationCanceledException){
            if(!closed&&source==cat)Draw("资源识别超时，保留清单分类，可按 F5 重试");
        }catch(Exception e){if(!closed&&source==cat)ActionError(e);}
        finally{if(profileTask==cancel)profileTask=null;cancel.Dispose();}
    }
    internal static bool IsSkinTool(Mod m){
        return m.Workshop=="3787302680"||Data.Same(m.Id,"SkinChanger")||
            Data.Same(m.Id,"STS2SkinChanger")||Data.Same(m.Id,"Sts2SkinManager");
    }
    string SkinAdvice(){
        var tools=All.Where(m=>m.On&&IsSkinTool(m)).Select(m=>m.Name).ToList();
        if(tools.Count==0)return "";
        return "计划启用 "+string.Join("、",tools)+"。游戏内选中的皮肤可能与已启用的候选不同。请先核对游戏内选择和优先级。"+
            (tools.Count>1?"多个换肤工具可能同时管理同一角色。":"");
    }
}
}
