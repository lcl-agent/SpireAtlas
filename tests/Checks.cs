using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using System.Windows.Controls;
using System.IO.Compression;
using System.Collections.Generic;
namespace Spire {
public partial class Manager {
    internal void CheckSkinChanger(){
        win.ShowInTaskbar=false;win.WindowStartupLocation=WindowStartupLocation.Manual;win.Left=-24000;win.Top=-24000;win.Show();
        var tool=All.Single(SkinIntegration.Primary);
        var north=All.Single(x=>x.Id=="NorthRegentSkin");
        var south=All.Single(x=>x.Id=="SouthRegentSkin");
        var card=All.Single(x=>x.Id=="RegentCardArt");
        var utility=All.Single(x=>x.Id=="Helper");
        Checks.Test(CandidateMode&&!IsBody(tool)&&Purpose(tool)=="便捷工具","official selector ID enables the integration");
        Checks.Test(!SkinIntegration.Primary(new Mod{Id="Other",Workshop=SkinIntegration.Item})&&
            SkinIntegration.Primary(new Mod{Id="gurio.skinchanger",Workshop=""}),"match local IDs without claiming workshop siblings");
        Checks.Test(session.Ids.Contains(tool.Id)&&SkinIntegration.LastRun(tool,session).Contains("初始化"),"previous selector initialization is distinct from selection");
        var previousLog=File.ReadAllBytes(LogFile);
        try{
            string entry="[INFO] [SkinChanger] 已隔离皮肤提供者 "+north.Name+"：视觉组=1, 卡图=0";
            File.WriteAllLines(LogFile,new[]{"[INFO] Finished mod initialization for 'Switcher' ("+tool.Id+").",
                entry,entry,"[INFO]  --- RUNNING MODDED! --- Loaded 2 mods (3 total)"});
            var limited=Session.Read(LogFile);
            var matched=SkinIntegration.Providers(limited,All);
            Checks.Test(matched!=null&&matched.Single()==north,"switcher providers explain summary gap without counting repeats");
            Checks.Test(!limited.Complete&&limited.Order.SequenceEqual(new[]{tool.Id})&&!limited.Ids.Contains(north.Id),
                "provider names never authorize restore or create initialization order");
            var ambiguous=All.Concat(new[]{new Mod{Id="other",Name=north.Name}}).ToList();
            Checks.Test(SkinIntegration.Providers(limited,ambiguous)==null,"ambiguous provider name stays unresolved");
            limited.Disabled.Add(north.Id);
            Checks.Test(SkinIntegration.Providers(limited,All)==null,"disabled provider remains unresolved");
            limited.Disabled.Clear();limited.Total=3;
            Checks.Test(SkinIntegration.Providers(limited,All)==null,"an unexplained gap stays incomplete");
            limited.Total=2;limited.Failed.Add(tool.Id);
            Checks.Test(SkinIntegration.Providers(limited,All)==null,"failed switcher cannot explain missing initializations");
            Navigate("logs");Checks.Test(Dirty.Count==0&&!session.Complete,"provider diagnostics are read-only");
        }finally{File.WriteAllBytes(LogFile,previousLog);}
        var log=new Session();log.Ids.Add(tool.Id);
        Checks.Test(KeepUnlistedSkin(north,log)&&!KeepUnlistedSkin(utility,log),"do not drop an unlisted candidate during session restore");
        log.Disabled.Add(north.Id);
        Checks.Test(!KeepUnlistedSkin(north,log),"explicitly disabled entries stay disabled");
        log.Disabled.Clear();log.Failed.Add(tool.Id);
        Checks.Test(!KeepUnlistedSkin(north,log),"failed selector is not treated as managing a skin");
        Checks.Test(Report()==""&&north.SkinHint!=""&&south.SkinHint!="","approved candidates no longer interrupt every launch");
        Checks.Test(SkinPlanNote(new Dictionary<Mod,bool>{{tool,false},{north,false}}).Contains("移除 1"),"preset removal warning includes affected skins");
        Navigate("studio");Shot("switcher-home",1180,730);
        OutfitMenu("储君");Shot("switcher-editor",1000,650);
        var chosen=Outfits("储君").Single(g=>g.Contains(north));
        Checks.Test(chosen.Contains(card)&&!card.On,"disabled component in selected bundle");
        SelectLook("储君",chosen);
        Checks.Test(!north.On&&south.On&&!card.On&&tool.On&&utility.On&&Dirty.Count==1,"remove one candidate without touching other bodies, components or utilities");
        foreach(var set in Outfits("储君"))covers[CoverKey(set)]=Path.GetFullPath(@"tests\switcher-editor.png");
        var photos=Photos(Outfits("储君"));
        Checks.Test(photos.Count==2&&photos.First().Group.Contains(south),"gallery keeps inactive outfits with active covers first");
        var viewer=Gallery("储君",photos,photos.First());
        viewer.WindowStartupLocation=WindowStartupLocation.Manual;viewer.Left=-24000;viewer.Top=-24000;viewer.Show();
        ShotWindow(viewer,"compare",884,520);
        var pair=((DockPanel)viewer.Content).Children.OfType<System.Windows.Controls.Primitives.UniformGrid>().Single();
        Checks.Test(pair.Children.Count==2&&!north.On&&south.On&&!card.On&&Dirty.Count==1,"comparing both covers leaves the plan intact");
        var actions=((DockPanel)((Border)pair.Children[1]).Child).Children.OfType<DockPanel>().Last();
        actions.Children.OfType<Button>().Single(b=>"加入候选".Equals(b.Content)).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        covers.Clear();
        Checks.Test(north.On&&south.On&&!card.On&&Dirty.Count==0,"add without switching competitors or card art");
        StepPlan(-1);Checks.Test(!north.On&&south.On,"candidate change is undoable");StepPlan(1);
        SelectLook("储君",null);Checks.Test(!Dirty.Any(),"in-game vanilla choice never disables every candidate");
        SetMods(new[]{tool},false);
        Checks.Test(!CandidateMode&&Report().Contains("多套外观"),"turning off selector restores conflict checks");
        SelectLook("储君",chosen);
        Checks.Test(north.On&&!south.On&&card.On,"normal single-selection behavior still available");
        StepPlan(-1);StepPlan(-1);
        Checks.Test(tool.On&&!Dirty.Any(),"undo restores candidate policy and original switches");
        north.Gameplay=true;UpdatePlan();
        Checks.Test(north.Issues.Any(x=>x.Contains("多套外观"))&&!SkinOrderTarget(north),"gameplay-mod warning survives active selector");
        north.Gameplay=false;UpdatePlan();
        var extra=new Mod{Id="Sts2SkinManager",Name="Another selector",Workshop="",File="other.json",On=true};
        var mixed=new Catalog{All=new List<Mod>{tool,extra}};
        Checks.Test(new PlanReview(mixed,m=>true).Report().Contains("多个换肤工具"),"warn when two selectors are active");
        string save=Path.Combine(Directory.CreateDirectory(Path.Combine(SteamSettings,"demo")).FullName,"settings.save");
        Data.Write(save,new{mod_settings=new{mods_enabled=true,mod_list=new[]{utility,north,south,card,tool}
            .Select(m=>new{id=m.Id,source=m.Workshop==""?"mods_directory":"steam_workshop",is_enabled=m.Original}).ToArray()}});
        var original=Data.Hash(save);
        ShowOrder();var editor=orderEditor;
        Shot("switcher-order",960,660);
        var plan=editor.plan;var initial=plan.Rows.ToList();
        Checks.Test(plan.Switcher().Match==tool&&plan.EarlySkins(SkinOrderTarget).Count==2,"detect only enabled candidates before the selector");
        plan.PrioritizeSwitcher(SkinOrderTarget);
        Checks.Test(plan.Rows[0].Match==utility&&plan.Rows[1].Match==tool&&plan.Rows.Where(x=>x.Match!=tool)
            .SequenceEqual(initial.Where(x=>x.Match!=tool))&&plan.EarlySkins(SkinOrderTarget).Count==0,"order proposal only moves selector");
        plan.Step(true);
        Checks.Test(plan.Rows.SequenceEqual(initial)&&Data.Hash(save)==original,"order undo does not write settings");
        plan.Parents[plan.Switcher()].Add(plan.Rows[2]);
        bool refused=false;try{plan.PrioritizeSwitcher(SkinOrderTarget);}catch(IOException){refused=true;}
        Checks.Test(refused&&plan.Rows.SequenceEqual(initial),"never move selector across required dependency");
        plan.Switcher().Enabled=false;
        Checks.Test(plan.Switcher()==null&&!plan.EarlySkins(SkinOrderTarget).Any(),"disabled selector does not influence load order");
        win.Close();
    }
    void CheckResourceReport(){
        var result=ResourceScan.Run(All.Where(m=>m.On),System.Threading.CancellationToken.None);
        var group=result.Groups.Single();
        Checks.Test(ScanHeadline(result).Contains("可能互相覆盖")&&!group.Impact.Contains("卡面")&&group.UnconfirmedImpact.Contains("卡面")&&group.UnconfirmedImpact.Contains("储君"),
            "resource report names likely effects without asserting the winner");
        var empty=new ResourceScan();
        Checks.Test(ScanHeadline(empty).Contains("没有可检查"),"no packs is distinct from a clean result");
        empty.Packs=1;empty.Metadata.Add("引擎测试");
        Checks.Test(ScanHeadline(empty).Contains("未发现"),"metadata alone is not a user-facing conflict");
        empty.Skipped.Add("无法读取");
        Checks.Test(ScanHeadline(empty).Contains("未完成"),"unreadable packs prevent clean assurance");
        var indirect=new ResourceScan.Overlap{Unknown=1,UnconfirmedImpact="图标"};
        indirect.Mods.AddRange(group.Mods);indirect.Paths.Add("导入路径重合 · icons/item.png");
        empty.Groups.Add(indirect);
        Checks.Test(ScanHeadline(empty).Contains("待确认"),"indirect paths never claim files differ");
        for(int n=1;n<=45;n++)group.Paths.Add("摘要不足 · fixture/"+n+".png");
        group.Unknown+=45;
        var report=ResourceWindow(result);
        report.WindowStartupLocation=WindowStartupLocation.Manual;report.Left=-24000;report.Top=-24000;report.Show();
        ShotWindow(report,"resource-overlap",725,510);
        var root=(DockPanel)report.Content;
        var list=(StackPanel)root.Children.OfType<ScrollViewer>().Single().Content;
        var buttons=((DockPanel)root.Children[0]).Children.OfType<Button>();
        var block=(StackPanel)((Border)list.Children[1]).Child;
        var paths=((DockPanel)block.Children[0]).Children.OfType<Button>().Single();
        paths.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        var next=list.Children.OfType<StackPanel>().Single().Children.OfType<Button>().Last();
        next.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Checks.Test(list.Children.OfType<TextBox>().Single().Text.Contains("fixture/45.png"),"full paths remain accessible after first page");
        list.Children.OfType<Button>().First().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        buttons.Single(b=>"检查详情".Equals(b.Content)).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Checks.Test(list.Children.OfType<TextBox>().Single().Text.Contains("索引"),"technical scan counts available separately");
        list.Children.OfType<Button>().First().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        var back=(StackPanel)((Border)list.Children[1]).Child;
        back.Children.OfType<Button>().First().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Checks.Test(Selected.Single()==group.Mods[0]&&!report.IsVisible&&Dirty.Count==0,"direct mod link leaves switches intact");
    }
    internal void ProfileChecks(){
        win.ShowInTaskbar=false;win.WindowStartupLocation=WindowStartupLocation.Manual;win.Left=-24000;win.Top=-24000;win.Show();
        var row=All.Single(m=>m.Id=="Example");
        var companion=All.Single(m=>m.Id=="RegentSkin");
        var helper=All.Single(m=>m.Id=="Sts2SkinManager");
        var frame=new System.Windows.Threading.DispatcherFrame();
        var timer=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(35)};
        var deadline=DateTime.UtcNow.AddSeconds(10);
        timer.Tick+=(s,e)=>{if(row.Profile!=null&&companion.Profile!=null||DateTime.UtcNow>deadline)frame.Continue=false;};
        timer.Start();System.Windows.Threading.Dispatcher.PushFrame(frame);timer.Stop();
        Checks.Test(row.Profile!=null&&companion.Profile!=null,"background index result published on visible catalog");
        CheckResourceReport();
        Checks.Test(HeroOf(row)=="储君"&&IsBody(row)&&Purpose(row)=="角色外观","opaque package classified by skeleton");
        Checks.Test(Purpose(companion)=="角色外观"&&IsBody(companion)&&companion.Profile.Kind=="卡牌插画","code skin with portraits keeps its body role");
        Checks.Test(Purpose(helper)=="便捷工具"&&!IsBody(helper)&&Report().Contains("候选外观"),"in-game skin tool gives contextual advice");
        Checks.Test(!row.Issues.Any()&&!companion.Issues.Any()&&Report().Split('\n').Length==1,"one advisory per hero, no false issue counts");
        var scoped=InspectPlan(m=>m!=helper).Report();
        Checks.Test(scoped.Contains("多套外观")&&!scoped.Contains("候选外观"),"disabled skin tool cannot change scoped review");
        row.Needs.Add(new Need{Id="Absent",Min=""});UpdatePlan();
        Checks.Test(row.Issues.Any(x=>x.Contains("缺少前置"))&&Report().Contains("候选外观"),"skin advice cannot hide missing dependencies");
        row.Needs.Clear();UpdatePlan();
        var group=Outfits("储君").Single(g=>g.Contains(row));
        string temp=Path.GetDirectoryName(row.File),cover=Path.Combine(temp,"mod_image.png");
        Shot("resource-test",1100,720);
        File.Copy(@"tests\resource-test.png",cover);
        File.WriteAllText(Path.Combine(temp,"preview.jpg"),"bad");
        Checks.Test(Cover(group)!=null,"broken sidecar falls through to local mod image");
        covers[CoverKey(group)]="";
        Checks.Test(Cover(group)==null&&File.Exists(cover),"hiding cover leaves original in place");
        covers.Remove(CoverKey(group));File.Delete(cover);
        Checks.Test(Cover(group)==null,"sidecar is not locked or used after removal");
        CheckCoverCache(group,row);
        p.Heroes[row.Id]="";p.Body[row.Id]=false;p.Kinds[row.Id]="便捷工具";Reclassify();
        Checks.Test(HeroOf(row)==""&&!IsBody(row)&&Purpose(row)=="便捷工具"&&Dirty.Count==0,"manual decisions outrank resource evidence");
        var before=cat;
        var share=ShareCode.Encode(cat);
        covers[CoverKey(group)]=cover;
        Checks.Test(ShareCode.Encode(cat)==share,"local artwork and paths excluded from shared setup");
        File.SetLastWriteTimeUtc(Path.Combine(temp,"Example.pck"),DateTime.UtcNow.AddMinutes(-2));
        var after=Catalog.Load(p,false);
        Checks.Test(new CatalogDelta(before,after).Changed.Contains(row.Name),"PCK update detected without manifest change");
        Checks.Test(ResourceScan.Run(before.All,System.Threading.CancellationToken.None).Skipped.Count==1,"stale pack not presented as a clean audit");
        PrepareProfiles(after);
        Checks.Test(after.All.Single(x=>x.Id==row.Id).Profile==null&&after.All.Single(x=>x.Id==companion.Id).Profile!=null,"invalidate only changed resource observations");
        win.Close();
    }
    void CheckCoverCache(List<Mod> group,Mod row){
        const string id="12345678901234",url="https://images.steamusercontent.com/ugc/123/abc/";
        var old=row.Workshop;row.Workshop=id;
        var key=CoverKey(group);
        var item=new {publishedfileid=id,consumer_app_id=2868840,result=1,preview_url=url};
        string json=Data.Json().Serialize(new {response=new {publishedfiledetails=new[]{item}}});
        Checks.Test(WorkshopCovers.Parse(json,new[]{id})[id]==url&&
            WorkshopCovers.Parse(json,new[]{"123"}).Count==0&&WorkshopCovers.Parse(json.Replace("2868840","42"),new[]{id}).Count==0,
            "only exact workshop items for this game can supply previews");
        Checks.Test(!WorkshopCovers.Allowed(url.Replace(".com/",".com.example.org/"))&&!WorkshopCovers.Allowed(url.Replace("https","http"))&&
            !WorkshopCovers.ValidId("../123")&&!WorkshopCovers.ValidId("0")&&!WorkshopCovers.ValidId("123\n"),"preview host and numeric file names are restricted");
        Checks.Test(PendingCovers().Contains(id),"a missing workshop cover is eligible for download");
        var bytes=File.ReadAllBytes(@"tests\resource-test.png");
        WorkshopCovers.Store(home,id,bytes);
        string source;
        var image=Cover(group,out source);
        Checks.Test(image!=null&&image.PixelWidth<=1024&&source.Contains("Steam")&&!PendingCovers().Contains(id),"validated cache is reused without another download");
        string target=WorkshopCovers.CacheFile(home,id);
        File.SetLastWriteTimeUtc(target,DateTime.UtcNow.AddDays(-8));coverAttempts.Clear();
        Checks.Test(PendingCovers().Contains(id)&&Cover(group)!=null,"stale picture remains visible while eligible for refresh");
        bool refused=false;
        try{WorkshopCovers.Store(home,id,new byte[10]);}catch(InvalidDataException){refused=true;}
        Checks.Test(refused&&Cover(group)!=null,"invalid replacement preserves cached artwork");
        var sidecar=Path.Combine(Path.GetDirectoryName(row.File),"thumbnail.png");
        File.WriteAllBytes(sidecar,bytes);
        Checks.Test(Cover(group,out source)!=null&&source.Contains("自带")&&!PendingCovers().Contains(id),"local thumbnail outranks stale Steam preview");
        File.Delete(sidecar);
        covers[key]=Path.GetFullPath(@"tests\resource-test.png");
        Checks.Test(Cover(group,out source)!=null&&source=="自选图片"&&!PendingCovers().Contains(id),"custom art outranks Steam preview");
        covers[key]="";
        Checks.Test(Cover(group)==null&&!PendingCovers().Contains(id),"hidden Steam cover stays hidden without refetching");
        covers.Remove(key);row.Workshop=old;
    }
    void Shot(string name,int w,int h){
        ShotWindow(win,name,w,h);
    }
    static void ShotWindow(Window win,string name,int w,int h){
        win.Width=w;win.Height=h;win.UpdateLayout();
        var content=(FrameworkElement)win.Content;
        content.Measure(new Size(w,h));content.Arrange(new Rect(0,0,w,h));content.UpdateLayout();
        var bmp=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);bmp.Render(content);
        var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bmp));
        using(var file=File.Create(Path.Combine("tests",name+".png")))encoder.Save(file);
    }
    void ClickFacet(string mode){
        var tabs=Stack("Nav").Children.OfType<Border>().Select(b=>b.Child)
            .OfType<System.Windows.Controls.Primitives.UniformGrid>().Single();
        tabs.Children.OfType<Button>().Single(b=>mode.Equals(b.Tag)).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    }
    Button LibraryLink(string key){
        return Stack("Nav").Children.OfType<Button>().Single(b=>key.Equals(b.Tag));
    }
    void CheckSidebar(){
        win.Height=580;win.UpdateLayout();
        var scroll=Find<ScrollViewer>("NavScroll");
        scroll.ScrollToBottom();win.UpdateLayout();
        double offset=scroll.VerticalOffset;
        Checks.Test(offset>0,"long category list is scrolled for navigation test");
        foreach(var page in new[]{"studio","edit:储君","h:储君","shared","share","presets","logs","operations","settings","settings-updates"}){
            Navigate(page);win.UpdateLayout();
            Checks.Test(LibraryLink("t:便捷工具").IsVisible&&LibraryLink("star").IsVisible&&
                Math.Abs(scroll.VerticalOffset-offset)<1,"sidebar links and scroll stay in place on "+page);
        }
        scroll.ScrollToTop();win.UpdateLayout();
        ClickFacet("自定义");
        Checks.Test(section=="settings-updates"&&LibraryLink("none").IsVisible,"switching sidebar tabs leaves settings in place");
        Navigate("studio");
        Checks.Test(LibraryLink("none").IsVisible,"custom grouping stays available after changing page");
        ClickFacet("用途");
        LibraryLink("t:便捷工具").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Checks.Test(section=="t:便捷工具"&&shown.Count==2&&shown.All(m=>Purpose(m)=="便捷工具"),"category opens the matching library list");
        Browse(false);
        Checks.Test(section=="studio","back from category returns to the previous page");
        Navigate("all");
    }
    void OrderDemo(bool live){
        if(!live){
            var folder=Directory.CreateDirectory(Path.Combine(SteamSettings,"demo")).FullName;
            var mods=All.OrderByDescending(x=>x.Star).ThenBy(x=>x.Name).ToList();
            Data.Write(Path.Combine(folder,"settings.save"),new{mod_settings=new{mods_enabled=true,
                mod_list=mods.Select(x=>new{id=x.Id,is_enabled=true,source="mods_directory"}).ToArray()}});
            File.WriteAllLines(LogFile,mods.Select(x=>"[INFO] Finished mod initialization for '"+x.Name+"' ("+x.Id+").")
                .Concat(new[]{"[INFO]  --- RUNNING MODDED! --- Loaded "+mods.Count+" mods"}));
        }
        string origin=section;
        Stack("MainNav").Children.OfType<Button>().Single(b=>(string)b.Tag=="order").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        var editor=orderEditor;
        Checks.Test(InOrder&&editor!=null&&Txt("Title").Text=="加载顺序"&&win.OwnedWindows.Count==0&&
            !Find<Border>("PlayBar").IsVisible&&Stack("MainNav").Children.OfType<Button>().Single(b=>b.Style==win.FindResource("NavCurrent")).Tag.Equals("order"),
            "order replaces library and exclusively owns navigation and footer");
        var plan=editor.plan;
        if(live){
            Console.WriteLine("Native order {0}, log {1}, aligned {2}, conflicts {3}, unlisted {4}",plan.Rows.Count,plan.Actual.Count,
                plan.Rows.Count(r=>plan.Actual.ContainsKey(r.Id)&&plan.Actual[r.Id]==r.Slot+1),plan.Conflicts().Count,plan.Unlisted.Count);
            Shot("local-order",1100,710);
        }else{
            Checks.Test(plan.Rows.Count==All.Count&&plan.Actual[plan.Rows[0].Id]==1,"native order and actual log rank");
            Checks.Test(OrderEditor.Destination(1,4)==3&&OrderEditor.Destination(4,1)==1&&OrderEditor.Destination(2,3)==2,"drag insertion index both ways");
            editor.Start(plan.Rows[0],new Point(40,12));editor.Mark(new Point(50,213));editor.Finish(true);
            Checks.Test(plan.Changed==4&&plan.Rows[3].Slot==0&&Dirty.Count==0,"editor stages order independently");
            Shot("order",1200,760);Shot("order-small",960,580);
            AnswerDialog(false);Browse(false);
            Checks.Test(InOrder&&orderEditor==editor&&editor.plan.Changed==4,"cancel back keeps draft and history");
            ClickFacet("自定义");
            Checks.Test(InOrder&&LibraryLink("none").IsVisible&&orderEditor==editor&&plan.Changed==4,"switching sidebar tabs keeps order draft");
            ClickFacet("用途");
            AnswerDialog(false);LibraryLink("t:便捷工具").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Checks.Test(InOrder&&orderEditor==editor&&plan.Changed==4,"cancel category navigation preserves order draft");
            AnswerDialog(false);Navigate("studio");
            Checks.Test(InOrder&&orderEditor==editor&&editor.plan.Changed==4,"cancel navigation leaves editor intact");
            editor.Change(()=>plan.Step(true));
            editor.Start(plan.Rows[0],new Point(40,12));editor.Mark(new Point(-10,113));editor.Finish(true);
            Checks.Test(plan.Changed==0,"drop outside list does not move a row");
            var first=plan.Rows[0];
            editor.Change(()=>plan.Move(first,2));
            var bar=(Border)editor.View.Children[1];
            var save=((DockPanel)bar.Child).Children.OfType<Button>().Single(b=>(string)b.Content=="保存顺序");
            Checks.Test(save.IsEnabled,"valid draft enables save");
            AnswerDialog(true);save.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Checks.Test(editor.plan.Changed==0&&editor.plan.Rows[2].Id==first.Id&&File.Exists(plan.Doc.Backup(home))&&
                !Dirty.Any(),"page saves and reads back order with a backup, no switch edits");
        }
        Browse(false);
        Checks.Test(section==origin&&orderEditor==null,"leaving order returns to previous page");
    }
    public void Smoke(){
        win.ShowInTaskbar=false;win.WindowStartupLocation=WindowStartupLocation.Manual;win.Left=-24000;win.Top=-24000;win.Show();
        Console.WriteLine("Local scan: {0} manifests, {1} planned on, {2} scan errors",All.Count,All.Count(x=>x.On),cat.Errors.Count);
        Console.WriteLine(string.Join(" | ",All.GroupBy(Purpose).Select(g=>g.Key+" "+g.Count())));
        if(Directory.Exists(SteamSettings)&&Directory.GetDirectories(SteamSettings).Count(d=>File.Exists(Path.Combine(d,"settings.save")))==1)OrderDemo(true);
        Navigate("studio");Shot("local-home",1320,840);
        var firstStar=All.Where(m=>m.Star&&m.On&&!m.NeedsApply).OrderByDescending(m=>m.Workshop!=""&&Purpose(m)=="便捷工具").FirstOrDefault();
        if(firstStar!=null)MenuShot(ModMenu(new List<Mod>{firstStar}),"local-menu");
        Navigate("logs");Shot("local-logs",1320,840);Shot("local-logs-small",960,580);
        Console.WriteLine("Auxiliary data {0} / {1}",session.InvalidFiles.Count(cat.DataFiles.Contains),session.InvalidFiles.Count);
        Console.WriteLine("Last session: {0} complete={1} menu={2} versionErrors={3} task={4} shutdown={5}",session.Total,session.Complete,session.MenuMs,session.VersionErrors,session.InvalidTasks,session.ShutdownMessages);
        Console.WriteLine("From previous load only: "+string.Join(", ",session.Ids.Except(All.Where(x=>x.On).Select(x=>x.Id),StringComparer.OrdinalIgnoreCase)));
        Navigate("operations");Shot("local-operations",1320,840);
        Console.WriteLine("Workshop pairs: "+UpdateCount+"; proposed off: "+All.Count(x=>x.Previous!=null&&!x.On));
        if(UpdateCount>0){
            Navigate("updates");Navigate("all");Browse(false);Shot("local-updates",1320,840);
            var selectedUpdate=All.First(x=>x.Previous!=null);
            if(selectedUpdate.Bundle!=""){Navigate("b:"+selectedUpdate.Bundle);Shot("local-bundle",1320,840);}
        }
        var project=All.Where(m=>m.Workshop!="").GroupBy(m=>m.Workshop).OrderByDescending(g=>g.Count()).FirstOrDefault();
        if(project!=null&&project.Count()>1){
            OpenItem(project.First());Shot("local-project",1320,840);Shot("local-project-small",960,580);
        }
        Navigate("t:文本与翻译");Shot("local-kinds",1320,840);
        Navigate("h:储君");Shot("local-heroes",1320,840);
        Presets();Shot("local-presets",1320,840);
        var options=Outfits("储君");
        OutfitMenu("储君");
        if(options.Count>0)SelectLook("储君",options.OrderByDescending(g=>g.Count).First());
        Shot("local-editor",1320,840);
        RestorePlan(All);
        win.Close();
    }
    void TestSide(MouseButton button){
        var root=Find<Grid>("Shell");
        foreach(var routed in new[]{Mouse.PreviewMouseDownEvent,Mouse.PreviewMouseUpEvent}){
            var arg=new MouseButtonEventArgs(Mouse.PrimaryDevice,Environment.TickCount,button){RoutedEvent=routed};
            root.RaiseEvent(arg);
            Checks.Test(arg.Handled,"handled "+button+" "+routed.Name);
        }
    }
    void AnswerDialog(bool yes){
        win.Dispatcher.BeginInvoke(new Action(()=>{
            var d=win.OwnedWindows.OfType<Window>().Single();
            var panel=(StackPanel)((Border)d.Content).Child;
            var actions=(StackPanel)panel.Children[panel.Children.Count-1];
            ((Button)actions.Children[yes?1:0]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }),System.Windows.Threading.DispatcherPriority.ApplicationIdle);
    }
    static MenuItem FindCommand(ItemsControl menu,string title){
        return menu.Items.OfType<MenuItem>().SingleOrDefault(x=>title.Equals(x.Tag));
    }
    static void ChooseCommand(ItemsControl menu,string title){
        var item=FindCommand(menu,title);
        if(item==null)throw new Exception("Missing action "+title);
        item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
    }
    void MenuShot(ContextMenu menu,string name){
        menu.Measure(new Size(600,600));
        var size=menu.DesiredSize;
        menu.Arrange(new Rect(size));menu.UpdateLayout();
        if(size.Width<200||size.Height<80)throw new Exception("Unexpected menu dimensions "+size);
        var bmp=new RenderTargetBitmap((int)Math.Ceiling(size.Width),(int)Math.Ceiling(size.Height),96,96,PixelFormats.Pbgra32);
        bmp.Render(menu);
        var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bmp));
        using(var file=File.Create(Path.Combine("tests",name+".png")))encoder.Save(file);
    }
    void TestMenus(){
        Navigate("all");Shot("menu-base",1100,720);
        var star=All.Single(m=>m.Id=="Common");var off=All.Single(m=>m.Id=="AmberCards");
        var one=new List<Mod>{star};var two=new List<Mod>{star,off};
        var single=ModMenu(one);MenuShot(single,"menu-single");
        var name=System.Windows.Automation.AutomationProperties.GetName((MenuItem)single.Items[0]);
        Checks.Test(name.Contains(star.Name)&&name.Contains("已启用")&&name.Contains("已收藏"),"menu announces name and actual states");
        Checks.Test(FindCommand(single,"加入收藏")==null&&FindCommand(single,"取消收藏")!=null&&FindCommand(single,"启用模组")==null,"hide redundant commands");
        ChooseCommand(single,"取消收藏");
        Checks.Test(!star.Star&&!Prefs.Load(home).stars.ContainsKey(star.Id)&&Dirty.Count==0,"unfavorite saves immediately without pending switch");
        single=ModMenu(one);ChooseCommand(single,"加入收藏");single=ModMenu(one);
        ChooseCommand(single,"停用模组");
        var planned=ModMenu(one);MenuShot(planned,"menu-staged");
        Checks.Test(Dirty.Single()==star&&File.Exists(star.File)&&FindCommand(planned,"还原为启用")!=null,"single toggle stages, restore action replaces toggle");
        ChooseCommand(planned,"还原为启用");
        Checks.Test(Dirty.Count==0&&star.On,"restore only target switch");
        var mixed=ModMenu(two);MenuShot(mixed,"menu-mixed");
        Checks.Test(FindCommand(mixed,"添加备注…")==null&&FindCommand(mixed,"文件与来源")==null,"multi-selection excludes single-item tasks");
        var power=FindCommand(mixed,"批量启停");
        Checks.Test(FindCommand(power,"启用 1 项")!=null&&FindCommand(power,"停用 1 项")!=null,"mixed commands expose changed counts");
        ChooseCommand(power,"启用 1 项");
        Checks.Test(Dirty.Single()==off&&off.On,"mixed enable only touches disabled items");
        StepPlan(-1);
        ChooseCommand(FindCommand(ModMenu(two),"调整收藏"),"收藏其余 1 项");
        Checks.Test(star.Star&&off.Star&&FindCommand(ModMenu(two),"调整收藏")==null,"mixed favorite becomes uniform");
        ChooseCommand(ModMenu(new List<Mod>{off}),"取消收藏");
        rows.UnselectAll();
        Func<Mod,ListBoxItem> row=m=>rows.Items.Cast<ListBoxItem>().Single(x=>x.Tag==m);
        row(star).IsSelected=row(off).IsSelected=true;
        TargetRow(row(star));Checks.Test(Selected.Count==2,"right click selected row keeps selection");
        var outsider=All.First(m=>!two.Contains(m));TargetRow(row(outsider));
        Checks.Test(Selected.Single()==outsider,"right click outside selection retargets only that row");
        var group=FindCommand(ModMenu(one),"分组");
        Checks.Test(FindCommand(group,"移出分组")==null,"no remove action for ungrouped selection");
        ChooseCommand(group,"特效动画");
        Checks.Test(star.Category=="特效动画","submenu assigns group");
        ChooseCommand(FindCommand(ModMenu(one),"分组"),"移出分组");
        Checks.Test(star.Category=="","group removal");
        ChooseCommand(FindCommand(ModMenu(one),"角色"),"储君");
        Checks.Test(HeroOf(star)=="储君","role picker applies directly");
        ChooseCommand(FindCommand(ModMenu(one),"角色"),"自动识别");
        Navigate("b:琥珀王庭");query.Text="AmberCards";
        var menu=GroupMenu("b:琥珀王庭");MenuShot(menu,"menu-group");
        AnswerDialog(false);ChooseCommand(menu,"启用组内 4 项");
        Checks.Test(Dirty.Count==0,"filtered group cancel preserves hidden switches");
        AnswerDialog(true);ChooseCommand(GroupMenu("b:琥珀王庭"),"启用组内 4 项");
        Checks.Test(Dirty.Count==4&&star.On,"confirmed full bundle change");
        StepPlan(-1);Navigate("all");
        Checks.Test(Dirty.Count==0&&ModMenu(new List<Mod>()).Items.Count==0,"one-step undo for group and no empty batch");
        off.Pair=true;
        var conflict=ModMenu(two);
        Checks.Test(FindCommand(conflict,"核对清单冲突")!=null&&FindCommand(conflict,"批量启停")==null,"pair defers bulk toggles");
        SetMods(two,false);
        Checks.Test(star.On&&!off.On&&Dirty.Count==0,"conflict does not partially change selection");
        off.Pair=false;
        var side=MenuProperty(new StackPanel(),"分组","未分组",opts=>GroupChoices(opts,one,false));
        side.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Checks.Test(activeMenu!=null&&FindCommand(activeMenu,"新建分组…")!=null&&FindCommand(activeMenu,"移出分组")==null,"detail panel shares contextual choices");
        activeMenu.IsOpen=false;
        var popup=ModMenu(two);popup.Opacity=0;
        OpenMenu(popup,Btn("Batch"),System.Windows.Controls.Primitives.PlacementMode.Bottom);
        Checks.Test(popup.IsOpen&&Busy&&win.OwnedWindows.Count==0,"native popup holds scan without modal owner");
        popup.UpdateLayout();
        var submenu=FindCommand(popup,"调整收藏");
        var flyout=(System.Windows.Controls.Primitives.Popup)submenu.Template.FindName("PART_Popup",submenu);
        flyout.Child.Opacity=0;submenu.IsSubmenuOpen=true;popup.UpdateLayout();
        Checks.Test(flyout.IsOpen&&flyout.Child!=null,"native submenu opens");
        submenu.IsSubmenuOpen=false;
        popup.IsOpen=false;
    }
    void TestBrowsing(){
        var card=All.Single(m=>m.Id=="AmberCards");
        Checks.Test(Purpose(card)=="卡牌插画"&&Purpose(All.Single(x=>x.Id=="AmberText"))=="文本与翻译","separate card art from text");
        SetPurpose(new[]{card},"玩法内容");Checks.Test(Purpose(card)=="玩法内容","override purpose");
        SetPurpose(new[]{card},"自动识别");Checks.Test(Purpose(card)=="卡牌插画","reset purpose");
        Navigate("h:储君");Checks.Test(shown.Count==6&&shown.Contains(card),"hero includes complete outfit");
        Checks.Test(p.Facet!="角色"&&Txt("Title").Text.Contains("储君")&&Stack("MainNav").Children.OfType<Button>()
            .Single(b=>b.Style==win.FindResource("NavCurrent")).Tag.Equals("studio"),"hero list remains under outfits");
        Shot("hero-list",960,580);
        query.Text="Amber";filter="已停用";Draw();rows.SelectedIndex=shown.IndexOf(card);
        OutfitMenu("储君");SetMods(new[]{card},true);
        TestSide(MouseButton.XButton1);
        Checks.Test(section=="h:储君"&&query.Text=="Amber"&&filter=="已停用"&&card.On,"back restores search and filter without undo");
        TestSide(MouseButton.XButton2);Checks.Test(section=="edit:储君","forward to editor");
        StepPlan(-1);Checks.Test(!card.On&&section=="edit:储君","plan history independent");
        BrowserKey(Key.Left,ModifierKeys.Alt);Checks.Test(section=="h:储君"&&Selected.Single()==card,"Alt+Left restores selection");
        BrowserKey(Key.Right,ModifierKeys.Alt);Checks.Test(section=="edit:储君","Alt+Right");
        Btn("Back").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Navigate("t:文本与翻译");Checks.Test(!Btn("Forward").IsEnabled&&shown.Count==1,"new destination clears forward");
        SwitchFacet("自定义");Navigate("c:角色外观");Checks.Test(shown.Count==3,"legacy groups intact");
        Navigate("all","用途");p.presets["测试方案"]=ActiveIds();Presets();Shot("saved",1320,840);
        var states=All.Select(m=>m.On).ToArray();
        AnswerDialog(false);DeleteGlobal("测试方案");Checks.Test(p.presets.ContainsKey("测试方案"),"cancel deletion");
        AnswerDialog(true);DeleteGlobal("测试方案");Checks.Test(!Prefs.Load(home).presets.ContainsKey("测试方案"),"delete test preset");
        AnswerDialog(true);DeleteLook(looks.Single());LoadLooks();Checks.Test(looks.Count==0&&states.SequenceEqual(All.Select(m=>m.On)),"delete look without changing switches");
    }
    void CheckWorkshop(){
        p.Workshop=Directory.CreateDirectory(Path.Combine(home,"workshop")).FullName;
        var folder=Directory.CreateDirectory(Path.Combine(p.Workshop,"123456")).FullName;
        string a=Path.Combine(folder,"Shell.json"),b=Path.Combine(folder,"Glow.json");
        foreach(var path in new[]{a,b}){
            var name=Path.GetFileNameWithoutExtension(path);
            File.WriteAllText(path,Checks.Manifest(name));
            File.Copy(path,path+".off");
        }
        Reload();
        var extra=All.Single(x=>x.Id=="AmberText");
        var second=All.Single(x=>x.Id=="AmberRegent");
        SetMods(new[]{extra},true);
        Checks.Test(!Report().Contains("多套外观"),"loose component is not a second outfit");
        SetMods(new[]{second},true);
        Checks.Test(second.Issues.Any(x=>x.Contains("多套外观"))&&!extra.Issues.Any(x=>x.Contains("多套外观")),"only warn on competing bodies");
        Reload();Navigate("all");Navigate("updates");Navigate("studio");Browse(false);
        Checks.Test(All.Count(x=>Match(x,"dirty"))==2,"pending view includes workshop actions");
        Shot("updates-small",960,580);Shot("updates",1320,840);
        Checks.Test(shown.Count==2&&UpdateCount==2&&Dirty.Count==0&&ToApply.Count==2,"one workshop row per pair");
        Checks.Test(Btn("Apply").IsEnabled&&Btn("Apply").Content.ToString().Contains("整理更新"),"batch action available");
        foreach(string id in new[]{"Back","Forward"}){
            var button=Btn(id);var icon=button.Content as System.Windows.Shapes.Path;
            Checks.Test(button.IsEnabled&&icon!=null&&icon.ActualWidth>=18&&icon.ActualHeight>=18&&button.ActualWidth>=icon.ActualWidth+12,"navigation glyph clearance "+id);
        }
        AnswerDialog(false);Checks.Test(!Apply()&&File.Exists(a)&&File.Exists(a+".off")&&File.Exists(b)&&File.Exists(b+".off"),"cancel workshop update");
        SetMods(new[]{All.Single(x=>x.File==b)},true);
        query.Text="Shell";
        Checks.Test(Preview().Contains("仅归档旧清单")&&Preview().Contains("当前列表之外的 1 项")&&Preview().Contains("Glow"),"preview names hidden changes and archive-only actions");
        query.Clear();
        SetMods(new[]{All.Single(x=>x.Id=="AmberText")},true);
        SetMods(new[]{All.Single(x=>x.Id=="AmberRegent")},true);
        AnswerDialog(true);Checks.Test(Apply()&&!File.Exists(a)&&File.Exists(a+".off")&&File.Exists(b)&&!File.Exists(b+".off")&&UpdateCount==0,"mixed apply respects user override");
        Checks.Test(Dirty.Count==2,"workshop commit preserves two edits");
        StepPlan(-1);
        Checks.Test(Dirty.Count==1&&Dirty[0].Id=="AmberText","undo only the last unrelated edit after workshop commit");
        StepPlan(-1);
        Checks.Test(!Dirty.Any()&&UpdateCount==0,"undo does not resurrect applied workshop choices");
        StepPlan(1);Checks.Test(Dirty.Single().Id=="AmberText","redo first independent edit");
        StepPlan(-1);
        AnswerDialog(true);Revert();
        Checks.Test(UpdateCount==2&&File.Exists(a)&&File.Exists(b+".off"),"undo whole update batch");
        Checks.Test(Btn("Revert").Content.ToString()=="重做上次","file undo becomes redo");
        AnswerDialog(true);Revert();
        Checks.Test(UpdateCount==0&&!File.Exists(a)&&File.Exists(b),"redo whole update batch");
        CheckRescan(a,b);
        CheckLogsAndWatch(a,b);
        CheckProtection(a,b);
    }
    void CheckRescan(string a,string b){
        var other=Path.Combine(home,"mods","Other123456.json");
        File.WriteAllText(other,Checks.Manifest("Other123456"));
        Refresh();
        var member=All.Single(x=>x.Key==a);
        OpenItem(member);Shot("project",960,580);
        Checks.Test(shown.Count==2&&Selected.Single()==member&&shown.All(x=>x.Workshop=="123456"),"project matches exact Workshop ID, not search text");
        var group=Stack("Details").Children.OfType<System.Windows.Controls.Primitives.UniformGrid>().First();
        ((Button)group.Children[1]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Checks.Test(shown.All(m=>!m.On)&&All.Single(x=>x.File==other).On&&Dirty.Count==1,"project toggle excludes unrelated mods");
        StepPlan(-1);
        Checks.Test(shown.Single(x=>x.Key==b).On&&!member.On,"undo project as one step");
        query.Text="Shell";
        Checks.Test(!Stack("Details").Children.OfType<System.Windows.Controls.Primitives.UniformGrid>().Any(),"no project-wide action when filtered");
        query.Text="no-such-result";
        Checks.Test(shown.Count==0&&Btn("Reset").Content.ToString().Contains("清除"),"filtered empty state explains reset");
        Btn("Reset").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Checks.Test(section=="w:123456"&&shown.Count==2,"clear filters stays in project");
        query.Text="Shell";SetMods(new[]{member},true);
        File.Copy(a+".off",a);
        Refresh();
        Checks.Test(query.Text=="Shell"&&Selected.Single().Key==a&&Selected.Single().On&&UpdateCount==1&&Dirty.Count==1&&ToApply.Count==1,"refresh preserves explicit enable across workshop rewrite without double counting");
        StepPlan(-1);Checks.Test(!shown.Single().On,"undo survives refresh");
        File.WriteAllText(Path.Combine(home,"mods","New.json"),Checks.Manifest("New"));
        Refresh();StepPlan(1);
        Checks.Test(shown.Single().On&&All.Single(x=>x.Id=="New").On,"redo survives added files and leaves new mod untouched");
        File.Delete(a);File.WriteAllText(a+".off",Checks.Manifest("Replaced"));
        AnswerDialog(false);Refresh();
        Checks.Test(shown.Single().Id=="Shell"&&shown.Single().On,"cancel refresh retains unmatched plan");
        Checks.Test(!Apply()&&win.OwnedWindows.Count==0&&Find<FrameworkElement>("NoticeBar").IsVisible&&File.Exists(a+".off")&&shown.Single().On,"apply stops when identity changes");
        AnswerDialog(true);Refresh();
        Checks.Test(Dirty.Count==0&&!All.Single(x=>x.Id=="Replaced").On,"changed identity cannot inherit an old switch");
        Navigate("all");
        SetMods(new[]{All.Single(x=>x.File==b)},false);
        Navigate("dirty");
        Stack("Details").Children.OfType<Button>().Single(x=>x.Content as string=="还原此项开关").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Checks.Test(Dirty.Count==0&&File.Exists(b),"restore one staged switch without touching disk");
        StepPlan(-1);
        Navigate("all");
        File.WriteAllText(b,Checks.Manifest("Glow").Replace("1.2.0","1.2.2"));
        Checks.Test(!Apply()&&win.OwnedWindows.Count==0&&File.Exists(b)&&Dirty.Single().Version=="1.2.2","concurrent download pauses write and preserves plan");
        FocusMod(Dirty.Single());
        AnswerDialog(true);Checks.Test(Apply()&&File.Exists(b+".off")&&Selected.Single().Key==b,"selection follows renamed manifest after apply");
        AnswerDialog(true);Revert();Checks.Test(File.Exists(b)&&Selected.Single().File==b,"undo keeps the same selected mod");
    }
    void CheckProtection(string a,string b){
        var manual=File.ReadAllText(tx.Last);
        var now=DateTime.UtcNow;
        Checks.Test(p.WorkshopGuard==0&&Protectable().Count==0,"guard opt-in only");
        // The previous manual undo cleared the recorded intent. Simulate an explicit prior disable.
        p.Applied[a]=false;Reload();
        SetGuard(1);
        Checks.Test(Protectable().Count==0,"identical mode excludes version change");
        SetGuard(2);
        Checks.Test(Protectable().Single().Key==a&&Prefs.Load(home).WorkshopGuard==2,"verified RC upgrade allowed and preference persisted");
        p.Applied.Remove(a);Checks.Test(Protectable().Count==0,"unknown intent never auto-disabled");
        p.Applied[a]=true;Reload();Checks.Test(Protectable().Count==0,"previous enable respected");
        p.Applied[a]=false;Reload();
        var glow=All.Single(x=>x.Key==b);
        SetMods(new[]{glow},false);Checks.Test(Protectable().Count==0,"manual edits pause protection");StepPlan(-1);
        glow.Needs.Add(new Need{Id="Star",Min=""});
        Checks.Test(Protectable().Count==0,"do not break enabled dependents");
        Reload();
        cat.Errors.Add("partial");Checks.Test(Protectable().Count==0,"partial scan suppresses protection");
        Reload();
        var duplicate=Path.Combine(home,"mods","Duplicate.json.off");
        File.WriteAllText(duplicate,Checks.Manifest("Star"));Reload();
        Checks.Test(Protectable().Count==0,"duplicate ID suppresses protection");
        File.Delete(duplicate);Reload();
        ProtectAfterScan(now,true);ProtectAfterScan(now.AddSeconds(10),true);
        Checks.Test(File.Exists(a)&&guardWaiting&&candidate==null,"no writes in game");
        ProtectAfterScan(now.AddSeconds(11),false);
        ProtectAfterScan(now.AddSeconds(12),false);
        Checks.Test(File.Exists(a)&&!File.Exists(tx.GuardLast),"wait for stable download after exit");
        ProtectAfterScan(now.AddSeconds(15),false);
        Checks.Test(!File.Exists(a)&&File.Exists(b)&&Mod.Parse(a+".off","123456").Version.EndsWith("41"),"auto-disable updated file only");
        Checks.Test(manual==File.ReadAllText(tx.Last)&&CanUndoGuard&&!File.Exists(tx.Pending),"manual undo preserved by separate guard receipt");
        Navigate("operations");Shot("protected",960,580);
        AnswerDialog(true);UndoGuard();
        Checks.Test(File.Exists(a)&&File.Exists(a+".off")&&p.WorkshopGuard==0&&!CanUndoGuard&&manual==File.ReadAllText(tx.Last),"undo guard pauses auto-reapply and preserves manual receipt");
        File.WriteAllText(a,File.ReadAllText(a+".off"));Reload();
        SetGuard(1);
        Checks.Test(Protectable().Single().Key==a,"identical re-download eligible");
        ProtectAfterScan(now,false);
        File.WriteAllText(a,Checks.Manifest("Different"));
        ProtectAfterScan(now.AddSeconds(4),false);
        Checks.Test(File.Exists(a)&&File.Exists(a+".off")&&!File.Exists(tx.Pending)&&blocked!=null,"hash revalidated before transaction");
        File.Delete(a);Reload();SetGuard(1);Navigate("all");
        File.Copy(a+".off",a);monitor.Start();
        var frame=new System.Windows.Threading.DispatcherFrame();
        var timeout=DateTime.UtcNow.AddSeconds(16);
        var timer=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(100)};
        timer.Tick+=(s,e)=>{if(!File.Exists(a)||DateTime.UtcNow>timeout)frame.Continue=false;};
        timer.Start();System.Windows.Threading.Dispatcher.PushFrame(frame);timer.Stop();monitor.Stop();
        Checks.Test(!File.Exists(a)&&File.Exists(a+".off")&&UpdateCount==0&&CanUndoGuard&&File.Exists(b),"watcher restores identical re-download without manual refresh");
        Checks.Test(win.OwnedWindows.Count==0&&Txt("NoticeText").Text.Contains("已恢复"),"successful guard is non-blocking");
        File.Copy(a+".off",a);Refresh();
        ProtectAfterScan(DateTime.UtcNow,false);ProtectAfterScan(DateTime.UtcNow.AddSeconds(5),false);
        Checks.Test(File.Exists(a)&&Txt("NoticeText").Text.Contains("手动确认"),"rapid rewrite loop paused");
        File.Delete(a+".off");SetGuard(1);Refresh();
        Checks.Test(Protectable().Count==0&&All.Single(m=>m.Key==a).Drift&&UpdateCount==0,"unpaired drift requires manual confirmation");
        Btn("NoticeAction").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Checks.Test(section=="issue"&&shown.Any(m=>m.Key==a),"drift notice opens issues");
        FocusMod(All.Single(m=>m.Key==a));
        Stack("Details").Children.OfType<Button>().Single(x=>x.Content as string=="恢复上次停用").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Checks.Test(section=="dirty"&&Dirty.Single().Key==a&&File.Exists(a)&&File.Exists(b),"restore drift stages one switch without writing");
        StepPlan(-1);
        SetGuard(0);
    }
    void CheckLogsAndWatch(string a,string b){
        File.WriteAllLines(LogFile,new[]{
            "[INFO] Finished mod initialization for 'Glow' (Glow).",
            "[INFO]  --- RUNNING MODDED! --- Loaded 1 mods (1 total)",
            "[INFO] [Startup] Time to main menu (Godot ticks): 25711ms",
            "[INFO] [Startup] Time to main menu: 27,086ms",
            "[INFO] [Startup] Time to main menu (Godot ticks): 90222ms",
            "[ERROR] Caught JsonException trying to deserialize mod manifest json at path D:\\Game\\mods\\Tools\\data.json:",
            "JsonException: Path: $.version | LineNumber: 1",
            "[INFO] [SampleUpdater] [SteamWorkshopUpdate] Triggered Steam Workshop update for item 123456.",
            "ERROR: Invalid Task ID","[INFO] Quit confirmed","ERROR: 3 resources still in use at exit"
        });
        Navigate("logs");Shot("diagnostics",1320,840);
        Checks.Test(session.WorkshopRequests["123456"]=="SampleUpdater","identify logged update requester and item");
        Checks.Test(session.Complete&&session.MenuMs==27086&&session.Total==1&&session.Quit,"session summary and first menu timing");
        Checks.Test(session.InvalidFiles.Single()==@"Tools\data.json"&&session.VersionErrors==1&&session.InvalidTasks==1&&session.ShutdownMessages==1,"diagnostics continue after load and hide absolute path");
        Navigate("operations");Shot("activity",960,580);Browse(false);
        Checks.Test(section=="logs"&&InLogs,"diagnostic navigation");
        File.AppendAllText(LogFile,"[INFO] Finished mod initialization for 'Glow' (Glow).\n");
        Checks.Test(!Session.Read(LogFile).Complete,"duplicate initialization blocks restore");
        Checks.Test(!Session.Read(Path.Combine(home,"absent.log")).Complete,"missing log");
        var parsed=Operation.Parse(@"[2026-10-02 01:02:03] D:\Samples\Comp.json.off → Comp.json.off.bak-abc");
        Checks.Test(parsed.Action=="归档"&&parsed.Subject=="Comp","operation history hides directory and backup suffix");
        Checks.Test(Operation.Parse("private unstructured line")==null,"ignore unrelated log entries");
        File.WriteAllText(a+".off",Checks.Manifest("Star").Replace("1.2.0","0.38.5-rc.40"));
        File.SetLastWriteTimeUtc(a+".off",DateTime.UtcNow.AddHours(-2));
        p.Applied[a]=false;
        Reload();Navigate("all");SetMods(new[]{All.Single(x=>x.Key==b)},false);
        StartMonitor();
        seen=System.Threading.Volatile.Read(ref revision);due=DateTime.MaxValue;
        File.WriteAllText(a,Checks.Manifest("Star").Replace("1.2.0","0.38.5-rc.41"));
        var frame=new System.Windows.Threading.DispatcherFrame();
        var timeout=DateTime.UtcNow.AddSeconds(12);
        var tick=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(100)};
        tick.Tick+=(s,e)=>{if(UpdateCount>0||DateTime.UtcNow>timeout)frame.Continue=false;};
        tick.Start();System.Windows.Threading.Dispatcher.PushFrame(frame);tick.Stop();
        var star=All.Single(x=>x.Id=="Star");
        Checks.Test(star.Previous!=null&&!star.On&&star.Version.EndsWith("41")&&File.Exists(a)&&File.Exists(a+".off"),"live RC update keeps disabled intent without writing");
        Checks.Test(!All.Single(x=>x.Key==b).On&&win.OwnedWindows.Count==0&&Find<FrameworkElement>("NoticeBar").IsVisible,"live notice is modeless and keeps pending changes");
        Btn("NoticeAction").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Checks.Test(section=="updates"&&shown.Single()==star,"notice opens workshop update");
        monitor.Stop();
        Checks.Test(Btn("Apply").Content.ToString()=="整理更新  1"&&ToApply.Count==2,"workshop button excludes unrelated manual edits");
        AnswerDialog(false);Checks.Test(!Apply()&&Dirty.Single().Key==b&&File.Exists(b)&&File.Exists(a),"cancel scoped update preserves both plans");
        AnswerDialog(true);Checks.Test(Apply()&&!File.Exists(a)&&Mod.Parse(a+".off","123456").Version.EndsWith("41"),"RC update applies latest file disabled");
        Checks.Test(section=="dirty"&&File.Exists(b)&&!File.Exists(b+".off")&&Dirty.Single().Key==b&&!Dirty.Single().On,"separate workshop cleanup keeps unrelated file enabled and edit staged");
        StepPlan(-1);
        Checks.Test(Dirty.Count==0&&File.Exists(b),"undo unrelated switch after scoped apply");
        AnswerDialog(true);Revert();
        Checks.Test(File.Exists(a)&&Mod.Parse(a+".off","123456").Version.EndsWith("40"),"undo RC update restores both versions");
    }
    public void CheckRecognition(){
        win.ShowInTaskbar=false;win.WindowStartupLocation=WindowStartupLocation.Manual;win.Left=-24000;win.Top=-24000;win.Show();
        Func<string,Mod> find=id=>All.Single(x=>x.Id==id);
        var skin=find("RoseNecrobinderSkinMod");var cursorMod=find("RoseCursor");
        var patch=find("RoseNecrobinderSkinFix");var cloud=find("CloudRegent");
        var another=find("SecondRegentSkin");var multi=find("SilentDefectSkin");
        Checks.Test(p.cats.Count==0&&p.bundles.Count==0&&Outfits("储君").Count==2&&Outfits("骨妹").Count==1,"blank profile discovers skins without categories");
        Checks.Test(IsBody(cloud)&&Explain(cloud).Contains("模组说明")&&HeroOf(find("Plain"))=="静默猎手"&&IsBody(find("Plain")),"English and Chinese description evidence");
        Checks.Test(HeroOf(find("ShieldOnly"))=="铁甲战士"&&!IsBody(find("ShieldOnly")),"read English hero name even if ID is opaque");
        Checks.Test(!IsBody(patch)&&Purpose(patch)=="性能与修复"&&!IsBody(cursorMod)&&Purpose(cursorMod)=="界面与图标","skin fix and cursor not bodies");
        Checks.Test(Purpose(find("RegentCardSkin"))=="卡牌插画"&&!IsBody(find("RegentCardSkin")),"card skin not a character body");
        Checks.Test(!IsBody(find("RegentSkinPatch"))&&!IsBody(find("SilentSkinManager")),"skin helpers cannot become bodies");
        Checks.Test(HeroOf(cursorMod)=="骨妹"&&Explain(cursorMod).Contains("唯一主体")&&cursorMod.Bundle=="","unambiguous workshop hero without auto-linking");
        Checks.Test(IsBody(multi)&&HeroOf(multi)==""&&!Outfits("静默猎手").SelectMany(g=>g).Contains(multi),"ambiguous hero left unassigned");
        Checks.Test(!OutfitPlan(Outfits("骨妹"),null).ContainsKey(cursorMod)&&cursorMod.On,"independent component keeps its switch");
        var autoGroup=Outfits("骨妹").Single();
        var parts=OutfitParts(autoGroup);
        Checks.Test(parts.Count==3&&parts.Contains(cursorMod)&&!parts.Contains(patch)&&autoGroup.Count==1,
            "workshop parts appear beside one body without editing bundle membership");
        var host=new StackPanel();PartList(host,autoGroup,parts);
        var panel=(StackPanel)host.Children[1];
        Checks.Test(panel.Visibility==Visibility.Collapsed,"components start folded");
        ((Button)host.Children[0]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Checks.Test(panel.Visibility==Visibility.Visible&&!Dirty.Any(),"expanding parts is read only");
        ((DockPanel)panel.Children[0]).Children.OfType<Button>().Single().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Checks.Test(!skin.On&&parts.All(m=>m.On)&&Dirty.Count==2&&p.bundles.Count==0,"all parts action leaves body and preferences untouched");
        StepPlan(-1);
        Checks.Test(!Dirty.Any()&&cursorMod.On,"all parts undo in one step");
        expandedParts.Clear();FocusMod(cursorMod);
        Stack("Details").Children.OfType<Button>().Single(x=>"查看骨妹外观与配件   ›".Equals(x.Content)).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Checks.Test(section=="edit:骨妹"&&expandedParts.Contains(skin.RowKey)&&Dirty.Count==0,"project shortcut opens its matching parts without switching");
        Browse(false);
        Checks.Test(Selected.Single()==cursorMod,"back returns to the selected component");
        p.Heroes[cursorMod.Id]="铁甲战士";Reclassify();
        Checks.Test(OutfitParts(autoGroup).Count==0,"conflicting character evidence prevents automatic grouping");
        p.Heroes.Remove(cursorMod.Id);p.Body[cursorMod.Id]=true;Reclassify();
        Checks.Test(OutfitParts(autoGroup).Count==0,"multiple bodies never claim each other's parts");
        p.Body.Remove(cursorMod.Id);Reclassify();
        p.cats["Common"]="角色外观/储君";p.cats[cloud.Id]="任意分组";
        p.bundles[skin.Id]=p.bundles[cursorMod.Id]=p.bundles[patch.Id]="玫瑰";
        Edited();
        Checks.Test(!IsBody(find("Common"))&&HeroOf(find("Common"))==""&&IsBody(cloud),"custom groups cannot rewire outfits");
        Checks.Test(!Report().Contains("骨妹 同时")&&Outfits("骨妹").Single().Count==3&&!HasActiveBody(Outfits("骨妹").Single()),"only cursor enabled does not select body");
        var combined=OutfitParts(Outfits("骨妹").Single());
        Checks.Test(combined.Count==4&&combined.Distinct().Count()==4,"manual and detected parts shown once");
        Checks.Test(!Stack("Nav").Children.OfType<Button>().Any(x=>"b:玫瑰".Equals(x.Tag)),"purpose navigation omits manual sets");
        ClickFacet("自定义");
        Stack("Nav").Children.OfType<Button>().First(x=>x.Content is string&&x.Content.ToString().Contains("手动套装")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Checks.Test(LibraryLink("b:玫瑰")!=null&&p.bundles.Count==3,"manual collections remain available under my groups");
        ClickFacet("用途");
        OutfitMenu("骨妹");Shot("recognized-components",1000,660);
        p.Heroes[cursorMod.Id]="";p.Body[skin.Id]=false;Edited();
        Checks.Test(HeroOf(cursorMod)==""&&!IsBody(skin)&&Outfits("骨妹").Count==0,"manual common and component override inference");
        p.Heroes.Remove(cursorMod.Id);p.Body.Remove(skin.Id);
        p.bundles[cloud.Id]=p.bundles[another.Id]="双主体";
        Edited();
        Checks.Test(Outfits("储君").Count==2&&Report().Contains("多个主体")&&Report().Contains("多套外观"),"shared bundle cannot hide duplicate active bodies");
        SelectLook("储君",Outfits("储君").Single(g=>g.Contains(cloud)));
        Checks.Test(cloud.On&&!another.On&&cursorMod.On&&Dirty.Count==1,"selecting a split body leaves other hero untouched");
        StepPlan(-1);
        p.bundles.Remove(another.Id);p.bundles[find("ShieldOnly").Id]="双主体";Edited();
        Checks.Test(!ForHero("储君").Contains(find("ShieldOnly")),"cross-hero component excluded from switch plan");
        p.Kinds[cloud.Id]="便捷工具";Edited();
        Checks.Test(Purpose(cloud)=="便捷工具"&&IsBody(cloud)&&HeroOf(cloud)=="储君","purpose edits affect filters only");
        p.Body[cloud.Id]=false;Edited();
        var reloaded=Prefs.Load(home);
        Checks.Test(reloaded.WorkshopGuard==2&&!reloaded.Body[cloud.Id]&&reloaded.LegacyHints.Count==0,"manual overrides persist without importing new groups");
        Checks.Test(Dirty.Count==0&&!File.Exists(tx.Last)&&!File.Exists(tx.GuardLast),"classification makes no file changes");
        win.Close();
    }
    internal void CheckLocalUpdates(){
        win.ShowInTaskbar=false;win.ShowActivated=false;win.WindowStartupLocation=WindowStartupLocation.Manual;
        win.Left=-24000;win.Top=-24000;win.Show();win.UpdateLayout();
        var mods=LocalMods();
        Checks.Test(mods.Count==3&&!LocalRepositories(mods).Any()&&p.LocalPages.Count==0,"local update checks default to offline and exclude Workshop");
        var review=mods.Single(m=>m.Id=="SpireReviewInGame");
        var advisor=mods.Single(m=>m.Id=="SpireAdvisor");
        var other=mods.Single(m=>m.Id=="Demo");
        Checks.Test(LocalSource.For(review,p)==null&&LocalSource.For(advisor,p)==null,"id and author alone never bind a repository");
        Checks.Test(LocalSource.Known(review)=="hjhxe/spire-review-ingame"&&LocalSource.Known(advisor)=="YuuLuo/spire-advisor","known sources are suggestions");
        Checks.Test(LocalSource.For(other,p)==null&&LocalSource.For(All.Single(m=>m.Workshop!=""),p)==null,"ignore untrusted manifest and Workshop copies");
        p.LocalPages[LocalSource.Key(other)]="https://example.org/mods/123";
        Checks.Test(!LocalRepositories(mods).Any(),"third-party bookmark is never checked");
        p.LocalPages[LocalSource.Key(review)]=LocalSource.Known(review);
        p.LocalPages[LocalSource.Key(advisor)]=LocalSource.Known(advisor);
        Checks.Test(LocalRepositories(mods).Count()==2,"only explicitly bound GitHub repositories are eligible");
        Checks.Test(LocalSource.For(new Mod{Id=review.Id,Author="Other",Workshop=""},p)==null,"another author does not inherit a built-in source");
        Checks.Test(LocalSource.Parse("https://github.com/Some-Org/tool/releases/tag/v1.2.0").Repo=="Some-Org/tool"&&
            LocalSource.Parse("https://github.com/Some-Org/tool.git").Repo=="Some-Org/tool","normalize repository and tag URLs");
        Checks.Test(LocalSource.Parse("https://example.org/mods/123").Repo==""&&
            new[]{"http://example.org","file:///c:/x","https://evil@github.com/user/repo","https://github.com/x/..",
                "https://github.com/aa","https://example.org/foo?token=123","steam://open","https://127.0.0.1/mod"}.All(x=>LocalSource.Parse(x)==null),
            "bookmarks are manual and unsafe or private links are not accepted");
        var asset=LocalRelease.Parse("{\"tag_name\":\"v0.13.8\",\"draft\":false,\"prerelease\":false,\"assets\":[{\"name\":\"SpireReview-InGame-v0.13.8.zip\",\"digest\":\"sha256:"+new string((char)97,64)+"\"}]}");
        bool refusedReplay=false;
        try{VersionVault.PrepareReview(home,home,home);}catch(IOException){refusedReplay=true;}
        Checks.Test(refusedReplay,"unprepared replay package cannot replace the installed mod");
        Checks.Test(asset.Package!=null&&LocalPackage.Prefix("hjhxe/spire-review-ingame",asset.Package.Name)=="SpireReviewInGame/SpireReviewInGame/"&&LocalPackage.Prefix("other/repo",asset.Package.Name)==null,"only supported release layouts");
        var updated=LocalRelease.Parse("{\"draft\":false,\"prerelease\":false,\"tag_name\":\"v0.13.8\"}");
        var same=LocalRelease.Parse("{\"draft\":false,\"prerelease\":false,\"tag_name\":\"v1.9.0\"}");
        Checks.Test(updated.Newer(review)&&!same.Newer(advisor)&&same.Status(advisor).Contains("一致"),"compare official releases to installed versions");
        Checks.Test(!updated.Newer(advisor)&&updated.Status(advisor).Contains("本地版本更高"),"never recommend downgrade");
        Checks.Test(new LocalRelease{Tag="mod-2026"}.Status(review).Contains("手动")&&
            !new LocalRelease{Error="offline"}.Newer(review),"unknown or offline status never claims current or newer");
        foreach(string invalid in new[]{"{}","{\"draft\":true,\"prerelease\":false,\"tag_name\":\"v1.2.0\"}","{\"draft\":false,\"prerelease\":true,\"tag_name\":\"v1.2.0\"}"}){
            bool rejected=false;
            try{LocalRelease.Parse(invalid);}catch(InvalidDataException){rejected=true;}
            Checks.Test(rejected,"reject invalid or non-stable release");
        }
        Checks.Test(updated.Page(LocalSource.For(review,p))=="https://github.com/hjhxe/spire-review-ingame/releases/tag/v0.13.8","release action opens the matching tag on the chosen repository");
        Checks.Test(LocalRelease.Failure(429).Limited&&LocalRelease.Failure(403).Limited&&!LocalRelease.Failure(404).Limited&&
            LocalRelease.Failure(404).Status(review).Contains("无正式版")&&LocalRelease.Failure(0).Status(review).Contains("失败"),"throttle, missing release and offline stay distinct");
        var cache=new ReleaseCache();
        cache.Remember("test/repo",updated);
        cache.Remember("test/repo",LocalRelease.Failure(429));
        cache.Save(home);
        var remembered=ReleaseCache.Load(home).Recall("test/repo");
        Checks.Test(remembered!=null&&remembered.Cached&&remembered.Newer(review),"rate limit preserves previous success across restarts");
        var now=DateTime.UtcNow;
        var headers=new System.Net.WebHeaderCollection();
        headers["Retry-After"]="120";
        Checks.Test(ReleaseCache.Retry(headers,now)>=now.AddSeconds(120),"respect GitHub retry interval");
        headers["X-RateLimit-Remaining"]="0";
        headers["X-RateLimit-Reset"]=((long)(now.AddMinutes(10)-new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc)).TotalSeconds).ToString();
        Checks.Test(ReleaseCache.Retry(headers,now)>now.AddMinutes(9),"honor quota reset when later than retry interval");
        localResults[LocalSource.For(review,p).Repo]=asset;
        localResults[LocalSource.For(advisor,p).Repo]=same;
        Checks.Test(NewLocal(review)&&!NewLocal(advisor)&&!AmbiguousLocal(advisor),"Workshop sibling never makes the local source ambiguous");
        var duplicate=new Mod{Id=review.Id,Workshop="",Author="copy"};
        All.Add(duplicate);Checks.Test(!NewLocal(review)&&AmbiguousLocal(review),"duplicate local id cannot trigger update prompts");All.Remove(duplicate);
        var before=All.Select(m=>m.On).ToArray();
        var w=LocalWindow();w.WindowStartupLocation=WindowStartupLocation.Manual;w.Left=-24000;w.Top=-24000;w.Show();
        ShotWindow(w,"local-update-checks",636,580);w.Close();
        Checks.Test(refreshLocal==null&&before.SequenceEqual(All.Select(m=>m.On))&&!Dirty.Any(),"updates window never edits switches");
        p.LocalPages[LocalSource.Key(review)]="";
        p.LocalPages[LocalSource.Key(other)]="Org/MyMod";Save();
        var saved=Prefs.Load(home);
        Checks.Test(LocalSource.For(review,saved)==null&&LocalSource.For(other,saved).Repo=="Org/MyMod","persist manual sources and unbinding");
        win.Close();
    }
    internal void CheckLargeLibrary(){
        win.ShowInTaskbar=false;win.ShowActivated=false;win.WindowStartupLocation=WindowStartupLocation.Manual;
        win.Left=-24000;win.Top=-24000;win.Height=660;win.Show();win.UpdateLayout();
        var first=(ListBoxItem)rows.Items[0];
        int end=shown.Count-1;
        var last=(ListBoxItem)rows.Items[end];
        Checks.Test(first.Content!=null&&last.Content==null,"library defers offscreen controls");
        var scroll=ChildScroll(rows);
        var content=(DockPanel)first.Content;
        var toggle=content.Children.OfType<Button>().First();
        ((StackPanel)content.Children[content.Children.Count-1]).Children.OfType<TextBlock>().First().Text=new string('外',90);
        win.Width=1500;win.UpdateLayout();win.Width=960;win.UpdateLayout();
        var right=toggle.TranslatePoint(new Point(toggle.ActualWidth,0),scroll).X;
        Checks.Test(toggle.ActualWidth>40&&right<=scroll.ViewportWidth&&right>scroll.ViewportWidth-24,
            "long library keeps the full switch visible when narrowed to minimum width");
        rows.SelectedIndex=end;rows.ScrollIntoView(last);win.UpdateLayout();
        var offset=scroll.VerticalOffset;
        Checks.Test(last.Content!=null&&last.ActualHeight==first.ActualHeight&&offset>0,"last row materializes with normal layout");
        var selected=shown[end];
        Navigate("star");Browse(false);win.UpdateLayout();
        Checks.Test(Selected.Single()==selected&&Math.Abs(scroll.VerticalOffset-offset)<1,"back restores pixel offset and selection in long list");
        rows.SelectAll();Checks.Test(Selected.Count==All.Count,"select all includes offscreen rows");
        rows.SelectedIndex=-1;query.Text="Sample000";win.UpdateLayout();
        Checks.Test(shown.Count==1&&shown[0].Id=="Sample000"&&scroll.VerticalOffset==0,"search resets virtual scroll");
        query.Clear();win.UpdateLayout();
        Checks.Test(shown.Count==All.Count&&scroll.VerticalOffset==0&&((ListBoxItem)rows.Items[0]).Content!=null,"clearing search restores first page");
        CheckLibraryGroups();
        win.Close();
    }
    void CheckLibraryGroups(){
        p.categories["工具"]=new List<string>{"AI","简单工具","空组"};
        var ordered=All.OrderBy(m=>m.Id).ToArray();
        for(int i=0;i<ordered.Length;i++){
            var m=ordered[i];
            p.cats[m.Id]=i<60?"工具/AI":i<110?"工具/简单工具":"工具";
            m.Decorate(p);
        }
        p.Closed.Add("工具");
        Navigate("c:工具");win.UpdateLayout();
        var scroll=ChildScroll(rows);
        Checks.Test(libraryGroups.Select(g=>g.Key).SequenceEqual(new[]{"工具/AI","工具/简单工具","工具/空组","工具"})&&
            shown.Count==120&&shown.Distinct().Count()==120&&shown.Take(60).All(m=>m.Category=="工具/AI"),
            "parent lists children in sidebar order, then direct mods exactly once");
        Checks.Test(libraryGroups[0].Header.ActualWidth>300&&((ListBoxItem)rows.Items[119]).Content==null,
            "group headers are visible while distant rows stay virtualized");
        Action<int> toggle=i=>{
            libraryGroups[i].Header.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));win.UpdateLayout();
        };
        rows.SelectAll();toggle(0);
        Checks.Test(p.Closed.Contains("工具")&&shown.Count==60&&Selected.Count==60&&Selected.All(m=>m.Category!="工具/AI"),
            "folding removes hidden mods from selection independent of sidebar ("+shown.Count+" visible, "+Selected.Count+" selected)");
        rows.UnselectAll();Btn("SelectAll").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Checks.Test(Selected.Count==60&&Selected.All(shown.Contains),"select all targets only expanded rows");
        AnswerDialog(false);ChooseCommand(GroupMenu("c:工具"),"停用组内 120 项");
        Checks.Test(!Dirty.Any(),"whole parent asks before editing collapsed children");
        rows.SelectedIndex=4;var selected=Selected.Single();
        Navigate("c:工具/AI");
        Checks.Test(libraryGroups.Count==0&&shown.Count==60,"direct child opens a plain list");
        Browse(false);win.UpdateLayout();
        Checks.Test(shown.Count==60&&Selected.Single()==selected&&foldedGroups.Contains("工具/AI"),
            "back restores parent folds and selection");
        query.Text="Sample000";win.UpdateLayout();
        Checks.Test(libraryGroups.Count==1&&shown.Single().Id=="Sample000","search temporarily reveals matches inside a folded group");
        query.Text="no-such-mod";win.UpdateLayout();
        Checks.Test(libraryGroups.Count==0&&Stack("Empty").IsVisible,"empty search has no blank groups");
        query.Clear();win.UpdateLayout();
        Checks.Test(shown.Count==60&&libraryGroups.Count==4&&!libraryGroups[2].Header.IsEnabled,"clearing search restores folds and empty child headers");
        toggle(1);toggle(3);
        Checks.Test(shown.Count==0&&Selected.Count==0&&!Stack("Empty").IsVisible&&libraryGroups.All(g=>g.Header.ActualHeight>0),
            "fully folded groups remain reachable and clear stale selection");
        toggle(0);
        Checks.Test(shown.Count==60&&rows.Items.Count==60&&Selected.Single().Category=="工具/AI","reopening restores only the chosen child");
        rows.SelectedIndex=59;rows.ScrollIntoView(rows.SelectedItem);win.UpdateLayout();
        Checks.Test(scroll.VerticalOffset>0&&((ListBoxItem)rows.SelectedItem).Content!=null,"grouped list reaches last visible mod");
        SetMods(Selected,false);win.UpdateLayout();
        Checks.Test(Dirty.Count==1&&shown.Count==60&&Selected.Single()==Dirty.Single(),"redraw preserves expanded rows and switch selection");
        StepPlan(-1);Navigate("all");
    }
    internal void CheckSetup(){
        win.ShowInTaskbar=false;win.WindowStartupLocation=WindowStartupLocation.Manual;win.Left=-24000;win.Top=-24000;win.Show();
        Checks.Test(!gameReady&&Btn("Reset").Content.ToString()=="选择游戏目录","missing game directs player to folder selection");
        Shot("setup",960,580);
        Checks.Test(!Btn("Launch").IsVisible&&!Btn("Import").IsVisible,"one primary setup action");
        var game=Directory.CreateDirectory(Path.Combine(home,"Game")).FullName;
        File.WriteAllText(Path.Combine(game,"SlayTheSpire2.exe"),"");
        win.Dispatcher.BeginInvoke(new Action(()=>{
            var dialog=win.OwnedWindows.OfType<Window>().Single();
            var panel=(StackPanel)((Border)dialog.Content).Child;
            panel.Children.OfType<TextBox>().Single().Text=game;
            var actions=(StackPanel)panel.Children[panel.Children.Count-1];
            actions.Children.OfType<Button>().Single(x=>x.IsDefault).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }),System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        Btn("Reset").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Checks.Test(Prefs.Load(home).Game==game,"game folder saved from setup dialog");
        Checks.Test(gameReady&&Btn("Reset").Content.ToString()=="安装 ZIP","empty library offers install after finding game");
        Shot("empty",960,580);
        ShowOrder();
        Checks.Test(InOrder&&orderEditor==null&&Find<Border>("OrderHost").Child!=null,"missing records offer in-page recovery");
        Shot("order-empty",960,580);Browse(false);
        win.Close();
    }
    public void CheckHome(){
        win.ShowInTaskbar=false;win.WindowStartupLocation=WindowStartupLocation.Manual;win.Left=-24000;win.Top=-24000;win.Show();
        Checks.Test(section=="all"&&Txt("Title").Text=="模组库"&&shown.Count==All.Count,"first run opens the full mod library");
        Checks.Test(win.Title==Product.Title+" "+Product.Version&&Txt("ProductName").Text==Product.Name&&
            Txt("ProductCaption").Text.Contains(Product.Version),"product identity matches the window and sidebar");
        Checks.Test(p.Facet=="用途","legacy hero filters fall back to library purposes");
        win.Height=580;
        var nav=Find<ScrollViewer>("NavScroll");win.UpdateLayout();
        var beforeScroll=Stack("MainNav").TranslatePoint(new Point(),win);
        nav.ScrollToBottom();win.UpdateLayout();
        Checks.Test(nav.VerticalOffset>0&&Stack("MainNav").TranslatePoint(new Point(),win).Y<beforeScroll.Y,
            "primary navigation and categories scroll as one column");
        nav.ScrollToTop();
        CheckSidebar();
        OrderDemo(false);
        Shot("library",1200,760);
        Shot("library-small",960,580);
        Checks.Test(Btn("Apply").Visibility==Visibility.Collapsed&&Txt("LaunchText").Text=="启动游戏","clean library prioritizes play");
        var vanilla=Btn("Vanilla");
        Checks.Test(vanilla.IsVisible&&vanilla.TranslatePoint(new Point(vanilla.ActualWidth,0),win).X<=Btn("Launch").TranslatePoint(new Point(),win).X,
            "vanilla stays inside the footer left of normal launch");
        AnswerDialog(false);vanilla.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Checks.Test(launchGrace==DateTime.MinValue&&!Dirty.Any(),"cancel vanilla launch leaves plan intact");
        var selectedMod=Selected.Single();SetMods(new[]{selectedMod},!selectedMod.On);
        Checks.Test(Txt("LaunchText").Text=="应用并启动"&&Btn("Apply").IsVisible,"pending edits explain launch effect");
        Shot("library-pending",960,580);
        Btn("Settings").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Checks.Test(InSettings&&IsDashboard&&shown.Count==0&&section=="settings","settings opens on paths");
        Shot("settings",1200,760);
        var coverOption=(StackPanel)((Border)Stack("Looks").Children[2]).Child;
        coverOption.Children.OfType<Button>().Single().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Checks.Test(Prefs.Load(home).OfflineCovers&&Dirty.Single()==selectedMod,"local-only covers preference survives save and preserves planned switches");
        var tabs=(StackPanel)Stack("StudioTop").Children[0];
        ((Button)tabs.Children[1]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Checks.Test(section=="settings-updates"&&!Btn("Launch").IsVisible,"settings tabs separate update controls from play");
        Shot("settings-updates",960,580);
        Browse(false);Browse(false);
        Checks.Test(section=="all"&&Selected.Single()==selectedMod&&Dirty.Single()==selectedMod,"settings preserves selection and edits");
        StepPlan(-1);
        Navigate("share");Shot("share",1200,760);
        SaveSnapshot("常用组合",false);SaveSnapshot("常用组合",true);
        Checks.Test(Snapshots().Count==1,"duplicate automatic snapshots collapsed");
        var shareCode=ShareCode.Encode(cat);
        var first=All.First();SetMods(new[]{first},!first.On);
        AnswerDialog(false);CompareCode(shareCode,"test");
        Checks.Test(Dirty.Count==1,"cancel import without changes");
        AnswerDialog(true);CompareCode(shareCode,"test");
        Checks.Test(!Dirty.Any(),"accepted code updates the plan only");
        StepPlan(-1);Checks.Test(Dirty.Count==1,"import undo");
        StepPlan(1);Navigate("all");Shot("library-small",960,580);
        Checks.Test(Txt("ProductCaption").ActualHeight>0&&Txt("ProductCaption").DesiredSize.Width<=Find<ColumnDefinition>("NavWidth").ActualWidth-18,"compact sidebar shows product caption");
        win.Close();
    }
    public void CheckUI(){
        Checks.Test(section=="studio","returning players retain their chosen outfit page");
        Console.WriteLine("Mods {0} enabled {1} categories {2} bundles {3} presets {4} notes {5} errors {6}",All.Count,All.Count(m=>m.On),p.categories.Count,p.bundles.Values.Distinct().Count(),p.presets.Count,p.notes.Count,Report());
        win.ShowInTaskbar=false;win.WindowStartupLocation=WindowStartupLocation.Manual;win.Left=-24000;win.Top=-24000;win.Show();
        Navigate("studio");Shot("studio",1320,840);
        OutfitMenu("储君");
        Checks.Test(Dirty.Count==0,"open editor without changes");
        var sets=Outfits("储君");
        var chosen=sets.Single(g=>g.Count==4);
        var plan=OutfitPlan(sets,chosen);
        var extra=All.Single(x=>x.Id=="RegentFX");
        Checks.Test(!plan.ContainsKey(extra)&&extra.On,"independent animation retained");
        SelectLook("储君",chosen);
        Checks.Test(Dirty.Count==5&&plan.All(k=>k.Key.On==k.Value)&&All.Where(m=>!plan.ContainsKey(m)).All(m=>!m.Dirty),"outfit switch scope");
        Shot("editor",1320,840);Shot("editor-small",970,620);
        var card=chosen.Single(x=>x.Id=="AmberCards");
        SetMods(new[]{card},false);
        Checks.Test(!card.On&&Dirty.Count==4,"individual components");
        StepPlan(-1);Checks.Test(Dirty.Count==5&&card.On,"undo component");
        StepPlan(-1);Checks.Test(Dirty.Count==0,"undo entire outfit");
        StepPlan(1);Checks.Test(Dirty.Count==5,"redo entire outfit");
        var look=new SavedLook{Hero="储君",Name="晨曦",Switches=ForHero("储君").ToDictionary(x=>x.Id,x=>x.On)};
        UpdateLook(look,false);LoadLooks();
        Checks.Test(looks.Count==1&&LookPlan(looks[0]).Count==6,"saved look roundtrip");
        p.Heroes[card.Id]="铁甲战士";card.Bundle="";
        Checks.Test(!LookPlan(looks[0]).ContainsKey(card),"do not apply a moved component");
        p.Heroes.Remove(card.Id);card.Decorate(p);
        StepPlan(-1);SetMods(new[]{card},true);
        Checks.Test(!Btn("RedoPlan").IsEnabled&&Dirty.Count==1,"new edit drops redo branch");
        StepPlan(-1);
        SelectLook("储君",chosen);SetMods(new[]{card},false);
        Shot("preview",1320,840);
        var file=Path.Combine(home,"cover.png");File.Copy(@"tests\preview.png",file);
        covers[CoverKey(chosen)]=file;Data.Write(CoverFile,covers);
        images.Clear();LoadCovers();
        Checks.Test(Cover(chosen)!=null&&Cover(sets.Single(g=>g.Count==1))==null,"local cover per outfit");
        Draw();File.Delete(file);Checks.Test(Cover(chosen)==null,"missing cover fallback and no file lock");
        covers.Clear();
        Navigate("studio");Shot("plan",1320,840);
        RestorePlan(All);
        Navigate("all");Shot("main",1320,840);
        Shot("small",982,622);
        var sc=ChildScroll(rows);sc.ScrollToVerticalOffset(80);win.UpdateLayout();
        double savedOffset=sc.VerticalOffset;
        Navigate("presets");Browse(false);win.UpdateLayout();
        Checks.Test(savedOffset>0&&Math.Abs(ChildScroll(rows).VerticalOffset-savedOffset)<1,"back restores list scroll");
        if(All.Count>0){
            var item=All.First();query.Text=item.Id;
            Checks.Test(shown.Contains(item),"search");
            SetMods(new[]{item},!item.On);
            Navigate("dirty");Checks.Test(Dirty.Count==1&&shown.Count==1,"staging only");
            RestorePlan(new[]{item});Navigate("all");
            rows.SelectAll();Checks.Test(Selected.Count==All.Count,"multi-select");
        }
        TestMenus();TestBrowsing();CheckWorkshop();win.Close();
        var saved=Prefs.Load(home);Checks.Test(saved.cats.Count==p.cats.Count&&saved.presets.Count==p.presets.Count,"roundtrip");
    }
}
public static class Checks {
    public static void Test(bool pass,string title){if(!pass)throw new Exception(title);Console.WriteLine("PASS "+title);}
    static void SkinChangerFixture(string dir){
        var workshop=Directory.CreateDirectory(Path.Combine(dir,"workshop")).FullName;
        var folder=Directory.CreateDirectory(Path.Combine(workshop,SkinIntegration.Item)).FullName;
        var local=Directory.CreateDirectory(Path.Combine(dir,"mods")).FullName;
        var p=new Prefs{Game=dir,Workshop=workshop};
        p.bundles["NorthRegentSkin"]=p.bundles["RegentCardArt"]="月河";
        p.Save(dir);
        File.WriteAllText(Path.Combine(dir,"SlayTheSpire2.exe"),"");
        File.WriteAllText(Path.Combine(folder,"SkinChanger.json"),Manifest(SkinIntegration.Id).Replace("\"name\":\"Gurio.SkinChanger\"","\"name\":\"Skin Changer\""));
        foreach(var id in new[]{"NorthRegentSkin","SouthRegentSkin","RegentCardArt","Helper"})
            File.WriteAllText(Path.Combine(local,id+".json"+(id=="RegentCardArt"?".off":"")),Manifest(id));
        File.WriteAllText(Path.Combine(dir,"godot.log"),"[INFO] Finished mod initialization for 'Example' ("+SkinIntegration.Id+").\n");
        new Manager(dir,false).CheckSkinChanger();
    }
    static void ResourceFixture(string dir){
        var token=System.Threading.CancellationToken.None;
        var mixed=ResourceProfile.Analyze(new[]{"Demo/animations/characters/silent/hero.skel.import","images/card_portraits/regent/card.png.import","images/packed/card_portraits/regent/other.webp","localization/en/characters.json"},token);
        Test(mixed.Kind=="角色外观"&&mixed.Hero=="静默猎手"&&mixed.Counts["卡图"]==2&&mixed.Counts["文本"]==1,"mixed pack separates body from card targets");
        Test(ResourceProfile.Analyze(new[]{"characters/custom/walk.skel","addons/ui.cs","characters/ironclad/draft.txt",".godot/imported/characters/fool/hero.skel"},token).Kind=="","ignore unknown heroes, scripts and imported caches");
        var two=ResourceProfile.Analyze(new[]{"characters/regent/one.skel","characters/defect/two.skel"},token);
        Test(two.Multiple&&two.Hero=="","ambiguous skeleton paths not assigned to one hero");
        Test(ResourceProfile.Analyze(new[]{"card_art/necrobinder/icon.webp"},token).Hero=="骨妹","card target from exact directory");
        Test(ResourceProfile.Analyze(new[]{"ui/icons/map.png.import"},token).Kind=="界面与图标","icons classified from pack");
        Test(ResourceProfile.Analyze(new[]{"fx/frames/hand/0001.png.import"},token).Kind=="特效与动画","frame sequence classified separately");
        Test(ResourceProfile.Analyze(new[]{"localization/en/hero.json"},token).Kind=="文本与翻译","language resources recognized");
        var p=new Prefs{Game=dir,Workshop=""};p.Save(dir);File.WriteAllText(Path.Combine(dir,"SlayTheSpire2.exe"),"");
        foreach(var id in new[]{"Example","RegentSkin","Sts2SkinManager"}){
            var package=Directory.CreateDirectory(Path.Combine(dir,"mods",id)).FullName;
            File.WriteAllText(Path.Combine(package,id+".json"),Manifest(id));
            if(id=="Sts2SkinManager")continue;
            using(var w=new BinaryWriter(File.Create(Path.Combine(package,id+".pck")))){
                w.Write(0x43504447);w.Write(2);w.BaseStream.Position=96;
                bool first=id=="Example";
                var paths=new List<string>{"shared/a.tres","shared/b.tres",first?"card_art/regent/key.png.import":"card_art/regent/key.png"};
                if(first){paths.Add("characters/regent/base.skel.import");paths.Add("shared/b.tres.import");paths.Add("local.tres");paths.Add("local.tres.remap");}
                w.Write(paths.Count);
                foreach(var key in paths){
                    var encoded=System.Text.Encoding.UTF8.GetBytes(key);
                    w.Write(encoded.Length);w.Write(encoded);w.Write(0L);w.Write(1L);w.Write(Enumerable.Repeat((byte)(first?1:2),16).ToArray());w.Write(0);
                }
            }
        }
        var cat=Catalog.Load(p,false);
        var scan=ResourceScan.Run(cat.All,token);
        Test(scan.Groups.Count==1&&scan.Groups[0].Mods.Count==2&&scan.Conflicts.Count==3,"overlap group deduplicates owners and ignores self-collisions");
        Test(scan.Groups[0].Different==1&&scan.Groups[0].Unknown==2,"indirect paths are hints, not known differences");
        Test(scan.Conflicts.All(x=>!x.Contains("local.tres"))&&scan.Summary().Contains("3 条潜在覆盖"),"summary reports logical paths only");
        new Manager(dir,false).ProfileChecks();
    }
    [STAThread] public static int Main(string[] args){
        var dir=Path.Combine(Path.GetTempPath(),"spire-test-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(dir);
        try {
            new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
            SkinChangerFixture(Directory.CreateDirectory(Path.Combine(dir,"switcher")).FullName);
            ResourceFixture(Directory.CreateDirectory(Path.Combine(dir,"resources")).FullName);
            if(args.Length==1&&args[0]=="--resources"){
                RecognitionFixture(Directory.CreateDirectory(Path.Combine(dir,"recognition")).FullName);
                return 0;
            }
            NativeSwitches(Directory.CreateDirectory(Path.Combine(dir,"switches")).FullName);
            LocalUpdateFixture(Directory.CreateDirectory(Path.Combine(dir,"localUpdate")).FullName);
            var setup=Directory.CreateDirectory(Path.Combine(dir,"setup")).FullName;
            new Prefs{Game=setup,Workshop=""}.Save(setup);
            new Manager(setup,false).CheckSetup();
            TestAtlas(Directory.CreateDirectory(Path.Combine(dir,"atlas")).FullName);
            CheckSwitchPlan();
            TestOrder(Directory.CreateDirectory(Path.Combine(dir,"order")).FullName);
            LibraryFixture(Directory.CreateDirectory(Path.Combine(dir,"library")).FullName);
            var many=Directory.CreateDirectory(Path.Combine(dir,"large")).FullName;
            var prefsMany=new Prefs{Game=many,Workshop=Directory.CreateDirectory(Path.Combine(many,"workshop")).FullName};
            File.WriteAllText(Path.Combine(many,"SlayTheSpire2.exe"),"");
            var modsMany=Directory.CreateDirectory(Path.Combine(many,"mods")).FullName;
            for(int i=0;i<120;i++){
                string id="Sample"+i.ToString("000");
                File.WriteAllText(Path.Combine(modsMany,id+".json"),Manifest(id));
            }
            prefsMany.Save(many);new Manager(many,false).CheckLargeLibrary();
            string fixture=Path.Combine(dir,"fixture");
            Directory.CreateDirectory(fixture);Fixture(fixture);
            new Manager(fixture,false).CheckUI();
            RecognitionFixture(Directory.CreateDirectory(Path.Combine(dir,"recognition")).FullName);
            Core(dir);
            Test(ModVersion.Compare("0.38.5-rc.10","0.38.5-rc.9")>0&&Catalog.Older("v1.2.0-rc.9","1.2.0-rc.10"),"numeric prerelease ordering");
            Test(ModVersion.Compare("1.2.0","1.2.0-rc.41")>0&&ModVersion.Compare("1.2.0+first","1.2.0+second")==0,"release before build labels");
            Test(!ModVersion.Compare("1.2.3-rc..5","1.2.3").HasValue&&!ModVersion.Compare("test","1.2.3").HasValue,"malformed version not ranked");
            Updates(Directory.CreateDirectory(Path.Combine(dir,"updates")).FullName);
            if(Environment.GetEnvironmentVariable("SPIRE_READONLY_TEST")=="1"){
                var clone=Directory.CreateDirectory(Path.Combine(dir,"real")).FullName;
                var prefs=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"STS2-ModManager");
                foreach(var name in new[]{"library-v6.json","data.json","outfits.json","operations.log"})if(File.Exists(Path.Combine(prefs,name)))File.Copy(Path.Combine(prefs,name),Path.Combine(clone,name));
                var real=Catalog.Load(Prefs.Load(clone));
                var audit=ResourceScan.Run(real.All.Where(m=>m.On),System.Threading.CancellationToken.None);
                Console.WriteLine("Active PCK {0} paths {1} overlap {2} skipped {3}",audit.Packs,audit.Paths,audit.Conflicts.Count,audit.Skipped.Count);
                Console.WriteLine("Code size "+ShareCode.Encode(real).Length);
                Console.WriteLine("Known engine metadata "+audit.Metadata.Count);
                new Manager(clone,true,true).Smoke();
            }
            return 0;
        } catch(Exception e){Console.WriteLine(e);return 1;}
        finally{Directory.Delete(dir,true);}
    }
    internal static string Manifest(string id,string deps="[]"){
        return "{\"id\":\""+id+"\",\"name\":\""+id+"\",\"version\":\"1.2.0\",\"has_dll\":true,\"dependencies\":"+deps+"}";
    }
    static void RecognitionFixture(string dir){
        var p=new Prefs{Game=dir,Workshop=Directory.CreateDirectory(Path.Combine(dir,"workshop")).FullName,WorkshopGuard=2};
        File.WriteAllText(Path.Combine(dir,"SlayTheSpire2.exe"),"");
        var local=Directory.CreateDirectory(Path.Combine(dir,"mods")).FullName;
        var item=Directory.CreateDirectory(Path.Combine(p.Workshop,"123")).FullName;
        foreach(var id in new[]{"RoseNecrobinderSkinMod","RoseCursor","RoseNecrobinderCardPortraits","RoseNecrobinderAnimMod"})
            File.WriteAllText(Path.Combine(item,id+".json"+(id=="RoseCursor"?"":".off")),Manifest(id));
        foreach(var id in new[]{"RoseNecrobinderSkinFix","SilentDefectSkin","CloudRegent","SecondRegentSkin","Common","ShieldOnly","RegentCardSkin","Plain","RegentSkinPatch","SilentSkinManager"})
            File.WriteAllText(Path.Combine(local,id+".json"),Manifest(id)
                .Replace("\"name\":\"ShieldOnly\"","\"name\":\"More Ironclad Animations\"")
                .Replace("\"name\":\"CloudRegent\"","\"name\":\"Cloud Regent\",\"description\":\"Regent battle skin with new expressions\"")
                .Replace("\"name\":\"Plain\"","\"name\":\"晨曦\",\"description\":\"静默猎手角色美化，替换战斗立绘\""));
        p.Save(dir);
        new Manager(dir,false).CheckRecognition();
    }
    static void TestOrder(string dir){
        string account=Directory.CreateDirectory(Path.Combine(dir,"one")).FullName;
        string file=Path.Combine(account,"settings.save");
        string a="{\"id\":\"Core\",\"source\":\"mods_directory\",\"is_enabled\":true,\"other\":[{\"t\":\"}, \\\"\"}]}";
        string b="{\"id\":\"More\",\"source\":\"steam_workshop\",\"is_enabled\":true}";
        string c="{\"id\":\"Off\",\"source\":\"mods_directory\",\"is_enabled\":false}";
        string head="{\"other\":{\"mod_list\":[]},\"mod_settings\":{\"mods_enabled\":true,\"mod_list\":[\n ",tail="\n ]},\"volume\":0.89340299812456789,\"键位\":\"保持原样\"}";
        string original=head+a+",\r\n"+b+", "+c+tail;
        var encoding=new System.Text.UTF8Encoding(true);
        File.WriteAllText(file,original,encoding);
        var bytes=File.ReadAllBytes(file);
        Test(NativeOrder.Locate(dir)==file,"locate native settings");
        var doc=NativeOrder.Read(file);
        var core=new Mod{Id="Core",Name="Core",Original=true,Workshop=""};
        var more=new Mod{Id="More",Name="More",Original=true,Workshop="1234"};
        var unknown=new Mod{Id="New",Name="New",Original=true,Workshop=""};
        more.Needs.Add(new Need{Id="Core"});
        var plan=new OrderPlan(doc,new List<Mod>{core,more,unknown},new Session());
        Test(plan.Rows[1].Match==more&&!plan.Rows[2].Enabled&&plan.Unlisted.Single()==unknown,"source matching and unlisted mods");
        Test(doc.Render(plan.Rows).SequenceEqual(bytes),"roundtrip unknown fields BOM and spacing");
        plan.Move(plan.Rows[1],0);
        Test(plan.Changed==2&&plan.Conflicts().Count==1,"dependency inversion detected");
        Test(plan.Fix()&&plan.Changed==0,"repair prerequisite first");
        plan.Step(true);Test(plan.Changed==2,"undo order repair");
        plan.Step(false);Test(plan.Changed==0,"redo order repair");
        plan.Move(plan.Rows.Last(),0);
        bool blocked=false;
        try{doc.Save(dir,plan.Rows,()=>{throw new IOException("busy");});}catch(IOException){blocked=true;}
        Test(blocked&&File.ReadAllBytes(file).SequenceEqual(bytes),"running game blocks writes");
        File.AppendAllText(file," ");
        blocked=false;try{doc.Save(dir,plan.Rows,()=>{});}catch(IOException){blocked=true;}
        Test(blocked&&File.ReadAllText(file)==original+" ","concurrent changes not overwritten");
        File.WriteAllBytes(file,bytes);
        doc.Save(dir,plan.Rows,()=>{});
        Test(File.ReadAllText(file)==head+c+",\r\n"+a+", "+b+tail&&File.ReadAllBytes(doc.Backup(dir)).SequenceEqual(bytes),"atomic reorder and exact backup");
        var latest=NativeOrder.Read(file);var back=latest.Previous(dir);
        latest.Save(dir,back,()=>{});
        Test(File.ReadAllBytes(file).SequenceEqual(bytes),"restore original bytes");
        File.WriteAllText(file,original.Replace("0.89340299812456789","0.4").Replace("false","true"));
        latest=NativeOrder.Read(file);latest.Save(dir,latest.Previous(dir),()=>{});
        Test(File.ReadAllText(file).Contains("0.4")&&NativeOrder.Read(file).Saved.All(x=>x.Enabled),"restore does not revert unrelated settings or switches");
        core.Needs.Add(new Need{Id="More"});
        var cycle=new OrderPlan(doc,new List<Mod>{core,more},new Session());
        Test(!cycle.Fix()&&cycle.Changed==0,"cycle does not mutate plan");
        File.WriteAllText(file,head+a+","+b+tail);
        blocked=false;try{NativeOrder.Read(file).Previous(dir);}catch(IOException){blocked=true;}
        Test(blocked,"backup set mismatch blocked");
        File.WriteAllText(file,head+a+","+a+tail);
        blocked=false;try{NativeOrder.Read(file);}catch(InvalidDataException){blocked=true;}
        Test(blocked,"ambiguous order blocked");
        File.WriteAllText(Path.Combine(Directory.CreateDirectory(Path.Combine(dir,"two")).FullName,"settings.save"),original);
        blocked=false;try{NativeOrder.Locate(dir);}catch(IOException){blocked=true;}
        Test(blocked,"multiple accounts never auto selected");
    }
    static void LibraryFixture(string dir){
        var p=new Prefs{Game=dir};
        File.WriteAllText(Path.Combine(dir,"SlayTheSpire2.exe"),"");
        var mods=Directory.CreateDirectory(Path.Combine(dir,"mods")).FullName;
        var data=new[]{
            new[]{"MapNotes","地图笔记","便捷工具","在地图上为路线添加标记，随时回看下一层的选择。"},
            new[]{"MoreEvents","旅途奇遇","玩法内容","为旅途增加新的事件。"},
            new[]{"CardSearch","卡牌速查","便捷工具","按关键词筛选卡牌。"},
            new[]{"Clock","战斗计时","界面与图标","在回合结束时显示用时。"},
            new[]{"FasterLoad","加载优化","性能与修复","优化资源加载。"},
            new[]{"FontPack","清晰字体","文本与翻译","调整中文字体。"},
            new[]{"RegentSkin","储君 · 晨光","角色外观","替换储君的外观。"},
            new[]{"SampleLib","共享组件库","前置库","为其他模组提供公共组件。"}
        };
        for(int i=0;i<data.Length;i++){
            var row=data[i];string id=row[0];
            p.Kinds[id]=row[2];if(i<2)p.stars[id]=true;
            Data.Write(Path.Combine(mods,id+".json"+(i==3||i==6?".off":"")),
                new{id=id,name=row[1],description=row[3],author="Spire Atlas Demo",version="1.2.0",has_dll=true});
        }
        p.Facet="角色";p.Save(dir);new Manager(dir,false).CheckHome();
    }
    static void Fixture(string dir){
        var p=new Prefs{Game=dir,Start="studio"};
        File.WriteAllText(Path.Combine(dir,"SlayTheSpire2.exe"),"");
        var mods=Directory.CreateDirectory(Path.Combine(dir,"mods")).FullName;
        p.categories.Add("角色外观",new List<string>{"储君","铁甲战士"});
        p.categories.Add("卡面与图标",new List<string>());
        p.categories.Add("特效动画",new List<string>());
        p.Closed.Add("角色外观");
        string[] ids={"NightRegent","AmberRegent","AmberCards","AmberIcons","AmberText","RegentFX","IroncladGlass","Common"};
        string[] names={"夜幕王冠","琥珀王庭 · 外观","琥珀王庭 · 卡面","琥珀王庭 · 图标","琥珀王庭 · 文本","星芒 · 战斗动画","赤铜之铠","通用工具"};
        for(int i=0;i<ids.Length;i++){
            string id=ids[i];var data=Manifest(id).Replace("\"name\":\""+id+"\"","\"name\":\""+names[i]+"\"");
            File.WriteAllText(Path.Combine(mods,id+".json"+(i>=1&&i<=4?".off":"")),data);
            if(i<=1)p.cats[id]="角色外观/储君";
            if(i>=1&&i<=4)p.bundles[id]="琥珀王庭";
            if(i>=2&&i<=4)p.cats[id]="卡面与图标";
        }
        p.cats["RegentFX"]="特效动画";p.cats["IroncladGlass"]="角色外观/铁甲战士";
        p.stars["Common"]=true;p.Save(dir);
    }
    // Exercise the same engine without constructing a window or running a draw.
    static void LocalUpdateFixture(string dir){
        var prefs=new Prefs{Game=dir,Workshop=Directory.CreateDirectory(Path.Combine(dir,"workshop")).FullName};
        File.WriteAllText(Path.Combine(dir,"SlayTheSpire2.exe"),"");
        var mods=Directory.CreateDirectory(Path.Combine(dir,"mods")).FullName;
        foreach(var item in new[]{
                new[]{"SpireReviewInGame","尖塔复盘","SpireReview","0.11.0"},
                new[]{"SpireAdvisor","SpireAdvisor — AI Advisor & Auto-Play","YuuLuo","1.9.0"},
                new[]{"Demo","地图笔记","Demo Studio","1.0.0"}})
            Data.Write(Path.Combine(mods,item[0]+".json"),new{id=item[0],name=item[1],author=item[2],version=item[3],has_dll=true,update_url="https://example.org"});
        var workshop=Directory.CreateDirectory(Path.Combine(prefs.Workshop,"111222333")).FullName;
        File.WriteAllText(Path.Combine(workshop,"SpireAdvisor.json.off"),Manifest("SpireAdvisor"));
        Data.Write(Path.Combine(dir,"library-v6.json"),new{prefs.Game,prefs.Workshop,CheckLocalMods=true});
        new Manager(dir,false).CheckLocalUpdates();
    }
    static void TestAtlas(string dir){
        var sample=Directory.CreateDirectory(Path.Combine(dir,"example")).FullName;
        File.WriteAllText(Path.Combine(sample,"scores.json"),"{\"version\":1,\"ratings\":[]}");
        File.WriteAllText(Path.Combine(sample,"broken.json"),"{\"version\":2,\"has_dll\":true}");
        var seen=new Catalog();seen.Scan(sample,sample,false);
        Test(seen.DataFiles.SetEquals(new[]{"scores.json"})&&seen.All.Count==0,"auxiliary data separate from incomplete mod manifests");
        string release="{\"tag_name\":\"v7.0.1\",\"draft\":false,\"prerelease\":false}";
        Test(ReleaseUpdate.Parse(release)=="7.0.1","stable release tag");
        foreach(var invalid in new[]{release.Replace("v7.0.1","v7/../1"),release.Replace("false","true")}){
            bool rejected=false;try{ReleaseUpdate.Parse(invalid);}catch(InvalidDataException){rejected=true;}
            Test(rejected,"reject invalid or preview release");
        }
        var bytes=System.Text.Encoding.ASCII.GetBytes("abc");
        string sums="ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad  A.zip\r\n";
        Test(ReleaseUpdate.Verify(sums,"A.zip",bytes)&&!ReleaseUpdate.Verify(sums,"B.zip",bytes)&&
            !ReleaseUpdate.Verify(sums+sums,"A.zip",bytes)&&!ReleaseUpdate.Verify(sums,"A.zip",new byte[]{1}),"update checks exact asset and SHA-256");
        string game=Directory.CreateDirectory(Path.Combine(dir,"game")).FullName;
        File.WriteAllText(Path.Combine(game,"SlayTheSpire2.exe"),"");
        var folder=Directory.CreateDirectory(Path.Combine(game,"mods","Test")).FullName;
        string json=Path.Combine(folder,"Test.json"),payload=Path.Combine(folder,"Test.dat");
        File.WriteAllText(json,Manifest("Test"));File.WriteAllText(payload,"old");
        var vault=new VersionVault(game,Mod.Parse(json,""));
        string original=vault.Backup();
        File.Move(json,json+".off");json+=".off";
        File.WriteAllText(json,Manifest("Test").Replace("1.2.0","2.0.0"));File.WriteAllText(payload,"new");
        var newer=new VersionVault(game,Mod.Parse(json,""));
        newer.Restore(original);
        Test(File.ReadAllText(payload)=="old"&&Mod.Parse(json,"").FileOff,"restore old package and preserve disabled switch");
        vault=new VersionVault(game,Mod.Parse(json,""));
        var rollback=vault.History().Single(x=>x.Value.Version=="2.0.0").Key;
        vault.Restore(rollback);
        Test(File.ReadAllText(payload)=="new"&&Mod.Parse(json,"").Version=="2.0.0","rollback itself is reversible");
        File.WriteAllText(Path.Combine(original,"package","Test.dat"),"tampered");
        bool blocked=false;try{newer.Restore(original);}catch(IOException){blocked=true;}
        Test(blocked&&File.ReadAllText(payload)=="new","modified backup cannot replace active package");
        blocked=false;try{new VersionVault(game,Mod.Parse(json,"123"));}catch(IOException){blocked=true;}
        Test(blocked,"workshop excluded from local version switch");
        File.WriteAllText(Path.Combine(folder,"Other.json"),Manifest("Other"));
        blocked=false;try{newer.Backup();}catch(IOException){blocked=true;}
        Test(blocked,"shared directories cannot be swapped");
        var one=new Mod{Id="山河",Name="Private",Note="private note",Workshop="1234",Version="2.1",Original=false,On=true};
        var two=new Mod{Id="Map",Name="Map",Workshop="",Version="1",Original=true,On=false};
        var cat=new Catalog{All=new List<Mod>{one,two},GameVersion="0.115"};
        string code=ShareCode.Encode(cat);
        var share=ShareCode.Decode(code);
        Test(share.Entries.Single().Id==one.Id&&share.Compare(cat).Changes.Count==0,"share code round trip");
        Test(ShareCode.Decode(AtlasSnapshot.Capture(cat,"before",true).Code).Entries.Single().Id==two.Id,"snapshot uses actual switches");
        one.Note="edited";one.Name="other";Test(ShareCode.Encode(cat)==code,"no personal metadata in code");
        one.On=false;two.On=true;one.Version="2.2";
        var diff=share.Compare(cat);
        Test(diff.Versions.Count==1&&diff.Changes[one]&&!diff.Changes[two]&&!one.On&&two.On,"diff reveals version mismatch without mutation");
        one.Workshop="456";
        Test(share.Compare(cat).Missing.Single().Workshop=="1234"&&!share.Compare(cat).Compatible,"same ID different workshop blocked");
        one.Workshop="1234";one.Pair=true;
        Test(share.Compare(cat).Problems.Count>0,"ambiguous manifest blocks import");
        foreach(string bad in new[]{"bad",code.Substring(0,15),code.Substring(0,5)+"ZZ"+code.Substring(7),new string('x',70000)}){
            bool refused=false;try{ShareCode.Decode(bad);}catch(InvalidDataException){refused=true;}
            Test(refused,"reject malformed share code");
        }
        var mods=new List<Mod>();
        for(int v=2;v<=3;v++){
            string id="Pack"+v;
            string file=Path.Combine(dir,id+".json");
            File.WriteAllText(file,Manifest(id));mods.Add(Mod.Parse(file,""));
            using(var w=new BinaryWriter(File.Create(Path.Combine(dir,id+".pck")))){
                w.Write(0x43504447);w.Write(v);w.Write(4);w.Write(5);w.Write(0);w.Write(0);w.Write(0L);
                if(v==3)w.Write(128L);
                w.BaseStream.Position=v==2?96:128;w.Write(5);
                for(int i=0;i<5;i++){
                    string path=i==3?"project.binary":i==4?".godot/uid_cache.bin":"res://demo/"+i;
                    w.Write(path.Length);w.Write(System.Text.Encoding.UTF8.GetBytes(path));w.Write(0L);w.Write(1L);
                    w.Write(Enumerable.Repeat((byte)(i==0?v:i==1?1:0),16).ToArray());w.Write(0);
                }
            }
        }
        var rs=ResourceScan.Run(mods,System.Threading.CancellationToken.None);
        Test(rs.Packs==2&&rs.Paths==10&&rs.Metadata.Count==2&&rs.Identical==1&&rs.Conflicts.Count==2,"PCK 2 and 3 separate known identical paths");
        File.WriteAllBytes(Path.Combine(dir,"Pack2.pck"),new byte[4]);
        rs=ResourceScan.Run(mods,System.Threading.CancellationToken.None);
        Test(rs.Skipped.Count==1&&rs.Packs==1&&!rs.Conflicts.Any(),"corrupt PCK excluded, remaining scan complete");
        var log=Path.Combine(dir,"case.log");
        File.WriteAllLines(log,new[]{"[ERROR] Failed to initialize mod 'Sample-1'","[INFO] Skipping loading mod B, it is set to disabled in settings"});
        var s=Session.Read(log);
        Test(s.Failed.Contains("Sample-1")&&s.Disabled.Contains("B")&&!s.Complete,"distinguish initialization error from disabled mod");
    }
    static void CheckSwitchPlan(){
        Func<string,Mod> row=id=>new Mod{Id=id,Name=id,File=id+".json",Workshop="1",Account="one",Original=false,On=false};
        var a=row("A");var b=row("B");var c=row("C");
        var original=new Catalog{All=new List<Mod>{a,b,c}};
        var plan=new SwitchPlan();plan.Reset(original);
        plan.Edit(new Dictionary<Mod,bool>{{a,true}});
        plan.Edit(new Dictionary<Mod,bool>{{b,true},{c,true}});
        Test(plan.Step(-1)&&a.On&&!b.On&&!c.On,"one edit equals one step without rendering");
        Test(!plan.Edit(new Dictionary<Mod,bool>{{a,true}})&&plan.CanRedo,"no-op retains redo");
        var fresh=new Catalog{All=new List<Mod>{row("C"),row("New"),row("B"),row("A")}};
        plan.Rebase(fresh);
        Test(fresh.All.Single(m=>m.On).Id=="A"&&plan.Step(1)&&fresh.All.Count(m=>m.On)==3&&!fresh.All[1].On,"reordered scan keeps redo and excludes new file");
        bool refused=false;
        try{plan.Edit(new Dictionary<Mod,bool>{{fresh.All[1],true},{a,false}});}catch(InvalidOperationException){refused=true;}
        Test(refused&&!fresh.All[1].On,"reject stale batch atomically");
        var another=row("A");another.Account="two";
        var other=new Catalog{All=new List<Mod>{another,row("B"),row("C")}};
        Test(plan.Unmatched(other).Single().Id=="A","another account cannot inherit intent");
        plan.Rebase(other);
        Test(!another.On&&plan.Step(-1)&&other.All.All(m=>!m.On)&&!plan.CanUndo,"remove orphaned history only");
        plan.Edit(new Dictionary<Mod,bool>{{another,true}});
        Test(!plan.CanRedo,"new edit after undo starts another branch");
        for(int i=0;i<65;i++)plan.Edit(new Dictionary<Mod,bool>{{another,!another.On}});
        int steps=0;while(plan.Step(-1))steps++;
        Test(steps==50,"bounded undo history");

        var download=row("Download");
        download.Original=true;download.Previous=row("Download");download.KeepEnabled=true;download.On=true;
        var lib=row("Lib");lib.On=true;
        download.Needs.Add(new Need{Id="Lib",Min=""});
        var scope=new Catalog{All=new List<Mod>{download,lib}};
        var batch=new ApplyPlan(scope,true);
        var review=new PlanReview(scope,batch.Enabled);
        Test(batch.Pending.Single()==download&&batch.Held.Single()==lib&&review.Report().Contains("前置已停用"),"scoped check uses actual held switches");
        Test(lib.On&&!lib.Issues.Any()&&!download.Issues.Any()&&new PlanReview(scope,m=>m.On).Report()=="","preview leaves live draft and warnings alone");
        download.On=false;
        Test(batch.Enabled(download)&&!batch.Enabled(lib)&&new ApplyPlan(scope,false).Held.Count==0,"scoped snapshot independent of later edits");

        var before=new Catalog{All=new List<Mod>{row("A")},GameVersion="1"};
        var after=new Catalog{All=new List<Mod>{row("A")},GameVersion="1"};
        Test(new CatalogDelta(before,after).Unchanged,"identical scans have no delta");
        after.NativeDisabled=true;
        Test(!new CatalogDelta(before,after).Unchanged,"global game switch invalidates preview");
        after.NativeDisabled=false;after.GameVersion="2";
        Test(!new CatalogDelta(before,after).Unchanged,"game upgrade invalidates preview");
    }
    static void NativeSwitches(string dir){
        var p=new Prefs{Game=dir,Workshop=Directory.CreateDirectory(Path.Combine(dir,"workshop")).FullName};
        File.WriteAllText(Path.Combine(dir,"SlayTheSpire2.exe"),"");
        string steam=Directory.CreateDirectory(Path.Combine(dir,"accounts")).FullName;
        var settings=Path.Combine(Directory.CreateDirectory(Path.Combine(steam,"one")).FullName,"settings.save");
        var folder=Directory.CreateDirectory(Path.Combine(p.Workshop,"1234")).FullName;
        string raw="{\"volume\":0.15,\"mod_settings\":{\"mods_enabled\":true,\"mod_list\":[{\"id\":\"A\",\"source\":\"mods_directory\",\"is_enabled\":true}]}}";
        File.WriteAllText(settings,raw);
        var files=new[]{"A","B","C","D"}.Select(id=>Path.Combine(folder,id+".json")).ToArray();
        foreach(var f in files){File.WriteAllText(f+".off",Manifest(Path.GetFileNameWithoutExtension(f)));p.Applied[f]=false;}
        var tx=new Transactions(dir,p,steam);
        Func<Catalog> scan=()=>{
            var lib=Catalog.Load(p,false);lib.ReadNative(steam);
            foreach(var m in lib.All)m.Decorate(p);
            lib.Check();return lib;
        };
        var changes=scan().All.Select(Change.Preserve).ToList();
        tx.Commit(changes);
        var cat=scan();
        Test(cat.All.Count==4&&cat.All.All(m=>m.Native&&!m.On&&!m.NeedsApply&&!m.Drift&&!m.Issues.Any()&&File.Exists(m.Key)),"native migration keeps four workshop files disabled");
        var doc=NativeOrder.Read(settings);
        Test(doc.Saved.Count==5&&doc.Saved.First().Enabled&&doc.Saved.Skip(1).All(x=>!x.Enabled),"preserve local source with same ID");
        Action undo=()=>tx.Commit(tx.Read(tx.Last).AsEnumerable().Reverse().Select(x=>x.Reverse()).ToList());
        undo();
        Test(File.ReadAllText(settings)==raw&&files.All(f=>File.Exists(f+".off")),"undo workshop migration");
        undo();
        foreach(var f in files)File.WriteAllText(f,Manifest(Path.GetFileNameWithoutExtension(f)));
        Test(scan().All.All(m=>!m.On&&!m.NeedsApply&&!m.Pair),"Steam rewrites four manifests without reminders");
        var b=scan().All.Single(m=>m.Id=="B");b.On=true;
        tx.Commit(Change.Plan(b).ToList());
        Test(scan().All.Single(m=>m.On).Id=="B"&&files.All(File.Exists),"native switches independent");
        File.WriteAllText(settings,File.ReadAllText(settings).Replace("0.15","0.25"));
        undo();
        Test(File.ReadAllText(settings).Contains("0.25")&&!scan().All.Any(m=>m.On),"switch undo retains other settings");
        var stale=Change.Plan(b).ToList();
        File.Copy(tx.Last,tx.Pending);
        tx.Recover();
        Test(scan().All.Single(m=>m.On).Id=="B","recover interrupted native operation");
        bool refused=false;
        try{tx.Commit(stale);}catch(IOException){refused=true;}
        Test(refused&&!File.Exists(tx.Pending)&&scan().All.Single(m=>m.On).Id=="B","stale native plan refused");
        // A failed local rename must also roll back a native write in the same batch.
        var local=Path.Combine(Directory.CreateDirectory(Path.Combine(dir,"mods")).FullName,"local.json");
        File.WriteAllText(local,Manifest("Local"));
        var mixed=scan().All.Where(m=>m.Id=="Local"||m.Id=="C").ToList();
        foreach(var mod in mixed)mod.On=!mod.Original;
        using(var locked=new FileStream(local,FileMode.Open,FileAccess.Read,FileShare.Read)){
            try{tx.Commit(mixed.SelectMany(Change.Plan).ToList());}catch(IOException){}
            Test(File.Exists(local)&&!scan().All.Single(m=>m.Id=="C").On&&!File.Exists(tx.Pending),"mixed file and game setting rollback");
        }
        var d=files[3];
        File.Copy(d,d+".off");
        var pair=scan().All.Single(m=>m.Id=="D");
        tx.Commit(Change.Plan(pair).ToList(),true);
        Test(File.Exists(d)&&!File.Exists(d+".off")&&!scan().All.Single(m=>m.Id=="D").On,"archive duplicate while already disabled");
        File.WriteAllText(settings,raw);
        File.Copy(d,d+".off");
        pair=scan().All.Single(m=>m.Id=="D");
        tx.Commit(Change.Plan(pair).ToList(),true);
        Test(File.Exists(d)&&!File.Exists(d+".off")&&!scan().All.Single(m=>m.Id=="D").On,"redownload preserved with native off");
        tx.Commit(tx.Read(tx.GuardLast).AsEnumerable().Reverse().Select(c=>c.Reverse()).ToList(),true);
        Test(File.Exists(d+".off")&&File.ReadAllText(settings)==raw,"guard undo restores both originals");
        File.WriteAllText(settings,"{\"mod_settings\":{\"mod_list\":[]}}");
        b=scan().All.Single(m=>m.Id=="B");b.On=false;
        tx.Commit(Change.Plan(b).ToList());
        Test(NativeOrder.Read(settings).Saved.Single().Id=="B"&&!scan().All.Single(m=>m.Id=="B").On,"first native switch in empty list");
        var second=Directory.CreateDirectory(Path.Combine(steam,"two")).FullName;
        File.Copy(settings,Path.Combine(second,"settings.save"));
        refused=false;try{undo();}catch(IOException){refused=true;}
        Test(refused&&!File.Exists(tx.Pending)&&!NativeOrder.Read(settings).Saved.Single().Enabled,"multiple accounts never guessed on undo");
    }
    static void Updates(string dir){
        var p=new Prefs{Game=dir,Workshop=Directory.CreateDirectory(Path.Combine(dir,"workshop")).FullName};
        File.WriteAllText(Path.Combine(dir,"SlayTheSpire2.exe"),"");
        var folder=Directory.CreateDirectory(Path.Combine(p.Workshop,"1234")).FullName;
        string active=Path.Combine(folder,"Upgrade.json"),off=active+".off";
        string prior=Manifest("Upgrade"),fresh=prior.Replace("1.2.0","1.3.0");
        File.WriteAllText(off,prior);File.SetLastWriteTimeUtc(off,DateTime.UtcNow.AddHours(-2));
        File.WriteAllText(active,fresh);
        var tx=new Transactions(dir,p);
        var item=Catalog.Load(p,false).All.Single();
        Test(item.Previous!=null&&!item.On&&item.Original&&item.Version=="1.3.0"&&item.Issues.Count==0,"new manifest, old off intent");
        var steps=Change.Plan(item).ToList();
        Test(steps.Count==2,"archive before disable");
        for(int done=0;done<=2;done++){
            Data.Write(tx.Pending,steps);
            foreach(var move in steps.Take(done))File.Move(move.From,move.To);
            tx.Recover();
            Test(File.ReadAllText(active)==fresh&&File.ReadAllText(off)==prior&&!File.Exists(steps[0].To)&&!File.Exists(tx.Pending),"paired recovery "+done);
        }
        using(var locked=new FileStream(active,FileMode.Open,FileAccess.Read,FileShare.Read)){
            try{tx.Commit(steps);}catch(IOException){}
            Test(File.Exists(active)&&File.ReadAllText(off)==prior&&!File.Exists(tx.Pending)&&!File.Exists(steps[0].To),"paired rollback on locked incoming file");
        }
        tx.Commit(steps);
        Test(!File.Exists(active)&&File.ReadAllText(off)==fresh&&File.ReadAllText(steps[0].To)==prior,"updated content retained when disabled");
        tx.Commit(tx.Read(tx.Last).AsEnumerable().Reverse().Select(c=>c.Reverse()).ToList());
        Test(File.ReadAllText(active)==fresh&&File.ReadAllText(off)==prior,"different contents restored on undo");
        p.Applied[active.ToUpperInvariant()]=true;p.Save(dir);
        item=Catalog.Load(Prefs.Load(dir),false).All.Single();
        Test(item.On&&item.Baseline&&!item.Dirty,"case insensitive saved on preference");
        var keep=Change.Plan(item).ToList();
        File.WriteAllText(active,Manifest("Changed"));
        try{tx.Commit(keep);}catch(IOException){}
        Test(File.Exists(off)&&File.Exists(active)&&!File.Exists(tx.Pending),"reject stale active on archive");
        Test(Catalog.Load(p,false).All.Count==2,"different IDs stay separate");
        File.WriteAllText(active,prior.Replace("1.2.0","1.0.0"));
        Test(Catalog.Load(p,false).All.Count==2,"downgrade needs review");
        File.WriteAllText(active,fresh);File.SetLastWriteTimeUtc(active,DateTime.UtcNow.AddHours(-4));
        Test(Catalog.Load(p,false).All.Count==2,"older incoming file needs review");
        File.WriteAllText(off,prior.Replace("1.2.0","1.2.0-rc.41"));
        File.SetLastWriteTimeUtc(off,DateTime.UtcNow.AddHours(-2));
        File.WriteAllText(active,prior.Replace("1.2.0","1.2.0-rc.40"));
        Test(Catalog.Load(p,false).All.Count==2,"newer timestamp cannot override RC downgrade");
    }
    static void Core(string dir) {
        var p=new Prefs{Game=dir};var local=Path.Combine(dir,"mods");
        Directory.CreateDirectory(local);
        File.WriteAllText(Path.Combine(dir,"SlayTheSpire2.exe"),"");
        var a=Path.Combine(local,"A.json");var b=Path.Combine(local,"B.json.off");
        File.WriteAllText(a,Manifest("A","[{\"id\":\"B\",\"min_version\":\"1.1.0\"}]"));
        File.WriteAllText(b,Manifest("B","[\"A\"]"));
        File.WriteAllText(Path.Combine(local,"preferences.json"),"{\"id\":\"config\"}");
        var cat=Catalog.Load(p,false);
        Test(cat.All.Count==2&&cat.All.Single(x=>x.Id=="A").Issues.Count==1,"scan and missing dependency");
        Test(Catalog.Older("v1.2.3","1.2.4")&&!Catalog.Older("1.2.4","1.2.3"),"minimum versions");
        var planner=new SwitchPlan();planner.Reset(cat);
        var fixes=PlanReview.Prerequisites(cat);
        Test(fixes.Count==1&&!cat.All.Single(m=>m.Id=="B").On,"dependency proposal is read only");
        Test(planner.Edit(fixes)&&PlanReview.Prerequisites(cat).Count==0,"recursive dependency / cycle");
        var profile=Path.Combine(dir,"account");Directory.CreateDirectory(profile);
        var settings=Path.Combine(profile,"settings.save");
        File.WriteAllText(settings,"{\"mod_settings\":{\"mods_enabled\":false,\"mod_list\":[{\"id\":\"A\",\"source\":\"mods_directory\",\"is_enabled\":false}]}}");
        cat.ReadNative(dir);Test(cat.NativeDisabled&&cat.All.Single(x=>x.Id=="A").NativeOff,"native disabled");
        var tx=new Transactions(dir,p);
        var moves=cat.All.OrderBy(x=>x.Id).Select(Change.Toggle).ToList();
        using(var locked=new FileStream(b,FileMode.Open,FileAccess.Read,FileShare.Read)){
            try{tx.Commit(moves);}catch(IOException){}
            Test(File.Exists(a)&&File.Exists(b)&&!File.Exists(tx.Pending)&&!File.Exists(a+".off"),"mid-batch failure rollback");
        }
        tx.Commit(moves);Test(File.Exists(a+".off")&&!File.Exists(b),"commit");
        tx.Commit(tx.Read(tx.Last).Select(x=>x.Reverse()).ToList());Test(File.Exists(a)&&File.Exists(b),"undo");
        Data.Write(tx.Pending,moves);File.Move(a,a+".off");tx.Recover();Test(File.Exists(a)&&!File.Exists(tx.Pending),"crash recovery");
        File.WriteAllText(b,Manifest("C"));try{tx.Commit(moves);}catch(IOException){}
        Test(File.Exists(a)&&File.Exists(b),"stale batch rejected");
        File.WriteAllText(b,Manifest("B"));File.WriteAllText(b.Substring(0,b.Length-4),Manifest("B"));
        cat=Catalog.Load(p,false);var pair=cat.All.Single(x=>x.File==b);
        Test(pair.Pair&&cat.All.Count==3,"paired files retained");
        tx.Commit(new List<Change>{Change.Archive(pair)});Test(!File.Exists(b),"non-destructive archive");
        tx.Commit(tx.Read(tx.Last).Select(x=>x.Reverse()).ToList());Test(File.Exists(b),"restore archive");
        foreach(var bad in new[]{true,false}) {
            string zip=Path.Combine(dir,bad?"bad.zip":"ok.zip");
            using(var archive=ZipFile.Open(zip,ZipArchiveMode.Create)){
                using(var writer=new StreamWriter(archive.CreateEntry(bad?"../escape.json":"Example/D.json").Open()))writer.Write(Manifest("D"));
            }
            if(!bad){
                var token=new System.Threading.CancellationTokenSource();
                try{Package.Install(zip,dir,cat.All,mods=>true,n=>token.Cancel(),token.Token);}catch(OperationCanceledException){}
                Test(!Directory.Exists(Path.Combine(local,"ok"))&&!Directory.GetDirectories(dir,".spire-*").Any(),"cancel cleans staging");
            }
            try{Package.Install(zip,dir,cat.All,mods=>true);}catch(IOException){if(!bad)throw;}
            Test(bad?!File.Exists(Path.Combine(dir,"escape.json")):File.Exists(Path.Combine(local,@"ok\Example\D.json.off")),bad?"zip containment":"disabled installation");
        }
    }
}
}
