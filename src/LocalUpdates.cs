using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Shell;
using System.Windows.Input;

namespace Spire {
// Never fetch a URL found inside a mod. Only explicit GitHub repositories
// use the fixed releases API. Other HTTPS pages are bookmarks only.
internal sealed class LocalSource {
    internal string Repo="",Page="";
    internal static string Key(Mod m){
        return m.Id.ToUpperInvariant()+"\n"+(m.Author??"").Trim().ToUpperInvariant();
    }
    internal static string Known(Mod m){
        if(m.Workshop!="")return "";
        if(Data.Same(m.Id,"SpireAdvisor")&&Data.Same(m.Author,"YuuLuo"))return "YuuLuo/spire-advisor";
        if(Data.Same(m.Id,"SpireReviewInGame")&&Data.Same(m.Author,"SpireReview"))return "hjhxe/spire-review-ingame";
        return "";
    }
    internal static LocalSource For(Mod m,Prefs p){
        if(m.Workshop!=""||m.Pair)return null;
        string value;
        if(!p.LocalPages.TryGetValue(Key(m),out value))value=Known(m);
        return Parse(value);
    }
    internal static LocalSource Parse(string value){
        if(string.IsNullOrWhiteSpace(value)||value.Length>500)return null;
        value=value.Trim();
        if(value.Any(c=>char.IsControl(c)||c=='\\'||char.IsWhiteSpace(c)))return null;
        var match=Regex.Match(value,@"\A(?:https://(?:www\.)?github\.com/)?([a-z0-9][a-z0-9-]{0,38})/([a-z0-9_.-]{1,100})(?:/releases(?:/latest|/tag/[^?#]+)?)?/?(?:[?#].*)?\z",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
        if(match.Success){
            var name=Regex.Replace(match.Groups[2].Value,@"\.git\z","",RegexOptions.IgnoreCase);
            if(name==""||name=="."||name=="..")return null;
            var repo=match.Groups[1].Value+"/"+name;
            return new LocalSource{Repo=repo,Page="https://github.com/"+repo+"/releases"};
        }
        Uri u;
        if(!Uri.TryCreate(value,UriKind.Absolute,out u)||u.Scheme!="https"||u.UserInfo!=""||!u.IsDefaultPort||
           u.IsLoopback||u.HostNameType!=UriHostNameType.Dns||!u.Host.Contains(".")||
           u.Host=="github.com"||u.Host=="www.github.com"||u.Query!=""||u.Fragment!="")return null;
        return new LocalSource{Page=u.AbsoluteUri};
    }
}
internal sealed class LocalRelease {
    internal string Tag="",Error="";
    internal bool Limited,Cached;
    internal DateTime RetryAt;
    internal string LastError="";
    internal DateTime Checked=DateTime.Now;
    internal bool Newer(Mod m){return Error==""&&ModVersion.Compare(Tag,m.Version)>0;}
    internal string Status(Mod m){
        if(Error!="")return Error;
        var diff=ModVersion.Compare(Tag,m.Version);
        return (!diff.HasValue?"需手动核对":diff>0?"有新版本":diff<0?"本地版本更高":"与正式版一致")+"  ·  "+Tag;
    }
    internal string Page(LocalSource source){
        return source.Repo!=""&&Error==""&&ModVersion.Compare(Tag,Tag)==0?
            source.Page+"/tag/"+Uri.EscapeDataString(Tag):source.Page;
    }
    internal static LocalRelease Failure(int status){
        if(status==404)return new LocalRelease{Error="仓库不可见或无正式版"};
        if(status==429||status==403)return new LocalRelease{Error="GitHub 限制访问，请稍后重试",Limited=true};
        return new LocalRelease{Error="连接失败，请稍后重试"};
    }
    internal LocalPackage Package;
    internal static LocalRelease Parse(string json){
        var obj=Data.Json().Deserialize<Dictionary<string,object>>(json);
        object draft,pre;
        string tag=obj.Str("tag_name");
        if(string.IsNullOrWhiteSpace(tag)||tag.Length>128||tag.Any(char.IsControl)||
            !obj.TryGetValue("draft",out draft)||!false.Equals(draft)||
            !obj.TryGetValue("prerelease",out pre)||!false.Equals(pre))throw new InvalidDataException();
        return new LocalRelease{Tag=tag,Package=LocalPackage.Find(obj)};
    }
    internal static LocalRelease Check(string repo){
        var src=LocalSource.Parse(repo);
        if(src==null||src.Repo==""||src.Repo!=repo)return new LocalRelease{Error="来源无效"};
        try{
            var req=ReleaseUpdate.Request("https://api.github.com/repos/"+repo+"/releases/latest");
            req.AllowAutoRedirect=false;req.Timeout=9000;req.ReadWriteTimeout=9000;
            req.UserAgent="SpireAtlas/"+Product.Version;
            req.Accept="application/vnd.github+json";
            using(var response=(HttpWebResponse)req.GetResponse()){
                if(response.StatusCode!=HttpStatusCode.OK)return new LocalRelease{Error="请核对仓库地址"};
                using(var stream=response.GetResponseStream())
                using(var buffer=new MemoryStream()){
                    byte[] bytes=new byte[8192];int n;
                    while((n=stream.Read(bytes,0,bytes.Length))>0){
                        if(buffer.Length+n>1048576)throw new InvalidDataException();
                        buffer.Write(bytes,0,n);
                    }
                    return Parse(Encoding.UTF8.GetString(buffer.ToArray()));
                }
            }
        }catch(WebException ex){
            if(ex.Status==WebExceptionStatus.SecureChannelFailure||ex.Status==WebExceptionStatus.TrustFailure)return new LocalRelease{Error="安全连接失败，请检查系统时间和证书"};
            if(ex.Status==WebExceptionStatus.Timeout)return new LocalRelease{Error="GitHub 响应超时"};
            if(ex.Status==WebExceptionStatus.NameResolutionFailure)return new LocalRelease{Error="无法解析 GitHub 地址"};
            using(var r=ex.Response as HttpWebResponse){
                if(r!=null&&(int)r.StatusCode==403&&r.Headers["X-RateLimit-Remaining"]!="0"&&r.Headers["Retry-After"]==null)
                    return new LocalRelease{Error="GitHub 拒绝访问，请核对来源"};
                var failure=Failure(r==null?0:(int)r.StatusCode);
                if(failure.Limited)failure.RetryAt=ReleaseCache.Retry(r.Headers,DateTime.UtcNow);
                return failure;
            }
        }catch(Exception){return new LocalRelease{Error="版本信息无法读取"};}
    }
}

public partial class Manager {
    readonly Dictionary<string,LocalRelease> localResults=new Dictionary<string,LocalRelease>(StringComparer.OrdinalIgnoreCase);
    bool localChecking;
    Action refreshLocal;
    Action<int,int> localProgress;
    List<Mod> LocalMods(){return All.Where(m=>m.Workshop=="").OrderBy(m=>m.Name).ToList();}
    bool AmbiguousLocal(Mod m){
        return m.Pair||All.Count(x=>x.Workshop==""&&Data.Same(m.Id,x.Id))!=1;
    }
    LocalRelease LocalResult(LocalSource source){
        LocalRelease result;
        return source!=null&&source.Repo!=""&&localResults.TryGetValue(source.Repo,out result)?result:null;
    }
    bool NewLocal(Mod m){
        var result=LocalResult(LocalSource.For(m,p));
        return result!=null&&result.Newer(m)&&!AmbiguousLocal(m);
    }
    string LocalCaption(Mod m){
        var source=LocalSource.For(m,p);
        if(AmbiguousLocal(m))return "本地更新  ·  请核对清单";
        if(source==null)return "设置更新来源";
        if(source.Repo=="")return "查看更新来源";
        var result=LocalResult(source);
        return result==null?"检查模组更新":result.Status(m);
    }
    async void CheckLocal(List<Mod> list,bool startup){
        if(localChecking||readOnly||closed)return;
        LoadReleaseCache();
        if(localRetry>DateTime.UtcNow){if(refreshLocal!=null)refreshLocal();return;}
        var repos=list.Where(m=>!AmbiguousLocal(m)).Select(m=>LocalSource.For(m,p))
            .Where(x=>x!=null&&x.Repo!="").Select(x=>x.Repo).Distinct(StringComparer.OrdinalIgnoreCase).Where(repo=>!UseRecent(repo,startup)).ToList();
        if(repos.Count==0){
            if(!startup&&refreshLocal!=null)refreshLocal();
            if(startup&&LocalMods().Any(NewLocal)&&noticeAction==null&&UpdateCount==0&&!File.Exists(tx.Pending)&&!All.Any(m=>m.Drift))
                ShowNotice("上次检查发现本地模组有新版","查看版本",()=>LocalUpdates());
            return;
        }
        localChecking=true;
        try{
            if(refreshLocal!=null)refreshLocal();
            var original=refreshLocal;
            int index=0;
            foreach(var repo in repos){
                if(closed||(startup?!p.CheckLocalMods:refreshLocal!=original))break;
                index++;
                if(localProgress!=null)localProgress(index,repos.Count);
                var result=await Task.Run(()=>LocalRelease.Check(repo));
                if(closed)return;
                LocalRelease old;
                if(result.Error!=""&&localResults.TryGetValue(repo,out old)&&old.Error==""){
                    old.Cached=true;old.LastError=result.Error;
                }else localResults[repo]=result;
                releaseCache.Remember(repo,result);
                if(result.Limited){
                    localRetry=result.RetryAt;
                    releaseCache.RetryTicks=localRetry.Ticks;
                    break;
                }
            }
        }finally{
            releaseCache.Save(home);
            localChecking=false;
            if(!closed){
                if(refreshLocal!=null)refreshLocal();
                else if(!IsDashboard)Details();
                int n=LocalMods().Count(NewLocal);
                if(startup&&p.CheckLocalMods&&n>0&&!Busy&&noticeAction==null&&UpdateCount==0&&!File.Exists(tx.Pending)&&!All.Any(m=>m.Drift))
                    ShowNotice(n+" 个本地模组有新版本","查看版本",()=>LocalUpdates());
            }
        }
    }
    void ChangeLocalSource(Window owner,Mod m,LocalSource source){
        if(readOnly||localChecking)return;
        string value=source==null?"":source.Repo!=""?source.Repo:source.Page;
        string known=LocalSource.Known(m);
        while(true){
            var field=new TextBox{Text=value,MaxLength=500,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto};
            value=Dialog("更新来源","为「"+m.Name+"」填写 GitHub 仓库或正式发布页，可直接粘贴链接。其他网站请填不含参数的 HTTPS 网址，仅手动打开。留空可解除绑定。"+
                (known==""?"":"\n\n内置来源  "+known),null,"保存",field,owner);
            if(value==null)return;
            var parsed=LocalSource.Parse(value);
            if(value!=""&&parsed==null){
                Dialog("无法识别来源","请填写 作者/仓库 或 https://github.com/作者/仓库。其他网站请用无参数的 HTTPS 发布页。",null,null,null,owner);
                continue;
            }
            string key=LocalSource.Key(m),old;
            bool found=p.LocalPages.TryGetValue(key,out old);
            p.LocalPages[key]=parsed==null?"":parsed.Repo!=""?parsed.Repo:parsed.Page;
            try{Save();}catch(Exception){
                if(found)p.LocalPages[key]=old;else p.LocalPages.Remove(key);
                Dialog("保存失败","原有来源未更改，请检查设置目录。",null,null,null,owner);
            }
            refreshLocal();return;
        }
    }
    Window LocalWindow(Mod only){
        LoadReleaseCache();
        var dialog=new Window{Owner=win,Title="本地模组更新",Width=636,Height=Math.Min(602,SystemParameters.WorkArea.Height-28),
            WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,ShowInTaskbar=false,
            WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=Ink("#171C24"),Foreground=Ink(Light),FontFamily=win.FontFamily,FontSize=13};
        WindowChrome.SetWindowChrome(dialog,new WindowChrome{CaptionHeight=46,ResizeBorderThickness=new Thickness(0),GlassFrameThickness=new Thickness(0)});
        foreach(object key in win.Resources.Keys)dialog.Resources[key]=win.Resources[key];
        var root=new DockPanel();
        dialog.Content=new Border{Child=root,Background=dialog.Background,BorderBrush=Ink("#49505A"),BorderThickness=new Thickness(1),Padding=new Thickness(23,18,20,17)};
        var title=Label("本地模组更新",Gold,19,true);
        title.Margin=new Thickness(0,0,0,10);DockIn(root,title,Dock.Top);
        DockIn(root,Wrap("检查只查版本。支持直接更新的模组需单独确认，更新前自动保留旧版。",Muted,12),Dock.Top);
        var entries=only==null?LocalMods():new List<Mod>{only};
        var stats=Wrap("",Light,13);stats.Margin=new Thickness(0,8,0,11);DockIn(root,stats,Dock.Top);
        var bottom=new DockPanel{Margin=new Thickness(0,16,0,0)};
        var close=ButtonOf("关闭",()=>dialog.Close(),null);close.IsCancel=true;
        DockIn(bottom,close,Dock.Right);
        var check=ButtonOf(only==null?"检查全部":"检查更新",()=>CheckLocal(entries,false),"Gold");
        check.Margin=new Thickness(0,0,9,0);DockIn(bottom,check,Dock.Right);
        var auto=ButtonOf("",()=>{
            p.CheckLocalMods=!p.CheckLocalMods;
            try{Save();}catch(Exception){
                p.CheckLocalMods=!p.CheckLocalMods;
                Dialog("无法保存","请检查设置目录。",null,null,null,dialog);
            }
            refreshLocal();
        },null);
        auto.HorizontalAlignment=HorizontalAlignment.Left;
        auto.ToolTip="启动时检查所有已绑定 GitHub 仓库的本地模组。默认关闭。";
        bottom.Children.Add(auto);DockIn(root,bottom,Dock.Bottom);
        var box=new StackPanel();
        root.Children.Add(new ScrollViewer{Content=box,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});

        refreshLocal=()=>{
            box.Children.Clear();
            int updates=0,bound=0,failed=0,known=0;
            bool limited=localRetry>DateTime.UtcNow;
            foreach(var m in entries.OrderByDescending(NewLocal)){
                bool blocked=AmbiguousLocal(m);
                var source=blocked?null:LocalSource.For(m,p);
                var release=LocalResult(source);
                bool newer=release!=null&&release.Newer(m);
                if(source!=null&&source.Repo!="")bound++;
                if(newer)updates++;
                if(release!=null&&(release.Error!=""||release.LastError!=""))failed++;
                if(release!=null&&release.Error==""&&ModVersion.Compare(release.Tag,m.Version).HasValue)known++;
                var item=new StackPanel();
                var head=new DockPanel();
                string status=blocked?"请先核对重复 ID 或双清单":source==null?"待设置来源":source.Repo==""?"手动查看":
                    release==null?(limited?"等待额度恢复":"尚未检查"):release.Limited?"本次未查到版本":release.Status(m);
                var state=Label(status,newer?Gold:release!=null&&release.Error!=""?Warn:release!=null&&ModVersion.Compare(release.Tag,m.Version)==0?Green:Muted,12,true);
                state.MaxWidth=235;state.ToolTip=status;DockIn(head,state,Dock.Right);
                var name=Label(m.Name,Light,14,true);name.ToolTip=m.Name+"  ·  "+m.Id;head.Children.Add(name);
                item.Children.Add(head);
                item.Children.Add(Wrap("本地 "+m.Version+"   ·   "+(m.On?"计划启用":"计划停用")+
                    (release==null?"":"   ·   "+(release.Cached?"上次成功 ":"")+release.Checked.ToString("MM-dd HH:mm")),Muted,12));
                if(release!=null&&release.LastError!="")item.Children.Add(Wrap(release.LastError+"，保留上次结果。",Warn,12));
                if(!blocked){
                    var links=new DockPanel{Margin=new Thickness(0,5,0,0)};
                    var edit=ButtonOf(source==null?"设置来源":"更改来源",()=>ChangeLocalSource(dialog,m,source),null);
                    edit.IsEnabled=!localChecking&&!readOnly;DockIn(links,edit,Dock.Right);
                    if(source!=null){
                        string target=newer?release.Page(source):source.Page;
                        var open=ButtonOf(newer?"查看新版":"发布页",()=>Open(target),null);
                        open.ToolTip=target;DockIn(links,open,Dock.Right,6);
                        if(newer&&release.Package!=null&&source.Repo==LocalSource.Known(m)&&LocalPackage.Prefix(source.Repo,release.Package.Name)!=null){
                            var install=ButtonOf("更新",()=>InstallLocal(dialog,m,source,release),"Gold");
                            install.IsEnabled=!readOnly&&!localChecking;DockIn(links,install,Dock.Right);
                        }
                    }
                    var url=Label(source==null?"粘贴作者发布页，保存后可重复使用":source.Repo!=""?"GitHub  /  "+source.Repo:source.Page,Muted,12);
                    url.ToolTip=source==null?null:source.Page;links.Children.Add(url);item.Children.Add(links);
                }
                box.Children.Add(new Border{Child=item,Padding=new Thickness(15,13,13,12),Background=Ink("#212834"),CornerRadius=new CornerRadius(8),Margin=new Thickness(0,0,6,9)});
            }
            if(entries.Count==0)box.Children.Add(Wrap("没有找到本地模组。创意工坊订阅由 Steam 更新。"));
            stats.Text="本地 "+entries.Count+"    ·    已知版本 "+known+" / "+bound+(known>0?"    ·    有新版 "+updates:"")+
                (limited?"\nGitHub 暂时限流，请在 "+localRetry.ToLocalTime().ToString("HH:mm:ss")+" 后重试。可先打开发布页。":
                failed>0?"    ·    未成功 "+failed:bound>0&&known==bound?"    ·    1 分钟内复用结果":"");
            stats.Foreground=Ink(limited?Warn:Light);
            auto.Content=p.CheckLocalMods?"启动时检查全部  ·  已开启":"启动时检查全部  ·  已关闭";
            auto.IsEnabled=!readOnly;
            check.Content=localChecking?"正在检查…":only==null?"检查全部":"检查更新";
            check.IsEnabled=!limited&&!readOnly&&!localChecking&&bound>0;
        };
        var timer=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromSeconds(1)};
        timer.Tick+=(s,e)=>{if(localRetry!=DateTime.MinValue&&localRetry<=DateTime.UtcNow){localRetry=DateTime.MinValue;refreshLocal();}};
        timer.Start();
        refreshLocal();
        localProgress=(i,total)=>check.Content="正在检查  "+i+" / "+total;
        dialog.Closing+=(s,e)=>{if(installing)e.Cancel=true;};
        dialog.Closed+=(s,e)=>{timer.Stop();refreshLocal=null;localProgress=null;};
        return dialog;
    }
    void LocalUpdates(Mod only=null){
        if(refreshLocal!=null)return;
        var d=LocalWindow(only);
        d.ShowDialog();
        if(!closed&&!IsDashboard)Details();
    }
}
}
