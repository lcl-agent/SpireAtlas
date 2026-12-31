using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;

namespace Spire {
public partial class Manager {
    // Group headers live outside the selectable collection, including when every
    // group is folded. Only visible LibraryRows participate in range selection.
    sealed class LibraryGroup {
        public Button Header {get;set;}
        internal string Key;
        internal List<Mod> Members;
    }
    readonly List<LibraryGroup> libraryGroups=new List<LibraryGroup>();
    readonly HashSet<string> foldedGroups=new HashSet<string>();
    readonly HashSet<string> filteredFolds=new HashSet<string>();
    bool Narrowed {get{return !string.IsNullOrWhiteSpace(query.Text)||filter!="全部状态";}}
    HashSet<string> Folds {get{return Narrowed?filteredFolds:foldedGroups;}}
    List<Mod> matched;

    void BuildLibraryRows(int anchor,HashSet<string> selected){
        matched=Results().ToList();
        rows.ItemsSource=null;rows.Items.Clear();libraryGroups.Clear();
        List<string> children;
        string parent=section.StartsWith("c:")?section.Substring(2):"";
        if(section=="dirty"){
            foreach(var group in PendingGroups(matched))
                AddLibraryGroup(group.Key.ToString(),PendingTitle(group.Key),group.ToList(),PendingTone(group.Key));
        }else if(parent!=""&&p.categories.TryGetValue(parent,out children)&&children.Count>0){
            var byCategory=matched.ToLookup(m=>m.Category);
            var keys=new HashSet<string>();
            foreach(var child in children){
                string key=parent+"/"+child;
                if(!keys.Add(key))continue;
                var members=byCategory[key].ToList();
                if(members.Count>0||!Narrowed)AddLibraryGroup(key,child,members);
            }
            var direct=matched.Where(m=>!keys.Contains(m.Category)).ToList();
            if(direct.Count>0)AddLibraryGroup(parent,"直属模组",direct);
        }
        if(libraryGroups.Count==0){
            shown=matched;
            foreach(var mod in shown)rows.Items.Add(new LibraryRow(this,mod));
        }else{
            var items=new List<LibraryRow>();
            var description=new PropertyGroupDescription("Group");
            foreach(var group in libraryGroups){
                description.GroupNames.Add(group);
                if(!Folds.Contains(group.Key))
                    foreach(var mod in group.Members)items.Add(new LibraryRow(this,mod){Group=group});
            }
            var view=new ListCollectionView(items);
            view.GroupDescriptions.Add(description);
            rows.ItemsSource=view;
            shown=items.Select(item=>(Mod)item.Tag).ToList();
        }
        // Virtualized containers have no visual parent yet. Select via the list
        // so range selections survive a rebuild even outside the viewport.
        if(selected.Count>0)foreach(ListBoxItem row in rows.Items)
            if(selected.Contains(RowKey((Mod)row.Tag)))rows.SelectedItems.Add(row);
        if(rows.SelectedIndex<0&&shown.Count>0)rows.SelectedIndex=Math.Max(0,Math.Min(anchor,shown.Count-1));
    }

    void AddLibraryGroup(string key,string title,List<Mod> members,string tone=Light){
        bool open=!Folds.Contains(key);
        var line=new DockPanel();
        var mark=Icon(open?"\uE70D":"\uE76C",members.Count==0?Muted:Gold,12);
        mark.Width=23;DockIn(line,mark,Dock.Left);
        int pending=members.Count(x=>x.NeedsApply);
        string count=members.Count==0?"暂无模组":members.Count+" 个模组";
        if(section!="dirty"&&members.Count>0){
            count+="    ·    "+(pending>0?"应用后启用 ":"已启用 ")+members.Count(x=>x.On);
            if(pending>0)DockIn(line,Label(pending+" 项待应用",Gold,12,true),Dock.Right,10);
        }
        DockIn(line,Label(count,Muted,12),Dock.Right);
        line.Children.Add(Label(title,tone,14,true));
        var header=ButtonOf(line,()=>ToggleLibraryGroup(key));
        header.ToolTip=members.Count==0?title+" · 暂无模组":(open?"收起":"展开")+"「"+title+"」";
        System.Windows.Automation.AutomationProperties.SetName(header,header.ToolTip+"  "+count+
            (pending>0&&section!="dirty"?"  "+pending+" 项待应用":""));
        header.Background=Ink("#222B37");header.Padding=new Thickness(13,8,16,8);
        header.HorizontalContentAlignment=HorizontalAlignment.Stretch;
        header.Margin=new Thickness(0,libraryGroups.Count==0?0:10,0,4);
        header.IsEnabled=members.Count>0;
        libraryGroups.Add(new LibraryGroup{Key=key,Members=members,Header=header});
    }
    void ToggleLibraryGroup(string key){
        var group=libraryGroups.First(g=>g.Key==key);
        bool focused=group.Header.IsKeyboardFocused;
        bool closing=!Folds.Remove(key);
        if(closing)Folds.Add(key);
        bool hideSelection=closing&&rows.SelectedItems.Count>0&&rows.SelectedItems.Cast<LibraryRow>().All(r=>r.Group==group);
        hiddenSelection=null;
        Draw();
        if(hideSelection)rows.UnselectAll();
        if(focused){
            var current=libraryGroups.FirstOrDefault(g=>g.Key==key);
            if(current!=null){win.UpdateLayout();current.Header.Focus();}
        }
    }
}
}
