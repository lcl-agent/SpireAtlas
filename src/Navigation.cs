using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Spire {
public partial class Manager {
    // Page navigation never stores mod switches. Undo/redo owns those separately.
    sealed class Page {
        public string Key,Facet,Search,Filter,Sort,Title;
        public string[] Selection;
        public string[] Folded,FilteredFolds;
        public double ListOffset,DetailOffset,NavOffset,StudioOffset;
    }
    readonly List<Page> past=new List<Page>(),future=new List<Page>();
    bool InSettings {get{return section=="settings"||section=="settings-updates";}}
    bool InOrder {get{return section=="order";}}
    bool HeroList {get{return section.StartsWith("h:")||section=="shared";}}
    bool IsDashboard {get{return InOrder||section=="studio"||Editing||section=="presets"||section=="share"||InLogs||InSettings;}}
    // A switch change may temporarily hide the selected row under an active filter.
    string[] hiddenSelection;
    Page Capture(){
        var sc=ChildScroll(rows);
        return new Page{Key=section,Facet=p.Facet,Search=query.Text,Filter=filter,Sort=p.Sort,Title=Txt("Title").Text,
            Selection=hiddenSelection??Selected.Select(RowKey).ToArray(),ListOffset=sc==null?0:sc.VerticalOffset,
            Folded=foldedGroups.ToArray(),FilteredFolds=filteredFolds.ToArray(),
            DetailOffset=Find<ScrollViewer>("DetailScroll").VerticalOffset,NavOffset=Find<ScrollViewer>("NavScroll").VerticalOffset,
            StudioOffset=Find<ScrollViewer>("StudioScroll").VerticalOffset};
    }
    static void Remember(List<Page> stack,Page page){
        stack.Add(page);if(stack.Count>80)stack.RemoveAt(0);
    }
    bool PageExists(string key) {
        if(key.StartsWith("w:"))return All.Any(m=>m.Workshop==key.Substring(2));
        if(key.StartsWith("c:"))return Categories().Contains(key.Substring(2));
        if(key.StartsWith("b:"))return p.bundles.Values.Contains(key.Substring(2));
        return true;
    }
    static string FacetOf(string key,string fallback){
        if(key.StartsWith("t:"))return "用途";
        if(key.StartsWith("c:")||key.StartsWith("b:")||key=="none")return "自定义";
        return fallback;
    }
    void NavigationState(){
        past.RemoveAll(x=>!PageExists(x.Key));future.RemoveAll(x=>!PageExists(x.Key));
        Btn("Back").IsEnabled=past.Count>0;Btn("Forward").IsEnabled=future.Count>0;
        Btn("Back").ToolTip="返回"+(past.Count==0?"":" · "+past.Last().Title)+"    Alt + ←";
        Btn("Forward").ToolTip="前进"+(future.Count==0?"":" · "+future.Last().Title)+"    Alt + →";
    }
    void Navigate(string target,string facet=null,bool linked=false) {
        if(InOrder&&(target=="order"||!CanLeaveOrder()))return;
        string next=FacetOf(target,facet??p.Facet);
        if(section==target&&facet!=null&&next!=p.Facet){
            var current=Capture();Remember(past,current);future.Clear();
            p.Facet=next;Navigation();NavigationState();return;
        }
        if(section!=target||next!=p.Facet||query.Text!=""||filter!="全部状态"||linked){
            Remember(past,Capture());future.Clear();
        }
        Visit(new Page{Key=target,Facet=next,Search="",Filter="全部状态",Sort=p.Sort,NavOffset=Find<ScrollViewer>("NavScroll").VerticalOffset});
    }
    void Visit(Page page,string message=""){
        hiddenSelection=null;drawing=true;section=page.Key;p.Facet=page.Facet;p.Sort=page.Sort;filter=page.Filter;
        foldedGroups.Clear();filteredFolds.Clear();
        if(page.Folded!=null)foldedGroups.UnionWith(page.Folded);
        if(page.FilteredFolds!=null)filteredFolds.UnionWith(page.FilteredFolds);
        if(section=="studio"||section=="all")p.Start=section;
        if(section.StartsWith("c:")&&section.Contains("/"))p.Closed.Remove(section.Substring(2).Split('/')[0]);
        query.Text=page.Search;
        rows.UnselectAll();Draw(message);
        if(page.Selection!=null&&!IsDashboard){
            drawing=true;rows.UnselectAll();
            foreach(ListBoxItem row in rows.Items)if(page.Selection.Contains(RowKey((Mod)row.Tag),StringComparer.OrdinalIgnoreCase))rows.SelectedItems.Add(row);
            if(rows.SelectedItems.Count<page.Selection.Length)hiddenSelection=page.Selection;
            if(rows.SelectedIndex<0&&page.Selection.Length>0&&shown.Count>0)rows.SelectedIndex=0;
            drawing=false;Details();
        }
        win.UpdateLayout();
        var scroll=ChildScroll(rows);if(scroll!=null)scroll.ScrollToVerticalOffset(page.ListOffset);
        Find<ScrollViewer>("DetailScroll").ScrollToVerticalOffset(page.DetailOffset);
        Find<ScrollViewer>("StudioScroll").ScrollToVerticalOffset(page.StudioOffset);
        Find<ScrollViewer>("NavScroll").ScrollToVerticalOffset(page.NavOffset);
    }
    void Browse(bool forward){
        if(installing)return;
        NavigationState();
        var source=forward?future:past;
        if(source.Count==0||!CanLeaveOrder())return;
        Remember(forward?past:future,Capture());
        var page=source.Last();source.RemoveAt(source.Count-1);Visit(page);
    }
    bool BrowserKey(Key key,ModifierKeys mods){
        if(mods==ModifierKeys.Alt&&(key==Key.Left||key==Key.Right)){Browse(key==Key.Right);return true;}
        if(key==Key.BrowserBack||key==Key.BrowserForward){Browse(key==Key.BrowserForward);return true;}
        return false;
    }
    void SideButton(object sender,MouseButtonEventArgs e){
        if(e.ChangedButton!=MouseButton.XButton1&&e.ChangedButton!=MouseButton.XButton2)return;
        e.Handled=true;
        if(e.RoutedEvent==Mouse.PreviewMouseDownEvent)Browse(e.ChangedButton==MouseButton.XButton2);
    }
    void BindBrowser(){
        Wire("Back",()=>Browse(false));Wire("Forward",()=>Browse(true));
        rows.SelectionChanged+=(s,e)=>{if(!drawing)hiddenSelection=null;};
        query.TextChanged+=(s,e)=>{if(!drawing)hiddenSelection=null;};
        win.AddHandler(Mouse.PreviewMouseDownEvent,new MouseButtonEventHandler(SideButton),true);
        win.AddHandler(Mouse.PreviewMouseUpEvent,new MouseButtonEventHandler(SideButton),true);
        win.CommandBindings.Add(new CommandBinding(NavigationCommands.BrowseBack,(s,e)=>{e.Handled=true;Browse(false);}));
        win.CommandBindings.Add(new CommandBinding(NavigationCommands.BrowseForward,(s,e)=>{e.Handled=true;Browse(true);}));
    }
}
}
