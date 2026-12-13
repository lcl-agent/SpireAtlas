using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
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
    bool drawing;
    const string Gold="#EFC686",Light="#EAF0F7",Muted="#9AA9BC",Green="#70D5B3",Warn="#FFAB88",Panel="#292F3A";
    static Brush Ink(string color){return (Brush)new BrushConverter().ConvertFromString(color);}
    T Find<T>(string id) where T:class {return win.FindName(id) as T;}
    Button Btn(string id){return Find<Button>(id);}
    TextBlock Txt(string id){return Find<TextBlock>(id);}
    StackPanel Stack(string id){return Find<StackPanel>(id);}
    List<Mod> All {get{return cat.All;}}
    List<Mod> Dirty {get{return All.Where(m=>m.Dirty).ToList();}}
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
    static Border Tile(Mod m,int size) {
        var tag=m.Category.Split('/')[0];
        var glyph="\uE74C";string color="#8FB6DE";
        switch(tag) {
            case "角色外观":glyph="\uE77B";color="#B4A1F2";break;
            case "卡面与图标":glyph="\uE8B9";color="#81D5BF";break;
            case "特效动画":glyph="\uE945";color=Gold;break;
            case "工具":glyph="\uE90F";color="#92BFF7";break;
            case "前置与优化":glyph="\uE950";color="#75C8DA";break;
        }
        var icon=Icon(glyph,color,size*.48);icon.HorizontalAlignment=HorizontalAlignment.Center;
        return new Border{Width=size,Height=size,CornerRadius=new CornerRadius(size*.26),VerticalAlignment=VerticalAlignment.Center,Background=Ink("#1F"+color.Substring(1)),Child=icon};
    }
    void Wire(string id,Action action){Btn(id).Click+=(s,e)=>action();}
    void Save() {p.Save(home);}
    void Edited(){Save();foreach(var m in All)m.Decorate(p);Draw();}
    void Reload() {
        cat=Catalog.Load(p,useGameData);ResetHistory();session=useGameData?Session.Read(LogFile):new Session();tx=new Transactions(home,p);
        Txt("GameVer").Text=cat.GameVersion;
        Draw();
    }
    bool CanReload(){return Dirty.Count==0||Confirm("放弃未应用的改动？","有 "+Dirty.Count+" 项开关还未写入磁盘。","放弃改动");}
    void Navigate(string target) {
        if(target=="studio"||target=="all")p.Start=target;
        section=target;drawing=true;query.Clear();filter="全部状态";drawing=false;
        Draw(); ScrollTop(rows);
        Find<ScrollViewer>("StudioScroll").ScrollToTop();
        Find<ScrollViewer>("DetailScroll").ScrollToTop();
    }
    static void ScrollTop(ListBox list) { if(list.Items.Count>0)list.ScrollIntoView(list.Items[0]); }
    static bool InCategory(string value,string key) {return value==key||value.StartsWith(key+"/",StringComparison.Ordinal);}
    bool Match(Mod m,string key) {
        if(key=="studio"||key.StartsWith("edit:"))return false;
        if(key.StartsWith("h:"))return ForHero(key.Substring(2)).Contains(m);
        if(key.StartsWith("c:"))return InCategory(m.Category,key.Substring(2));
        if(key.StartsWith("b:"))return m.Bundle==key.Substring(2);
        switch(key) {
            case "star":return m.Star;
            case "issue":return m.Issues.Count>0;
            case "dirty":return m.Dirty;
            case "none":return m.Category=="";
            case "已启用":return m.On;
            case "已停用":return !m.On;
            case "本地":case "创意工坊":return m.Source==key;
            default:return true;
        }
    }
    void Heading(string title,Action add=null) {
        var dock=new DockPanel{Margin=new Thickness(10,13,4,5)};
        if(add!=null){var b=ButtonOf(Icon("\uE710",Muted,12),add);b.Padding=new Thickness(6);b.ToolTip="新建分类";DockIn(dock,b,Dock.Right);}
        DockIn(dock,Label(title,"#8D9AAF",12,true),Dock.Left);Stack("Nav").Children.Add(dock);
    }
    void NavItem(string title,string key,string glyph,bool sub=false,bool parent=false) {
        bool active=section==key||(Editing&&key=="studio");
        if(active)Txt("Title").Text=key.StartsWith("c:")?key.Substring(2).Replace("/","  /  "):title;
        var dock=new DockPanel();
        var fg=active?Gold:"#C2CCDA";
        if(parent){
            var toggle=ButtonOf(Icon(p.Closed.Contains(title)?"\uE76C":"\uE70D",fg,11),()=>{
                if(!p.Closed.Remove(title))p.Closed.Add(title);Save();Navigation();
            });toggle.Padding=new Thickness(4);DockIn(dock,toggle,Dock.Left);
        } else {
            var i=Icon(glyph,active?Gold:"#909EB1",sub?9:15);i.Width=sub?15:20;DockIn(dock,i,Dock.Left);
        }
        var count=All.Count(x=>Match(x,key));
        DockIn(dock,Label(key=="studio"?Heroes.Length.ToString():count.ToString(),active?Gold:"#95A2B4",12),Dock.Right);
        var text=Label(title,fg,13,active);text.Margin=new Thickness(8,0,4,0);DockIn(dock,text,Dock.Left);
        var b=ButtonOf(dock,()=>Navigate(key));b.Padding=new Thickness(sub?32:11,0,11,0);
        b.Height=sub?31:36;b.HorizontalContentAlignment=HorizontalAlignment.Stretch;
        if(active)b.Background=Ink("#39332D");
        if(key.StartsWith("c:")||key.StartsWith("b:")) {
            b.ToolTip="右键管理 · 可将模组拖到这里";
            b.PreviewMouseRightButtonUp+=(s,e)=>{e.Handled=true;ManageGroup(key);};
            b.AllowDrop=true;
            b.Drop+=(s,e)=>{if(e.Data.GetDataPresent(typeof(Mod[]))){e.Handled=true;Assign(((Mod[])e.Data.GetData(typeof(Mod[]))).ToList(),key);}};
        }
        Stack("Nav").Children.Add(b);
    }
    void Navigation(){
        Stack("Nav").Children.Clear();
        if(section.StartsWith("h:"))Txt("Title").Text=section.Substring(2)+"  /  相关模组";
        NavItem("角色搭配","studio","\uE790");NavItem("模组库","all","\uE80A");NavItem("我的收藏","star","\uE734");
        NavItem("待应用","dirty","\uE823");NavItem("需要处理","issue","\uE7BA");
        Heading("分类",()=>NewCategory(""));
        foreach(var pair in p.categories) {
            NavItem(pair.Key,"c:"+pair.Key,"\uE8B7",false,pair.Value.Count>0);
            if(!p.Closed.Contains(pair.Key))foreach(var sub in pair.Value)NavItem(sub,"c:"+pair.Key+"/"+sub,"\uE915",true);
        }
        NavItem("未分类","none","\uE8B7");
        Heading("套装");foreach(string b in p.bundles.Values.Where(x=>!String.IsNullOrWhiteSpace(x)).Distinct().OrderBy(x=>x))NavItem(b,"b:"+b,"\uE8F1");
    }
    IEnumerable<Mod> Results() {
        var words=query.Text.Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries);
        var pool=section.StartsWith("h:")?ForHero(section.Substring(2)):All.Where(m=>Match(m,section));
        var data=pool.Where(m=>Match(m,filter)&&words.All(w=>
            string.Join(" ",m.Name,m.Id,m.Note,m.Category,m.Bundle,m.Workshop,m.Author).IndexOf(w,StringComparison.OrdinalIgnoreCase)>=0));
        switch(p.Sort) {
            case "名称":return data.OrderBy(m=>m.Name);
            case "分类":return data.OrderBy(m=>m.Category).ThenBy(m=>m.Name);
            case "启用优先":return data.OrderByDescending(m=>m.On).ThenBy(m=>m.Name);
            case "来源":return data.OrderBy(m=>m.Source).ThenBy(m=>m.Name);
            default:return data.OrderByDescending(m=>m.Star).ThenBy(m=>m.Name);
        }
    }
    ListBoxItem Row(Mod m) {
        var dock=new DockPanel{Height=66,Margin=new Thickness(13,0,10,0)};
        var tile=Tile(m,36);tile.Margin=new Thickness(0,0,12,0);DockIn(dock,tile,Dock.Left);
        var knob=new Border{Width=38,Height=21,CornerRadius=new CornerRadius(11),Background=Ink(m.On?Green:"#475264"),
            Child=new Border{Width=15,Height=15,Margin=new Thickness(3),CornerRadius=new CornerRadius(8),Background=Ink(m.On?"#15322B":"#D8E0EB"),HorizontalAlignment=m.On?HorizontalAlignment.Right:HorizontalAlignment.Left}};
        var toggle=ButtonOf(knob,()=>SetMods(new[]{m},!m.On));toggle.ToolTip=m.On?"停用":"启用";toggle.Padding=new Thickness(5,10,5,10);
        DockIn(dock,toggle,Dock.Right);
        var star=ButtonOf(Icon(m.Star?"\uE735":"\uE734",m.Star?Gold:"#747F91",14),()=>Star(m));
        star.ToolTip=m.Star?"取消收藏":"收藏";DockIn(dock,star,Dock.Right,3);
        var version=Label(m.Version,Muted,12);version.Width=69;version.ToolTip=m.Version;DockIn(dock,version,Dock.Right);
        if(m.Dirty||m.Issues.Count>0) {
            var mark=Label(m.Issues.Count>0?"⚠":"●",m.Issues.Count>0?Warn:Gold,13);
            mark.ToolTip=m.Issues.Count>0?string.Join("\n",m.Issues):"待应用";DockIn(dock,mark,Dock.Right,7);
        }
        var title=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,8,0)};
        title.Children.Add(Label(m.Name,m.On?Light:"#AEB7C6",14,true));
        var sub=Label(string.Join("   ·   ",new[]{m.Note,m.Category.Replace("/"," / "),m.Bundle,m.Source}.Where(x=>x!="")),Muted,12);
        sub.Margin=new Thickness(0,4,0,0);title.Children.Add(sub);title.ToolTip=m.Name+"\n"+m.File;
        DockIn(dock,title,Dock.Left);
        var row=new ListBoxItem{Content=dock,Tag=m};
        row.PreviewMouseRightButtonDown+=(s,e)=>{if(!row.IsSelected)rows.SelectedItem=row;e.Handled=true;};
        row.PreviewMouseRightButtonUp+=(s,e)=>{e.Handled=true;Batch();};
        row.MouseDoubleClick+=(s,e)=>{if(!e.Handled)Note(m);};
        Point origin=new Point();bool hit=false;
        row.PreviewMouseLeftButtonDown+=(s,e)=>{origin=e.GetPosition(rows);hit=true;};
        row.MouseMove+=(s,e)=>{
            if(hit&&e.LeftButton==MouseButtonState.Pressed&&(origin-e.GetPosition(rows)).Length>9) {
                hit=false;DragDrop.DoDragDrop(row,new DataObject(typeof(Mod[]),Selected.ToArray()),DragDropEffects.Copy);
            }
        };
        row.MouseLeave+=(s,e)=>hit=false;
        return row;
    }
    void Draw(string message="") {
        notice=message;drawing=true;TrackPlan();cat.Check();
        foreach(var hero in Heroes){
            var active=Outfits(hero).Where(g=>g.Any(m=>m.On)).ToList();
            if(active.Count>1)foreach(var g in active)g.First(m=>m.On).Issues.Add(hero+" 同时启用了多套外观，请核对");
        }
        var selected=Selected.Select(m=>m.File).ToList();
        var scroll=ChildScroll(rows);double position=scroll==null?0:scroll.VerticalOffset;
        Navigation();
        Find<Grid>("Studio").Visibility=(section=="studio"||Editing)?Visibility.Visible:Visibility.Collapsed;
        Find<Grid>("LibraryView").Visibility=(section=="studio"||Editing)?Visibility.Collapsed:Visibility.Visible;
        shown=Results().ToList();rows.Items.Clear();
        foreach(var m in shown) {var row=Row(m);rows.Items.Add(row);if(selected.Contains(m.File))row.IsSelected=true;}
        if(rows.SelectedIndex<0&&shown.Count>0)rows.SelectedIndex=0;
        if(scroll!=null)scroll.ScrollToVerticalOffset(position);
        Find<FrameworkElement>("Empty").Visibility=shown.Count==0?Visibility.Visible:Visibility.Collapsed;
        Txt("EmptyText").Text=All.Count==0?"尚未发现模组":section=="issue"?"没有需要处理的模组":section=="dirty"?"没有待应用的更改":"没有匹配的模组";
        Btn("Reset").Content=All.Count==0?"设置目录":"返回全部模组";
        Txt("Hint").Visibility=query.Text==""?Visibility.Visible:Visibility.Hidden;
        Btn("Clear").Visibility=Txt("Hint").Visibility==Visibility.Visible?Visibility.Collapsed:Visibility.Visible;
        Btn("Filter").Content=filter+"  ▾";Btn("Sort").ToolTip="排序 · "+p.Sort;
        int n=Dirty.Count;
        Btn("Apply").IsEnabled=n>0;Btn("Apply").Content=n==0?"应用更改":"应用更改  "+n;
        Btn("Apply").Background=Ink(n>0?"#356555":Panel);
        Btn("Revert").Content=n>0?"放弃更改":"撤回上次";
        Btn("Revert").IsEnabled=n>0||File.Exists(tx.Last);
        bool pending=File.Exists(tx.Pending);
        int problems=All.Count(m=>m.Issues.Count>0)+cat.Errors.Count+(cat.NativeDisabled?1:0);
        Txt("StatusText").Text=pending?"⚠   上次操作中断，点击恢复":notice!=""?notice:problems>0?"⚠   "+problems+" 项提醒，点击查看":n>0?"●   "+n+" 项更改尚未应用":"✓   已同步  ·  "+All.Count(m=>m.On)+" / "+All.Count+" 个模组已启用";
        Txt("StatusText").Foreground=Ink(pending||problems>0?Warn:n>0?Gold:Green);
        drawing=false;Details();
    }
    static ScrollViewer ChildScroll(DependencyObject root){
        if(root is ScrollViewer)return (ScrollViewer)root;
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++){
            var found=ChildScroll(VisualTreeHelper.GetChild(root,i));if(found!=null)return found;
        }return null;
    }
    void Details(){
        if(drawing)return;
        if(Editing){Editor(section.Substring(5));return;}
        if(section=="studio"){Studio();return;}
        var box=Stack("Details");box.Children.Clear();Find<ScrollViewer>("DetailScroll").ScrollToTop();
        var list=Selected;
        Txt("Stats").Text=shown.Count+" 个模组    ·    "+shown.Count(x=>x.On)+" 已启用    ·    "+shown.Count(x=>!x.On)+" 已停用"+(list.Count>1?"    ·    选中 "+list.Count:"");
        Btn("Batch").IsEnabled=list.Count>0;Btn("SelectAll").IsEnabled=shown.Count>0;
        Btn("SelectAll").Content=shown.Count==list.Count && list.Count>0?"取消全选":"全选";
        if(section.StartsWith("h:")){ActionButton(box,"返回角色搭配",()=>Navigate("studio"));Divider(box);}
        if(section.StartsWith("b:")||section.StartsWith("c:")){
            ActionButton(box,"管理当前"+(section.StartsWith("b:")?"套装":"分类"),()=>ManageGroup(section));Divider(box);
        }
        if(list.Count==0){
            box.Children.Add(Label("模组详情",Light,16,true));box.Children.Add(Wrap("选择一个模组查看详情。按住 Ctrl 或 Shift 可以多选。"));
            ActionButton(box,"查看诊断",Review);return;
        }
        if(list.Count>1){
            box.Children.Add(Label("已选择 "+list.Count+" 个模组",Light,17,true));
            box.Children.Add(Wrap("启用 "+list.Count(x=>x.On)+"    停用 "+list.Count(x=>!x.On)));
            ActionButton(box,"启用所选",()=>SetMods(list,true));ActionButton(box,"停用所选",()=>SetMods(list,false));
            ActionButton(box,"创建外观套装",()=>MakeSet(list));ActionButton(box,"移入分类",()=>ChooseGroup(list,false));ActionButton(box,"加入套装",()=>ChooseGroup(list,true));Divider(box);
            foreach(var item in list)box.Children.Add(Wrap(item.Name));return;
        }
        var m=list[0];
        var head=new DockPanel();
        DockIn(head,Tile(m,42),Dock.Left);
        var badge=Label(m.Dirty?(m.On?"待启用":"待停用"):m.On?"已启用":"已停用",m.Dirty?Gold:m.On?Green:Muted,12,true);
        badge.HorizontalAlignment=HorizontalAlignment.Right;DockIn(head,badge,Dock.Right);box.Children.Add(head);
        var name=Wrap(m.Name,Light,18);name.FontWeight=FontWeights.Bold;name.Margin=new Thickness(0,12,0,0);box.Children.Add(name);
        box.Children.Add(Wrap(m.Version+"    ·    "+(m.Author==""?"未知作者":m.Author),Muted,12));
        foreach(var err in m.Issues)box.Children.Add(Wrap(err,Warn));
        if(m.Pair)ActionButton(box,"核对并归档旧清单",()=>Archive(m));
        if(m.Issues.Count>0)ActionButton(box,"检查所有依赖",Review);
        Divider(box);
        Property(box,"角色",HeroOf(m)==""?"设置角色":HeroOf(m),()=>AssignHero(new[]{m}));
        Property(box,"搭配",IsBody(m)?"外观主体":m.Bundle==""?"独立切换":"跟随套装",()=>SetBody(m));
        Property(box,"分类",m.Category==""?"未分类":m.Category.Replace("/"," / "),()=>ChooseGroup(list,false));
        Property(box,"套装",m.Bundle==""?"加入套装":m.Bundle,()=>ChooseGroup(list,true));
        Property(box,"备注",m.Note==""?"添加备注":m.Note,()=>Note(m));
        if(m.Note.Length>16)box.Children.Add(Wrap(m.Note));
        Divider(box);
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
        if(session.Complete)box.Children.Add(Wrap("上次启动    "+(session.Ids.Contains(m.Id)?"已加载":"未在加载列表中"),Muted,12));
        box.Children.Add(Wrap("ID    "+m.Id,Muted,12));
        box.Children.Add(Wrap("来源    "+m.Source+"  "+m.Workshop,Muted,12));
        if(m.MinGame!="")box.Children.Add(Wrap("最低游戏版本    "+m.MinGame,Muted,12));
        ActionButton(box,"打开所在文件夹",()=>Open(Path.GetDirectoryName(m.File)));
        if(Regex.IsMatch(m.Workshop,@"^\d+$"))ActionButton(box,"查看创意工坊页面",()=>Open("https://steamcommunity.com/sharedfiles/filedetails/?id="+m.Workshop));
    }
    static void Open(string s){Process.Start(new ProcessStartInfo(s){UseShellExecute=true});}
    void FocusMod(Mod m){
        Navigate("all");rows.SelectedIndex=shown.IndexOf(m);if(rows.SelectedItem!=null)rows.ScrollIntoView(rows.SelectedItem);
    }
    void Property(Panel host,string title,string value,Action act) {
        var d=new DockPanel();DockIn(d,Label(title,Muted,12),Dock.Left);DockIn(d,Icon("\uE76C",Muted,10),Dock.Right);
        var text=Label(value);text.TextAlignment=TextAlignment.Right;DockIn(d,text,Dock.Right,8);
        var b=ButtonOf(d,act);b.HorizontalContentAlignment=HorizontalAlignment.Stretch;b.ToolTip=value;
        b.Padding=new Thickness(4,8,4,8);host.Children.Add(b);
    }
    void ActionButton(Panel parent,string title,Action act) {
        var b=ButtonOf(title,act,null);b.Margin=new Thickness(0,7,0,0);parent.Children.Add(b);
    }
    void Bind(){
        Wire("UndoPlan",()=>StepPlan(-1));Wire("RedoPlan",()=>StepPlan(1));
        Wire("Min",()=>win.WindowState=WindowState.Minimized);
        Wire("Max",()=>win.WindowState=win.WindowState==WindowState.Maximized?WindowState.Normal:WindowState.Maximized);
        Wire("Exit",win.Close);
        win.StateChanged+=(s,e)=>{Btn("Max").Content=win.WindowState==WindowState.Maximized?"\uE923":"\uE922";Find<Border>("Frame").Margin=new Thickness(win.WindowState==WindowState.Maximized?8:0);};
        win.SizeChanged+=(s,e)=>{
            Find<ColumnDefinition>("NavWidth").Width=new GridLength(win.ActualWidth<1130?184:214);
            Find<ColumnDefinition>("SideWidth").Width=new GridLength(win.ActualWidth<1130?254:win.ActualWidth>1450?332:296);
        };
        Wire("Clear",()=>query.Clear());Wire("Reset",()=>{if(All.Count==0)Settings();else Navigate("all");});
        Wire("Refresh",Refresh);Wire("Apply",()=>Apply());Wire("Launch",Launch);Wire("Revert",Revert);
        Wire("Presets",Presets);Wire("Status",Review);Wire("Settings",Settings);Wire("Batch",Batch);
        Wire("Import",()=>Import(null));
        Wire("SelectAll",()=>{if(Selected.Count==shown.Count)rows.UnselectAll();else rows.SelectAll();});
        Wire("Filter",()=>{var s=Pick("筛选模组",new[]{"全部状态","已启用","已停用","创意工坊","本地"});if(s!=null){filter=s;Draw();ScrollTop(rows);}});
        Wire("Sort",()=>{var s=Pick("排序方式",new[]{"默认","名称","分类","启用优先","来源"},"默认按收藏优先、名称升序排列。");if(s!=null){p.Sort=s;Save();Draw();ScrollTop(rows);}});
        rows.SelectionChanged+=(s,e)=>Details();
        query.TextChanged+=(s,e)=>{if(!drawing){Draw();ScrollTop(rows);}};
        win.PreviewKeyDown+=(s,e)=>{
            if(installing){e.Handled=true;return;}
            if(Keyboard.Modifiers==ModifierKeys.Control&&e.Key==Key.F){if(Editing||section=="studio")Navigate("all");query.Focus();query.SelectAll();}
            else if(Keyboard.Modifiers==ModifierKeys.Control&&e.Key==Key.S)Apply();
            else if(e.Key==Key.F5)Refresh();
            else if(e.Key==Key.Escape){if(Editing)Navigate("studio");else query.Clear();}
            else if(query.IsKeyboardFocusWithin)return;
            else if(e.Key==Key.Z&&Keyboard.Modifiers==ModifierKeys.Control)StepPlan(-1);
            else if(e.Key==Key.Y&&Keyboard.Modifiers==ModifierKeys.Control)StepPlan(1);
            else if(e.Key==Key.A && Keyboard.Modifiers==ModifierKeys.Control)rows.SelectAll();
            else if(e.Key==Key.Delete)SetMods(Selected,false);
            else if(e.Key==Key.Space&&rows.IsKeyboardFocusWithin&&Selected.Count>0)SetMods(Selected,!Selected.All(x=>x.On));
            else return;e.Handled=true;
        };
        win.Drop+=(s,e)=>{var files=e.Data.GetData(DataFormats.FileDrop) as string[];
            if(files!=null&&files.Length==1&&Data.Same(Path.GetExtension(files[0]),".zip"))Import(files[0]);};
        win.Closing+=(s,e)=>{
            if(installing||!CanReload()){e.Cancel=true;return;}
            p.Width=win.RestoreBounds.Width;p.Height=win.RestoreBounds.Height;p.Max=win.WindowState==WindowState.Maximized;Save();
        };
    }
    public Manager(string dir,bool native=true){
        useGameData=native;
        home=dir;p=Prefs.Load(home);LoadLooks();LoadCovers();
        using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("Main.xaml"))win=(Window)XamlReader.Load(stream);
        rows=Find<ListBox>("Rows");query=Find<TextBox>("Query");
        win.Width=Math.Max(960,Math.Min(p.Width,SystemParameters.WorkArea.Width-24));
        win.Height=Math.Max(580,Math.Min(p.Height,SystemParameters.WorkArea.Height-24));
        if(p.Start=="studio")section="studio";
        Bind();if(p.Max)win.WindowState=WindowState.Maximized;
        Reload();
        if(section=="studio"&&!All.Any(x=>HeroOf(x)!=""))Navigate("all");
    }
    [STAThread] public static void Main(){
        bool alone;
        using(var mutex=new Mutex(true,"Local\\SpireModManager6",out alone)){
            if(!alone){MessageBox.Show("模组管理器已经打开。");return;}
            try{
                var app=new Application();
                var dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"STS2-ModManager");
                Directory.CreateDirectory(dir);
                var mgr=new Manager(dir);
                app.DispatcherUnhandledException+=(s,e)=>{e.Handled=true;MessageBox.Show(e.Exception.Message,"操作未完成");};
                mgr.win.ContentRendered+=(s,e)=>{if(File.Exists(mgr.tx.Pending))mgr.Review();};
                app.Run(mgr.win);
            }catch(Exception e){MessageBox.Show(e.ToString(),"启动失败");}
        }
    }
}
}
