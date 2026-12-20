using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Markup;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text.RegularExpressions;
using System.Reflection;
using System.Threading;
namespace Spire {
public partial class Manager {
    Window win;
    readonly bool useGameData;
    Prefs p;
    Catalog cat;
    Transactions tx;
    string home,section="all",filter="全部状态",notice="";
    List<Mod> shown=new List<Mod>();
    ListBox rows;
    TextBox query;
    bool drawing,canRedoFiles,gameReady,showClassification;
    const string Gold="#EFC686",Light="#EAF0F7",Muted="#9AA9BC",Green="#70D5B3",Warn="#FFAB88",Panel="#292F3A";
    static Brush Ink(string color){return (Brush)new BrushConverter().ConvertFromString(color);}
    T Find<T>(string id) where T:class {return win.FindName(id) as T;}
    Button Btn(string id){return Find<Button>(id);}
    TextBlock Txt(string id){return Find<TextBlock>(id);}
    StackPanel Stack(string id){return Find<StackPanel>(id);}
    List<Mod> All {get{return cat.All;}}
    List<Mod> Dirty {get{return All.Where(m=>m.Dirty).ToList();}}
    List<Mod> ToApply {get{return All.Where(m=>m.NeedsApply).ToList();}}
    int UpdateCount {get{return All.Count(m=>m.Previous!=null);}}
    List<Mod> Selected {get{return rows.SelectedItems.Cast<ListBoxItem>().Select(x=>(Mod)x.Tag).ToList();}}
    static TextBlock Label(string s,string color=Light,double size=13,bool bold=false) {
        return new TextBlock{Text=s,Foreground=Ink(color),FontSize=size,FontWeight=bold?FontWeights.Bold:FontWeights.Normal,TextTrimming=TextTrimming.CharacterEllipsis,VerticalAlignment=VerticalAlignment.Center};
    }
    static TextBlock Wrap(string s,string color=Muted,double size=13) {
        var t=Label(s,color,size);t.TextWrapping=TextWrapping.Wrap;t.LineHeight=size+8;t.Margin=new Thickness(0,4,0,4);return t;
    }
    static TextBlock Icon(string symbol,string color=Muted,double size=15) {
        var t=Label(symbol,color,size);t.FontFamily=new FontFamily("Segoe MDL2 Assets");return t;
    }
    Button ButtonOf(object content,Action action,string style="Plain") {
        var b=new Button{Content=content,HorizontalContentAlignment=HorizontalAlignment.Center};
        if(style!=null)b.Style=(Style)win.FindResource(style);
        b.Click+=(s,e)=>{e.Handled=true;action();};return b;
    }
    static void DockIn(DockPanel dock,FrameworkElement item,Dock side,double margin=0) {
        DockPanel.SetDock(item,side);
        if(margin!=0)item.Margin=new Thickness(margin,0,margin,0);
        dock.Children.Add(item);
    }
    static void Divider(Panel host) { host.Children.Add(new Border{Height=1,Background=Ink("#333A46"),Margin=new Thickness(0,14,0,14)}); }
    Border Tile(Mod m,int size) {
        int index=Array.IndexOf(Kinds,Purpose(m));var glyph=Symbols[index];string color=Palette[index];
        var icon=Icon(glyph,color,size*.48);icon.HorizontalAlignment=HorizontalAlignment.Center;
        return new Border{Width=size,Height=size,CornerRadius=new CornerRadius(size*.26),VerticalAlignment=VerticalAlignment.Center,Background=Ink("#1F"+color.Substring(1)),Child=icon};
    }
    void Wire(string id,Action action){Btn(id).Click+=(s,e)=>action();}
    void Save() {p.Save(home);}
    void Edited(){Save();foreach(var m in All)m.Decorate(p);Reclassify();UpdatePlan();Draw();}
    void AdoptCatalog(Catalog value) {
        PrepareProfiles(value);cat=value;Reclassify();UpdatePlan();session=Session.Read(LogFile);tx=new Transactions(home,p);canRedoFiles=IsUndo(tx,tx.Last);
        Txt("GameVer").Text=cat.GameVersion;
        gameReady=!String.IsNullOrWhiteSpace(p.Game)&&File.Exists(Path.Combine(p.Game,"SlayTheSpire2.exe"));
    }
    void Reload() {
        var fresh=Catalog.Load(p,useGameData);
        switches.Reset(fresh);AdoptCatalog(fresh);Draw();
    }
    bool CanReload(){return Dirty.Count==0||Confirm("放弃未应用的改动？","有 "+Dirty.Count+" 项开关还未写入磁盘。","放弃改动");}
    static void ScrollTop(ListBox list) {
        var scroll=ChildScroll(list);
        if(scroll!=null)scroll.ScrollToTop();
    }
    static bool InCategory(string value,string key) {return value==key||value.StartsWith(key+"/",StringComparison.Ordinal);}
    bool Match(Mod m,string key) {
        if(key=="order"||key=="settings"||key=="settings-updates"||key=="logs"||key=="operations"||key=="studio"||key=="share"||key=="presets"||key.StartsWith("edit:"))return false;
        if(key.StartsWith("w:"))return m.Workshop==key.Substring(2);
        if(key.StartsWith("t:"))return Purpose(m)==key.Substring(2);
        if(key=="shared")return !assigned.Contains(m);
        if(key.StartsWith("c:"))return InCategory(m.Category,key.Substring(2));
        if(key.StartsWith("b:"))return m.Bundle==key.Substring(2);
        switch(key) {
            case "star":return m.Star;
            case "issue":return m.Issues.Count>0;
            case "dirty":return m.NeedsApply;
            case "updates":return m.Previous!=null;
            case "none":return m.Category=="";
            case "已启用":return m.On;
            case "已停用":return !m.On;
            case "本地":case "创意工坊":return m.Source==key;
            default:return true;
        }
    }
    void Heading(string title,Action add=null) {
        var dock=new DockPanel{Margin=new Thickness(10,13,4,5)};
        if(add!=null){var b=ButtonOf(Icon("\uE710",Muted,12),add);b.Padding=new Thickness(6);b.ToolTip="新建分组";DockIn(dock,b,Dock.Right);}
        DockIn(dock,Label(title,"#8D9AAF",12,true),Dock.Left);Stack("Nav").Children.Add(dock);
    }
    void NavItem(string title,string key,string glyph,bool sub=false,bool parent=false,bool primary=false) {
        bool library=key=="all"&&(!IsDashboard&&!HeroList||section=="presets");
        bool active=library||section==key||((Editing||HeroList)&&key=="studio")||(key=="logs"&&InLogs);
        if(active)Txt("Title").Text=primary?title:"模组库   /   "+(key.StartsWith("c:")?key.Substring(2).Replace("/","  /  "):title);
        var dock=new DockPanel();
        var fg=active?(primary?Gold:Light):"#C2CCDA";
        if(parent){
            var toggle=ButtonOf(Icon(p.Closed.Contains(title)?"\uE76C":"\uE70D",fg,11),()=>{
                if(!p.Closed.Remove(title))p.Closed.Add(title);Save();LibraryNavigation();
            });toggle.Padding=new Thickness(4);DockIn(dock,toggle,Dock.Left);
        } else {
            var i=Icon(glyph,active?fg:"#909EB1",sub?9:15);i.Width=sub?15:20;DockIn(dock,i,Dock.Left);
        }
        if(key!="logs"&&key!="share"&&key!="order"&&key!="studio")
            DockIn(dock,Label(All.Count(x=>Match(x,key)).ToString(),active?fg:"#95A2B4",12),Dock.Right);
        var text=Label(title,fg,13,active);text.Margin=new Thickness(8,0,4,0);DockIn(dock,text,Dock.Left);
        var b=ButtonOf(dock,()=>Navigate(key),active&&primary?"NavCurrent":"NavEntry");b.Tag=key;b.Padding=new Thickness(sub?32:11,0,11,0);
        if(active&&!primary)b.Background=Ink("#303946");
        System.Windows.Automation.AutomationProperties.SetName(b,title);
        b.Height=sub?31:36;b.HorizontalContentAlignment=HorizontalAlignment.Stretch;
        if(key.StartsWith("c:")||key.StartsWith("b:")) {
            b.ToolTip="右键管理 · 可将模组拖到这里";
            b.PreviewMouseRightButtonUp+=(s,e)=>{e.Handled=true;OpenMenu(GroupMenu(key),b,PlacementMode.MousePoint);};
            b.PreviewKeyDown+=(s,e)=>{if(MenuKey(e)){e.Handled=true;OpenMenu(GroupMenu(key),b,PlacementMode.Right);}};
            b.AllowDrop=true;
            b.Drop+=(s,e)=>{if(e.Data.GetDataPresent(typeof(Mod[]))){e.Handled=true;Assign(((Mod[])e.Data.GetData(typeof(Mod[]))).ToList(),key);}};
        }
        Stack(primary?"MainNav":"Nav").Children.Add(b);
    }
    void Navigation(){
        Stack("MainNav").Children.Clear();
        Btn("Settings").Style=(Style)win.FindResource(InSettings?"NavCurrent":"NavEntry");
        NavItem("模组库","all","\uE80A",primary:true);
        if(All.Count>0||section=="studio"||Editing||HeroList)NavItem("角色搭配","studio","\uE790",primary:true);
        NavItem("加载顺序","order","\uE8CB",primary:true);
        NavItem("分享与快照","share","\uE72D",primary:true);
        NavItem("运行日志","logs","\uE9D5",primary:true);
        if(HeroList)Txt("Title").Text="角色搭配   /   "+(section=="shared"?"通用与未指定":section.Substring(2)+"的模组");
        LibraryNavigation();
    }
    void LibraryNavigation(){
        Stack("Nav").Children.Clear();
        Find<Border>("NavDivider").Visibility=All.Count==0?Visibility.Collapsed:Visibility.Visible;
        if(ToApply.Count>0||section=="dirty")NavItem("待应用","dirty","\uE823");
        if(All.Any(m=>m.Issues.Count>0)||section=="issue")NavItem("需要处理","issue","\uE7BA");
        if(UpdateCount>0||section=="updates")NavItem("工坊更新","updates","\uE895");
        if(All.Count==0)return;
        if(section=="star"||All.Any(m=>m.Star))NavItem("我的收藏","star","\uE734");
        if(section.StartsWith("w:"))NavItem("工坊项目",section,"\uE8B7");
        FacetMenu();
    }
    IEnumerable<Mod> Results() {
        var words=query.Text.Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries);
        var pool=section.StartsWith("h:")?ForHero(section.Substring(2)):All.Where(m=>Match(m,section));
        var data=pool.Where(m=>Match(m,filter)&&words.All(w=>
            string.Join(" ",m.Name,m.Id,m.Note,m.Category,m.Bundle,m.Workshop,m.Author,Purpose(m),HeroOf(m)).IndexOf(w,StringComparison.OrdinalIgnoreCase)>=0));
        switch(p.Sort) {
            case "名称":return data.OrderBy(m=>m.Name);
            case "用途":return data.OrderBy(m=>Purpose(m)).ThenBy(m=>m.Name);
            case "分类":case "分组":return data.OrderBy(m=>m.Category).ThenBy(m=>m.Name);
            case "启用优先":return data.OrderByDescending(m=>m.On).ThenBy(m=>m.Name);
            case "来源":return data.OrderBy(m=>m.Source).ThenBy(m=>m.Name);
            default:return data.OrderByDescending(m=>m.Star).ThenBy(m=>m.Name);
        }
    }
    // Keep selection and navigation on lightweight rows. Build the controls
    // only when WPF first measures a row in or near the viewport.
    sealed class LibraryRow : ListBoxItem {
        readonly Manager owner;
        public LibraryGroup Group {get;set;}
        internal LibraryRow(Manager owner,Mod mod){
            this.owner=owner;Tag=mod;
            Style=(Style)owner.win.FindResource(typeof(ListBoxItem));
            System.Windows.Automation.AutomationProperties.SetName(this,mod.Name);
        }
        protected override Size MeasureOverride(Size constraint){
            if(Content==null)owner.FillRow(this,(Mod)Tag);
            return base.MeasureOverride(constraint);
        }
    }
    void FillRow(ListBoxItem row,Mod m) {
        // A virtualizing panel may retain its widest measured item after a resize.
        // Anchor realized rows to the visible area, excluding the scrollbar.
        row.HorizontalAlignment=HorizontalAlignment.Left;
        row.SetBinding(FrameworkElement.WidthProperty,new System.Windows.Data.Binding("ActualWidth"){
            RelativeSource=new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.FindAncestor,typeof(ScrollContentPresenter),1)});
        var dock=new DockPanel{Height=66,Margin=new Thickness(13,0,10,0)};
        var tile=Tile(m,36);tile.Margin=new Thickness(0,0,12,0);DockIn(dock,tile,Dock.Left);
        var knob=new Border{Width=38,Height=21,CornerRadius=new CornerRadius(11),Background=Ink(m.On?Green:"#475264"),
            Child=new Border{Width=15,Height=15,Margin=new Thickness(3),CornerRadius=new CornerRadius(8),Background=Ink(m.On?"#15322B":"#D8E0EB"),HorizontalAlignment=m.On?HorizontalAlignment.Right:HorizontalAlignment.Left}};
        var toggle=ButtonOf(knob,()=>SetMods(new[]{m},!m.On));toggle.IsEnabled=!m.Pair;toggle.ToolTip=m.Pair?"请先核对清单冲突":m.On?"停用":"启用";toggle.Padding=new Thickness(5,10,5,10);
        DockIn(dock,toggle,Dock.Right);
        var star=ButtonOf(Icon(m.Star?"\uE735":"\uE734",m.Star?Gold:"#747F91",14),()=>Star(m));
        star.ToolTip=m.Star?"取消收藏":"收藏";DockIn(dock,star,Dock.Right,3);
        var version=Label(m.Version,Muted,12);version.Width=69;version.ToolTip=m.Version;DockIn(dock,version,Dock.Right);
        if(m.NeedsApply||m.Issues.Count>0) {
            var mark=Label(m.Issues.Count>0?"⚠":m.Previous!=null?"更新":"●",m.Issues.Count>0?Warn:Gold,13);
            mark.ToolTip=m.Issues.Count>0?string.Join("\n",m.Issues):m.Previous!=null?UpdateNote(m):"待应用";DockIn(dock,mark,Dock.Right,7);
        }
        var title=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,8,0)};
        title.Children.Add(Label(m.Name,m.On?Light:"#AEB7C6",14,true));
        var sub=Label(string.Join("   ·   ",new[]{m.Note,Purpose(m),HeroOf(m),m.Source}.Where(x=>x!="").Distinct()),Muted,12);
        sub.Margin=new Thickness(0,4,0,0);title.Children.Add(sub);title.ToolTip=m.Name+"\n"+m.File;
        DockIn(dock,title,Dock.Left);
        row.Content=dock;
        row.PreviewMouseRightButtonDown+=(s,e)=>{TargetRow(row);e.Handled=true;};
        row.PreviewMouseRightButtonUp+=(s,e)=>{e.Handled=true;TargetRow(row);OpenMenu(ModMenu(Selected),row,PlacementMode.MousePoint);};
        row.MouseDoubleClick+=(s,e)=>{if(!e.Handled&&e.ChangedButton==MouseButton.Left&&!toggle.IsMouseOver&&!star.IsMouseOver)Note(m);};
        Point origin=new Point();bool hit=false;
        row.PreviewMouseLeftButtonDown+=(s,e)=>{origin=e.GetPosition(rows);hit=true;};
        row.MouseMove+=(s,e)=>{
            if(hit&&e.LeftButton==MouseButtonState.Pressed&&(origin-e.GetPosition(rows)).Length>9) {
                hit=false;DragDrop.DoDragDrop(row,new DataObject(typeof(Mod[]),Selected.ToArray()),DragDropEffects.Copy);
            }
        };
        row.MouseLeave+=(s,e)=>hit=false;
    }
    PlanReview InspectPlan(Func<Mod,bool> enabled){
        var result=new PlanReview(cat,enabled);
        result.CheckOutfits(All.Where(x=>mixedBundles.Contains(x.Bundle)),IsBody);
        foreach(var hero in Heroes)result.CheckHero(hero,Outfits(hero),IsBody);
        return result;
    }
    void Draw(string message="") {
        notice=message;drawing=true;
        try{DrawContent();}finally{drawing=false;}
        Details();
    }
    void DrawContent(){
        int anchor=rows.SelectedIndex;
        var selected=new HashSet<string>(Selected.Select(RowKey),StringComparer.OrdinalIgnoreCase);
        var scroll=ChildScroll(rows);double position=scroll==null?0:scroll.VerticalOffset;
        if(!PageExists(section))section="all";
        Navigation();NavigationState();
        var host=Find<Border>("OrderHost");
        host.Visibility=InOrder?Visibility.Visible:Visibility.Collapsed;
        if(!InOrder){orderEditor=null;host.Child=null;}
        Find<Border>("DetailPanel").Visibility=Find<Border>("PlayBar").Visibility=InOrder?Visibility.Collapsed:Visibility.Visible;
        Find<Grid>("Studio").Visibility=IsDashboard&&!InOrder?Visibility.Visible:Visibility.Collapsed;
        Find<Grid>("LibraryView").Visibility=IsDashboard?Visibility.Collapsed:Visibility.Visible;
        BuildLibraryRows(anchor,selected);
        if(scroll!=null)scroll.ScrollToVerticalOffset(position);
        Find<FrameworkElement>("Empty").Visibility=shown.Count==0&&libraryGroups.Count==0?Visibility.Visible:Visibility.Collapsed;
        bool narrowed=query.Text!=""||filter!="全部状态";
        bool empty=All.Count==0;
        var libraryTools=empty||IsDashboard||HeroList?Visibility.Collapsed:Visibility.Visible;
        Find<DockPanel>("LibrarySearch").Visibility=Find<DockPanel>("LibraryStats").Visibility=empty?Visibility.Collapsed:Visibility.Visible;
        Btn("Import").Visibility=libraryTools;
        Btn("Presets").Visibility=section=="studio"||Editing?Visibility.Visible:libraryTools;
        Btn("UndoPlan").Visibility=Btn("RedoPlan").Visibility=!InOrder&&!InSettings&&(switches.CanUndo||switches.CanRedo)?Visibility.Visible:Visibility.Collapsed;
        Btn("Refresh").Visibility=InSettings||InOrder?Visibility.Collapsed:Visibility.Visible;
        Grid.SetRow(Stack("Empty"),empty?0:2);
        Grid.SetRowSpan(Stack("Empty"),empty?3:1);
        Txt("EmptyText").Text=empty?(gameReady?"还没有模组":"先找到游戏"):narrowed?"没有匹配的模组":section=="updates"?"工坊更新已整理":section=="issue"?"没有需要处理的模组":section=="dirty"?"没有待应用的更改":"没有匹配的模组";
        Txt("EmptyHint").Text=!empty?"":gameReady?"拖入模组 ZIP 安装，或在 Steam 订阅后刷新。":"选择包含 SlayTheSpire2.exe 的文件夹。";
        Btn("Reset").Content=empty?(gameReady?"安装 ZIP":"选择游戏目录"):narrowed?"清除搜索与筛选":"返回全部模组";
        Btn("Reset").Style=(Style)win.FindResource(empty?(object)"Gold":typeof(Button));

        Txt("Hint").Visibility=query.Text==""?Visibility.Visible:Visibility.Hidden;
        Btn("Clear").Visibility=Txt("Hint").Visibility==Visibility.Visible?Visibility.Collapsed:Visibility.Visible;
        Btn("Filter").Content=filter+"  ▾";Btn("Sort").ToolTip="排序 · "+p.Sort;
        int n=Dirty.Count,u=UpdateCount,total=ToApply.Count;
        bool scoped=section=="updates";
        Btn("Apply").IsEnabled=scoped?u>0:total>0;
        Btn("Apply").Content=scoped&&u==0?"已整理":total==0?"应用更改":u>0&&(scoped||u==total)?"整理更新  "+u:"应用更改  "+total;
        Btn("Apply").ToolTip=scoped?"仅整理工坊更新，包含筛选隐藏项":"应用所有待应用项";
        Btn("Apply").Background=Ink(Btn("Apply").IsEnabled?"#356555":Panel);
        Btn("Apply").Visibility=Btn("Apply").IsEnabled&&!InSettings?Visibility.Visible:Visibility.Collapsed;
        Btn("Launch").Visibility=InSettings||empty&&!gameReady?Visibility.Collapsed:Visibility.Visible;
        Btn("Vanilla").Visibility=gameReady?Btn("Launch").Visibility:Visibility.Collapsed;
        Txt("LaunchText").Text=!gameReady?"选择游戏目录":total>0?"应用并启动":"启动游戏";
        Btn("Launch").ToolTip=!gameReady?"先指定游戏位置":total>0?"核对并应用更改后启动游戏":"通过 Steam 启动游戏";
        Btn("Revert").Content=n>0?"放弃更改":canRedoFiles?"重做上次":"撤回上次";
        Btn("Revert").IsEnabled=n>0||File.Exists(tx.Last);
        Btn("Revert").Visibility=Btn("Revert").IsEnabled&&!InSettings?Visibility.Visible:Visibility.Collapsed;
        bool pending=File.Exists(tx.Pending);
        int problems=All.Count(m=>m.Issues.Count>0)+cat.Errors.Count+(cat.NativeDisabled?1:0);
        Txt("StatusText").Text=pending?"⚠   上次操作中断，点击恢复":notice!=""?notice:scoped&&total>u?"仅整理工坊更新，另有 "+(total-u)+" 项保留在待应用":u>0&&scoped?"请核对开关，再点右侧按钮确认":u>0?"工坊更新  ·  "+u+" 项待整理，点击查看"+(problems>0?"    /    "+problems+" 项提醒":""):!gameReady?"未找到游戏，先选择游戏目录":problems>0?"⚠   "+problems+" 项提醒，点击查看":n>0?"●   "+n+" 项待应用，点击核对":empty?"已找到游戏，等待安装或订阅模组":section=="all"?"可直接启动，也可先调整列表右侧的开关":"✓   已同步  ·  "+All.Count(m=>m.On)+" / "+All.Count+" 个模组已启用";
        Txt("StatusText").Foreground=Ink(pending||problems>0?Warn:total>0?Gold:Green);
        Btn("Status").ToolTip=u>0&&!pending&&section!="updates"&&notice==""?"查看工坊更新":"查看诊断和待应用更改";
        EditStateChanged(n>0);RenderNotice();
        Find<Border>("NoticeBar").IsEnabled=!InOrder;
    }
    static ScrollViewer ChildScroll(DependencyObject root){
        if(root is ScrollViewer)return (ScrollViewer)root;
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++){
            var found=ChildScroll(VisualTreeHelper.GetChild(root,i));if(found!=null)return found;
        }return null;
    }
    void Details(){
        if(drawing)return;
        if(InOrder){OrderPage();return;}
        if(InSettings){SettingsPage();return;}
        if(InLogs){LogPage();return;}
        if(section=="share"){SharePage();return;}
        if(section=="presets"){PresetPage();return;}
        if(Editing||section=="studio")EnsureWorkshopCovers();
        if(Editing){Editor(section.Substring(5));return;}
        if(section=="studio"){Studio();return;}
        var box=Stack("Details");box.Children.Clear();Find<ScrollViewer>("DetailScroll").ScrollToTop();
        var list=Selected;
        bool planned=matched.Any(x=>x.NeedsApply);
        int folded=matched.Count-shown.Count;
        Btn("ScanPacks").Visibility=All.Count>0?Visibility.Visible:Visibility.Collapsed;
        Txt("Stats").Text=matched.Count+" 个模组   ·   "+(planned?"计划启用 ":"已启用 ")+matched.Count(x=>x.On)+
            (list.Count>1?"   ·   选中 "+list.Count:folded>0?"   ·   收起 "+folded:"   ·   "+(planned?"计划停用 ":"已停用 ")+matched.Count(x=>!x.On));
        Txt("Stats").ToolTip=Txt("Stats").Text;
        Btn("Batch").Content=list.Count==1?"模组操作  ▾":"批量操作  ▾";
        Btn("Batch").IsEnabled=list.Count>0;Btn("SelectAll").IsEnabled=shown.Count>0;
        Btn("Batch").Visibility=Btn("SelectAll").Visibility=shown.Count>0?Visibility.Visible:Visibility.Collapsed;
        Btn("SelectAll").Content=shown.Count==list.Count && list.Count>0?"取消全选":folded>0?"全选可见":"全选";
        if(section.StartsWith("w:"))ItemSummary(box);
        if(section.StartsWith("h:")){ActionButton(box,"编辑"+section.Substring(2)+"搭配",()=>OutfitMenu(section.Substring(2)));Divider(box);}
        if(section.StartsWith("b:")||section.StartsWith("c:")){
            var manage=MenuButton("管理当前"+(section.StartsWith("b:")?"套装":"分组")+"  ▾",()=>GroupMenu(section));
            box.Children.Add(manage);Divider(box);
        }
        if(list.Count==0){
            if(libraryGroups.Count>0&&shown.Count==0){
                box.Children.Add(Wrap(matched.Count==0?"这些子分组中还没有模组。":"展开子分组，选择模组查看详情。"));return;
            }
            if(All.Count==0){
                box.Children.Add(Label("模组来源",Gold,16,true));
                box.Children.Add(Wrap("本地模组放在游戏目录的 mods 文件夹里。安装 ZIP 后，需手动打开开关。"));
                box.Children.Add(Wrap("工坊订阅由 Steam 下载。下载完成后，按 F5 刷新。"));
                ActionButton(box,"检查扫描目录",()=>Navigate("settings"));return;
            }
            box.Children.Add(Label("模组详情",Light,16,true));box.Children.Add(Wrap("选择一个模组查看详情。按住 Ctrl 或 Shift 可以多选。"));
            ActionButton(box,"查看诊断",Review);return;
        }
        if(list.Count>1){
            box.Children.Add(Label("已选择 "+list.Count+" 个模组",Light,17,true));
            box.Children.Add(Wrap(Summary(list)+"    已收藏 "+list.Count(x=>x.Star)+" / "+list.Count));
            box.Children.Add(MenuButton("批量操作  ▾",()=>ModMenu(list)));
            box.Children.Add(Wrap("开关在应用后生效。收藏和整理操作会立即保存。",Muted,12));Divider(box);
            foreach(var item in list)box.Children.Add(Wrap(item.Name));return;
        }
        var m=list[0];
        var head=new DockPanel();
        DockIn(head,Tile(m,42),Dock.Left);
        var badge=Label(StatusLabel(m),StatusTone(m),12,true);
        badge.HorizontalAlignment=HorizontalAlignment.Right;DockIn(head,badge,Dock.Right);box.Children.Add(head);
        var favorite=ButtonOf(Icon(m.Star?"\uE735":"\uE734",m.Star?Gold:Muted,16),()=>Star(m));
        favorite.ToolTip=m.Star?"已收藏 · 点击取消":"未收藏 · 点击收藏";favorite.Padding=new Thickness(9,6,9,6);
        DockIn(head,favorite,Dock.Left);OfferPreview(head,m);head.LastChildFill=false;
        var name=Wrap(m.Name,Light,18);name.FontWeight=FontWeights.Bold;name.Margin=new Thickness(0,12,0,0);box.Children.Add(name);
        box.Children.Add(Wrap(m.Version+"    ·    "+(m.Author==""?"未知作者":m.Author),Muted,12));
        if(m.SkinHint!="")box.Children.Add(Wrap(m.SkinHint,Muted,12));
        foreach(var err in m.Issues)box.Children.Add(Wrap(err,Warn));
        if(m.Previous!=null){
            box.Children.Add(Wrap(UpdateNote(m),Gold));
            ActionButton(box,GuardLabel,GuardSettings);
            if(section!="updates")ActionButton(box,"查看全部工坊更新",()=>Navigate("updates"));
        }
        if(!section.StartsWith("w:")&&WorkshopCovers.ValidId(m.Workshop)){
            var project=All.Where(x=>x.Workshop==m.Workshop).ToList();
            if(project.Count>1){
                var hero=HeroOf(m);
                var group=Heroes.Contains(hero)&&!HeroList?Outfits(hero).FirstOrDefault(g=>g.First(IsBody).Workshop==m.Workshop):null;
                if(group!=null&&project.All(new HashSet<Mod>(group.Concat(OutfitParts(group))).Contains))
                    ActionButton(box,"查看"+hero+"外观与配件   ›",()=>OpenParts(hero,group.First(IsBody)));
                else ActionButton(box,"同一工坊项目  ·  "+project.Count+" 项   ›",()=>OpenItem(m));
            }
        }
        if(m.Drift&&!m.Dirty&&!m.Pair)ActionButton(box,m.Original?"恢复上次停用":"恢复上次启用",()=>{SetMods(list,p.Applied[m.Key]);Navigate("dirty");});
        if(m.Dirty&&section=="dirty")ActionButton(box,"还原此项开关",()=>SetMods(list,m.Baseline));
        if(m.Pair)ActionButton(box,"核对并归档旧清单",()=>Archive(m));
        if(m.Issues.Count>0)ActionButton(box,"检查所有依赖",Review);
        Divider(box);
        if(session.Complete){
            bool loaded=session.Ids.Contains(m.Id);
            bool duplicate=loaded&&All.Count(x=>Data.Same(x.Id,m.Id))>1;
            box.Children.Add(Wrap("上次启动    "+(duplicate?"同 ID 多份，无法确认来源":loaded?"已加载":"未在加载列表中"),loaded&&!duplicate?Green:Muted,12));
        }
        else if(session.SkinProviders.Contains(m.Name)){
            var providers=SkinIntegration.Providers(session,All);
            if(providers!=null&&providers.Contains(m))box.Children.Add(Wrap("上次启动    Skin Changer 换肤候选",Muted,12));
        }
        if(IsSkinTool(m))box.Children.Add(Wrap("此工具可能在游戏内控制皮肤。尖塔万象仅显示模组开关，未读取或改写它的选择。",Gold,12));
        box.Children.Add(Label("模组说明",Light,13,true));box.Children.Add(Wrap(m.Description==""?"作者未提供说明":m.Description));
        Divider(box);
        box.Children.Add(Label("前置依赖   "+m.Needs.Count,Light,13,true));
        if(m.Needs.Count==0)box.Children.Add(Wrap("无前置要求"));
        foreach(var dep in m.Needs){
            var x=All.FirstOrDefault(y=>Data.Same(y.Id,dep.Id));
            if(x==null)box.Children.Add(Wrap("缺少 "+dep.Id,Warn));
            else Property(box,x.On?"已开":"已关",dep.Id+(dep.Min==""?"":" ≥ "+dep.Min),()=>FocusMod(x));
        }
        var refs=All.Where(x=>x.Needs.Any(n=>Data.Same(n.Id,m.Id))).ToList();
        if(refs.Count>0){box.Children.Add(Wrap("依赖此模组",Light));foreach(var r in refs)Property(box,r.On?"已开":"已关",r.Name,()=>FocusMod(r));}
        Divider(box);
        var fields=new StackPanel{Visibility=showClassification?Visibility.Visible:Visibility.Collapsed};
        Button expand=null;
        expand=ButtonOf(showClassification?"收起分类与搭配  ▴":"分类与搭配  ▾",()=>{
            showClassification=!showClassification;
            fields.Visibility=showClassification?Visibility.Visible:Visibility.Collapsed;
            expand.Content=showClassification?"收起分类与搭配  ▴":"分类与搭配  ▾";
        });
        expand.HorizontalContentAlignment=HorizontalAlignment.Left;
        box.Children.Add(expand);box.Children.Add(fields);
        MenuProperty(fields,"用途",Purpose(m),menu=>PurposeChoices(menu,list));
        MenuProperty(fields,"角色",HeroOf(m)==""?"通用 / 未指定":HeroOf(m),menu=>RoleChoices(menu,list));
        Property(fields,"搭配",RoleLabel(m),()=>SetBody(m));
        Property(fields,"识别依据",p.Body.ContainsKey(m.Id)||p.Heroes.ContainsKey(m.Id)||p.Kinds.ContainsKey(m.Id)?"含手动设置":detected[m].Source,()=>InspectRecognition(m));
        if(m.Profile!=null)Property(fields,"包内资源",m.Profile.Brief,()=>Info(m.Name,m.Profile.Details()));
        MenuProperty(fields,"分组",m.Category==""?"未分组":m.Category.Replace("/"," / "),menu=>GroupChoices(menu,list,false));
        MenuProperty(fields,"手动联动",m.Bundle==""?"未设置":m.Bundle,menu=>GroupChoices(menu,list,true));
        Property(fields,"备注",m.Note==""?"添加备注":m.Note,()=>Note(m));
        if(m.Note.Length>16)fields.Children.Add(Wrap(m.Note));
        Divider(box);
        box.Children.Add(Wrap("ID    "+m.Id,Muted,12));
        box.Children.Add(Wrap("来源    "+m.Source+"  "+m.Workshop,Muted,12));
        if(m.MinGame!="")box.Children.Add(Wrap("最低游戏版本    "+m.MinGame,Muted,12));
        if(m.Workshop==""&&!m.Pair)ActionButton(box,"版本备份与恢复",()=>VersionMenu(m));
        ActionButton(box,"打开所在文件夹",()=>Open(Path.GetDirectoryName(m.File)));
        if(Regex.IsMatch(m.Workshop,@"^\d+$"))ActionButton(box,"查看创意工坊页面",()=>Open("https://steamcommunity.com/sharedfiles/filedetails/?id="+m.Workshop));
    }
    static void Open(string s){Process.Start(new ProcessStartInfo(s){UseShellExecute=true});}
    void FocusMod(Mod m){
        Navigate("all",null,true);rows.SelectedIndex=shown.IndexOf(m);if(rows.SelectedItem!=null)rows.ScrollIntoView(rows.SelectedItem);
    }
    Button Property(Panel host,string title,string value,Action act) {
        var d=new DockPanel();DockIn(d,Label(title,Muted,12),Dock.Left);DockIn(d,Icon("\uE76C",Muted,10),Dock.Right);
        var text=Label(value);text.TextAlignment=TextAlignment.Right;DockIn(d,text,Dock.Right,8);
        var b=ButtonOf(d,act);b.HorizontalContentAlignment=HorizontalAlignment.Stretch;b.ToolTip=value;
        b.Padding=new Thickness(4,8,4,8);host.Children.Add(b);return b;
    }
    void ActionButton(Panel parent,string title,Action act) {
        var b=ButtonOf(title,act,null);b.Margin=new Thickness(0,7,0,0);parent.Children.Add(b);
    }
    void Bind(){
        Wire("ScanPacks",ScanResources);
        BindMonitor();BindBrowser();Wire("UndoPlan",()=>StepPlan(-1));Wire("RedoPlan",()=>StepPlan(1));
        Wire("Min",()=>win.WindowState=WindowState.Minimized);
        Wire("Max",()=>win.WindowState=win.WindowState==WindowState.Maximized?WindowState.Normal:WindowState.Maximized);
        Wire("Exit",win.Close);
        win.StateChanged+=(s,e)=>{Btn("Max").Content=win.WindowState==WindowState.Maximized?"\uE923":"\uE922";Find<Border>("Frame").Margin=new Thickness(win.WindowState==WindowState.Maximized?8:0);};
        win.SizeChanged+=(s,e)=>{
            Find<ColumnDefinition>("NavWidth").Width=new GridLength(win.ActualWidth<1130?184:214);
            Find<ColumnDefinition>("SideWidth").Width=new GridLength(win.ActualWidth<1130?254:win.ActualWidth>1450?332:296);
        };
        Wire("Clear",()=>query.Clear());Wire("Reset",()=>{if(All.Count==0){if(gameReady)Import(null);else ChooseDirectory(true);}else Navigate(query.Text!=""||filter!="全部状态"?section:"all");});
        Wire("Refresh",Refresh);Wire("Apply",()=>Apply());Wire("Launch",Launch);Wire("Revert",Revert);
        Wire("Vanilla",Vanilla);
        Wire("Presets",Presets);Wire("Status",()=>{if(UpdateCount>0&&section!="updates"&&!File.Exists(tx.Pending)&&notice=="")Navigate("updates");else Review();});Wire("Settings",()=>Navigate("settings"));Wire("Batch",Batch);
        Wire("Import",()=>Import(null));
        Wire("SelectAll",()=>{if(Selected.Count==shown.Count)rows.UnselectAll();else rows.SelectAll();});
        Wire("Filter",()=>Options(false));Wire("Sort",()=>Options(true));
        rows.SelectionChanged+=(s,e)=>{
            Details();
            if(!drawing&&!IsDashboard)InspectWorkshopCover();
        };
        query.TextChanged+=(s,e)=>{if(!drawing){filteredFolds.Clear();Draw();ScrollTop(rows);}};
        win.PreviewKeyDown+=(s,e)=>{
            if(installing){e.Handled=true;return;}
            if(BrowserKey(e.Key==Key.System?e.SystemKey:e.Key,Keyboard.Modifiers)){e.Handled=true;return;}
            if(InOrder){
                if(orderEditor!=null)orderEditor.KeyDown(e);
                else if(e.Key==Key.Escape){Browse(false);e.Handled=true;}
                else if(e.Key==Key.F5){OrderPage();e.Handled=true;}
                return;
            }
            if(Keyboard.Modifiers==ModifierKeys.Control&&e.Key==Key.F){if(IsDashboard)Navigate("all");if(All.Count>0){query.Focus();query.SelectAll();}}
            else if(Keyboard.Modifiers==ModifierKeys.Control&&e.Key==Key.S)Apply();
            else if(e.Key==Key.F5)Refresh();
            else if(e.Key==Key.Escape){if(Editing)Navigate("studio");else query.Clear();}
            else if(query.IsKeyboardFocusWithin)return;
            else if(e.Key==Key.Z&&Keyboard.Modifiers==ModifierKeys.Control)StepPlan(-1);
            else if(e.Key==Key.Y&&Keyboard.Modifiers==ModifierKeys.Control)StepPlan(1);
            else if(IsDashboard)return;
            else if(MenuKey(e)&&rows.IsKeyboardFocusWithin&&Selected.Count>0)OpenMenu(ModMenu(Selected),(ListBoxItem)rows.SelectedItem,PlacementMode.Bottom);
            else if(e.Key==Key.A && Keyboard.Modifiers==ModifierKeys.Control)rows.SelectAll();
            else if(!rows.IsKeyboardFocusWithin||Keyboard.FocusedElement is Button||Selected.Count==0)return;
            else if(e.Key==Key.Delete)SetMods(Selected,false);
            else if(e.Key==Key.Space)SetMods(Selected,!Selected.All(x=>x.On));
            else return;e.Handled=true;
        };
        win.Drop+=(s,e)=>{if(InOrder)return;var files=e.Data.GetData(DataFormats.FileDrop) as string[];
            if(files!=null&&files.Length==1&&Data.Same(Path.GetExtension(files[0]),".zip"))Import(files[0]);};
        win.Closing+=(s,e)=>{
            if(installing||!CanLeaveOrder()||!CanReload()){e.Cancel=true;return;}
            p.Width=win.RestoreBounds.Width;p.Height=win.RestoreBounds.Height;p.Max=win.WindowState==WindowState.Maximized;Save();
        };
    }
    public Manager(string dir,bool native=true,bool inspectOnly=false){
        useGameData=native;readOnly=inspectOnly;
        home=dir;p=Prefs.Load(home);LoadLooks();LoadCovers();
        using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("Main.xaml"))win=(Window)XamlReader.Load(stream);
        win.Title=Product.Title+" "+Product.Version;
        Txt("ProductName").Text=Product.Name;
        Txt("ProductCaption").Text="模组管理器  ·  "+Product.Version;
        Txt("ProductName").ToolTip=win.Title;
        rows=Find<ListBox>("Rows");query=Find<TextBox>("Query");
        win.Width=Math.Max(960,Math.Min(p.Width,SystemParameters.WorkArea.Width-24));
        win.Height=Math.Max(580,Math.Min(p.Height,SystemParameters.WorkArea.Height-24));
        if(p.Start=="studio")section="studio";
        Bind();if(p.Max)win.WindowState=WindowState.Maximized;
        Reload();
        if(section=="studio"&&!All.Any(x=>HeroOf(x)!="")){section="all";Draw();}
    }
    [STAThread] public static void Main(){
        bool alone;
        using(var mutex=new Mutex(true,"Local\\SpireModManager6",out alone)){
            if(!alone){MessageBox.Show(Product.Name+"已经打开。",Product.Title);return;}
            try{
                var app=new Application();
                var dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"STS2-ModManager");
                Directory.CreateDirectory(dir);
                var mgr=new Manager(dir);
                app.DispatcherUnhandledException+=(s,e)=>{e.Handled=true;mgr.ActionError(e.Exception);};
                mgr.win.ContentRendered+=(s,e)=>{if(File.Exists(mgr.tx.Pending))mgr.Review();else if(mgr.p.CheckUpdates)mgr.CheckRelease(true);};
                app.Run(mgr.win);
            }catch(Exception e){MessageBox.Show(e.ToString(),Product.Name+"启动失败");}
        }
    }
}
}
