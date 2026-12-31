using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Text.RegularExpressions;

namespace Spire {
public partial class Manager {
    ContextMenu activeMenu;
    static bool MenuKey(KeyEventArgs e){
        var key=e.Key==Key.System?e.SystemKey:e.Key;
        return key==Key.Apps||(key==Key.F10&&Keyboard.Modifiers==ModifierKeys.Shift);
    }
    ControlTemplate Flyout(string key){return (ControlTemplate)win.FindResource("Flyout"+key);}
    ContextMenu MenuShell(){
        return new ContextMenu{Template=Flyout("Menu"),FontFamily=win.FontFamily,FontSize=13,
            Foreground=Ink(Light),Background=Ink("Transparent"),BorderThickness=new Thickness(0),
            UseLayoutRounding=true,SnapsToDevicePixels=true,StaysOpen=false};
    }
    void OpenMenu(ContextMenu menu,FrameworkElement target,PlacementMode where){
        if(installing||closed||menu.Items.Count==0)return;
        if(activeMenu!=null)activeMenu.IsOpen=false;
        menu.PlacementTarget=target;menu.Placement=where;
        menu.Closed+=(s,e)=>{if(activeMenu==menu)activeMenu=null;};
        activeMenu=menu;
        try{menu.IsOpen=true;}catch{activeMenu=null;throw;}
    }
    void Rule(ItemsControl menu){
        menu.Items.Add(new Separator{Template=Flyout("Rule"),IsHitTestVisible=false,Focusable=false});
    }
    MenuItem Command(ItemsControl host,string caption,string glyph,Action invoke,string hint="",string accent=Light,bool current=false){
        var item=new MenuItem{Template=Flyout("Command"),Header=caption,Tag=caption,FocusVisualStyle=null,
            Width=host is ContextMenu?258:228,Cursor=Cursors.Hand};
        var line=new DockPanel();
        var mark=Icon(current?"\uE73E":glyph,current?Gold:accent==Light?"#ACBBCF":accent,14);
        mark.Width=27;DockIn(line,mark,Dock.Left);
        if(hint!=""){
            var sub=Label(hint,Muted,12);sub.MaxWidth=112;sub.Margin=new Thickness(9,0,0,0);
            DockIn(line,sub,Dock.Right);
        }
        line.Children.Add(Label(caption,current?Gold:accent,13,current));
        item.Header=line;
        string full=caption+(hint==""?"":"  "+hint)+(current?"  已选":"");
        AutomationProperties.SetName(item,full);
        if(caption.Length>13||hint.Length>8)item.ToolTip=full;
        if(invoke!=null){
            var source=cat;
            item.Click+=(s,e)=>{
                e.Handled=true;
                if(closed||installing)return;
                if(cat!=source){ShowNotice("列表已刷新，请重新选择模组。","查看列表",()=>Navigate("all"));return;}
                invoke();
            };
        }
        host.Items.Add(item);return item;
    }
    void Title(ContextMenu host,string name,string status,string tone,string star="",bool gold=false,string extra=""){
        var stack=new StackPanel();
        stack.Children.Add(Label(name,Light,14,true));
        var bar=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,6,0,0)};
        bar.Children.Add(Label(status,tone,12));
        if(star!=""){
            var icon=Icon(gold?"\uE735":"\uE734",gold?Gold:Muted,12);
            icon.Margin=new Thickness(14,0,5,0);bar.Children.Add(icon);
            bar.Children.Add(Label(star,gold?Gold:Muted,12));
        }
        stack.Children.Add(bar);
        if(extra!=""){var note=Label(extra,Muted,12);note.Margin=new Thickness(0,4,0,0);stack.Children.Add(note);}
        var h=new MenuItem{Header=stack,Template=Flyout("Title"),IsEnabled=false,Focusable=false,Width=258,ToolTip=name};
        ToolTipService.SetShowOnDisabled(h,true);
        AutomationProperties.SetName(h,string.Join("  ",name,status,star,extra));
        host.Items.Add(h);Rule(host);
    }
    static string Summary(List<Mod> list){
        int on=list.Count(x=>x.On);
        return (list.Any(x=>x.NeedsApply)?"计划启用 ":"已启用 ")+on+" / "+list.Count;
    }
    static string Shared(IEnumerable<string> values,string empty){
        var unique=values.Distinct().Take(2).ToList();
        return unique.Count!=1?"多种":unique[0]==""?empty:unique[0];
    }
    void SetStars(List<Mod> list,bool value){
        var changed=list.Where(x=>x.Star!=value).Select(x=>x.Id).Distinct().ToList();
        if(changed.Count==0)return;
        foreach(string id in changed)if(value)p.stars[id]=true;else p.stars.Remove(id);
        Edited();
    }
    void StarCommands(ContextMenu menu,List<Mod> list){
        int n=list.Count(x=>x.Star);
        if(n==0||n==list.Count){
            bool add=n==0;
            Command(menu,add?"加入收藏":"取消收藏",add?"\uE735":"\uE734",()=>SetStars(list,add),
                list.Count==1?"立即保存":list.Count+" 项");return;
        }
        var branch=Command(menu,"调整收藏","\uE735",null,n+" / "+list.Count);
        Command(branch,"收藏其余 "+(list.Count-n)+" 项","\uE734",()=>SetStars(list,true));
        Command(branch,"取消 "+n+" 项收藏","\uE735",()=>SetStars(list,false));
    }
    void SwitchCommands(ContextMenu menu,List<Mod> list,string group=null){
        if(list.Count==0)return;
        if(list.Any(m=>m.Pair)){
            Command(menu,"核对清单冲突","\uE7BA",()=>FocusMod(list.First(m=>m.Pair)),"暂缓切换",Warn);return;
        }
        bool single=group==null&&list.Count==1;
        int n=list.Count(m=>m.On);
        ItemsControl target=menu;
        if(n>0&&n<list.Count)target=Command(menu,group==null?"批量启停":"整组启停","\uE7E8",null,n+" 开 · "+(list.Count-n)+" 关");
        foreach(bool on in new[]{true,false}){
            var affected=list.Where(x=>x.On!=on).ToList();
            if(affected.Count==0)continue;
            string label=(on?"启用":"停用")+(single?"模组":(group==null?" ":"组内 ")+affected.Count+" 项");
            string hint="应用后生效";
            if(single&&list[0].Dirty){
                label=on?"还原为启用":"还原为停用";hint="撤销此项计划";
            }
            Command(target,label,"\uE7E8",()=>{
                if(group!=null){
                    var hidden=affected.Except(shown).ToList();
                    if(hidden.Count>0&&!Confirm(label+"？","「"+group+"」中有 "+hidden.Count+" 项不在当前列表。\n\n"+
                        string.Join("\n",hidden.Select(m=>m.Name))+"\n\n这只会调整计划，仍需应用。","调整整组"))return;
                }
                SetMods(affected,on);
            },hint,on?Green:Light);
        }
        if(!single&&group==null&&list.Any(m=>m.Dirty)){
            var dirty=list.Where(m=>m.Dirty).ToList();
            Command(menu,"还原所选开关","\uE7A7",()=>RestorePlan(dirty),dirty.Count+" 项");
        }
    }
    void GroupChoices(ItemsControl parent,List<Mod> list,bool bundle){
        string name=bundle?"套装":"分组",prefix=bundle?"b:":"c:";
        if(bundle)Command(parent,"创建外观套装…","\uE790",()=>MakeSet(list));
        Command(parent,bundle?"新建普通套装…":"新建分组…","\uE710",()=>{
            string value;
            if(bundle){
                value=Ask("新建普通套装","","仅关联所选模组，不修改角色和搭配规则。");
                if(!Valid(value,p.bundles.Values))return;
            }else{value=NewCategory("");if(value==null)return;}
            Assign(list,prefix+value);
        });
        var linked=list.Where(m=>(bundle?m.Bundle:m.Category)!="").ToList();
        if(linked.Count>0)Command(parent,"移出"+name,"\uE738",()=>Assign(linked,prefix),list.Count>1?linked.Count+" 项":"");
        var options=(bundle?p.bundles.Values.Where(x=>!string.IsNullOrWhiteSpace(x)).Distinct().OrderBy(x=>x).AsEnumerable():Categories()).ToList();
        if(options.Count>0)Rule(parent);
        foreach(var option in options){
            int count=list.Count(m=>(bundle?m.Bundle:m.Category)==option);
            Command(parent,option.Replace("/"," / "),"",()=>{if(count!=list.Count)Assign(list,prefix+option);},
                count>0&&count<list.Count?count+" 项":"",Light,count==list.Count);
        }
    }
    void PurposeChoices(ItemsControl purpose,List<Mod> list){
        string chosen=Shared(list.Select(m=>p.Get(p.Kinds,m.Id)),"自动识别");
        foreach(var value in new[]{"自动识别"}.Concat(Kinds)){
            Command(purpose,value,"",()=>SetPurpose(list,value),"",Light,value==chosen);
            if(value=="自动识别")Rule(purpose);
        }
    }
    void RoleChoices(ItemsControl role,List<Mod> list){
        var heroes=list.Select(x=>!p.Heroes.ContainsKey(x.Id)?"自动识别":p.Heroes[x.Id]==""?"通用模组":p.Heroes[x.Id]);
        string same=Shared(heroes,"自动识别");
        foreach(var value in new[]{"自动识别","通用模组"}.Concat(Heroes)){
            Command(role,value,"",()=>SetHero(list,value),"",Light,same==value);
            if(value=="通用模组")Rule(role);
        }
    }
    void Classification(ContextMenu menu,List<Mod> list){
        PurposeChoices(Command(menu,"用途","\uE81E",null,Shared(list.Select(Purpose),"待归类")),list);
        RoleChoices(Command(menu,"角色","\uE77B",null,Shared(list.Select(HeroOf),"通用 / 未指定")),list);
        GroupChoices(Command(menu,"分组","\uE8B7",null,Shared(list.Select(m=>m.Category),"未分组").Replace("/"," / ")),list,false);
        if(list.Count>1)GroupChoices(Command(menu,"手动联动","\uE8F1",null,Shared(list.Select(m=>m.Bundle),"未设置")),list,true);
    }
    Button MenuProperty(Panel box,string title,string value,Action<ItemsControl> fill){
        Button button=null;
        button=Property(box,title,value,()=>{
            var menu=MenuShell();fill(menu);
            OpenMenu(menu,button,PlacementMode.Bottom);
        });
        return button;
    }
    static string StatusLabel(Mod m){
        return m.Pair?"清单冲突":m.NeedsApply?PendingLabel(PlannedAction(m)):m.On?"已启用":"已停用";
    }
    static string StatusTone(Mod m){return m.Pair?Warn:m.NeedsApply?PendingTone(PlannedAction(m)):m.On?Green:Muted;}
    ContextMenu ModMenu(List<Mod> selection){
        var list=selection.ToList();
        var menu=MenuShell();if(list.Count==0)return menu;
        int n=list.Count(x=>x.Star);
        bool one=list.Count==1;var m=list[0];
        string info=one&&m.NeedsApply?"磁盘"+(m.Original?"已启用":"已停用")+(m.Previous!=null?" · 工坊更新待整理":" · 尚未应用"):"";
        var ids=new HashSet<string>(list.Select(x=>x.Id));
        if(All.Except(list).Any(x=>ids.Contains(x.Id)))info+=(info==""?"":"\n")+"同 ID 副本共享收藏和分类";
        Title(menu,one?m.Name:"已选择 "+list.Count+" 个模组",one?StatusLabel(m):Summary(list),
            one?StatusTone(m):Muted,
            one?(m.Star?"已收藏":"未收藏"):"已收藏 "+n+" / "+list.Count,n>0,info);
        SwitchCommands(menu,list);StarCommands(menu,list);
        if(one)Command(menu,m.Note==""?"添加备注…":"编辑备注…","\uE70F",()=>Note(m));
        Rule(menu);Classification(menu,list);
        if(one){
            Rule(menu);
            var where=Command(menu,"文件与来源","\uE838",null,m.Source);
            Command(where,"打开所在文件夹","\uE8B7",()=>Open(Path.GetDirectoryName(m.File)));
            if(Regex.IsMatch(m.Workshop,@"^[0-9]+$")){
                if(All.Count(x=>x.Workshop==m.Workshop)>1)Command(where,"同一工坊项目","\uE8FD",()=>OpenItem(m));
                Command(where,"查看工坊页面","\uE8A7",()=>Open("https://steamcommunity.com/sharedfiles/filedetails/?id="+m.Workshop));
            }
        }
        return menu;
    }
    ContextMenu GroupMenu(string key){
        var menu=MenuShell();
        bool bundle=key.StartsWith("b:");string name=key.Substring(2);
        var list=All.Where(m=>Match(m,key)).ToList();
        int other=list.Except(shown).Count();
        Title(menu,name,list.Count==0?"暂无模组":Summary(list),Muted,"",false,
            (bundle?"整个套装":name.Contains("/")?"当前子分组":"整个分组，含子分组")+(other==0?"":" · 列表外 "+other+" 项"));
        if(InOrder){
            Command(menu,"在模组库中管理","\uE80A",()=>Navigate(key));
            return menu;
        }
        SwitchCommands(menu,list,name);
        if(list.Count!=0)Rule(menu);
        Command(menu,"重命名…","\uE70F",()=>EditGroup(key,"重命名"));
        if(!bundle&&!name.Contains("/"))Command(menu,"新建子分组…","\uE710",()=>EditGroup(key,"新建子分组"));
        Rule(menu);
        string remove=bundle?"解散套装":"删除分组";
        Command(menu,remove+"…","\uE74D",()=>EditGroup(key,remove),"保留模组",Warn);
        return menu;
    }
    void TargetRow(ListBoxItem row){
        if(!row.IsSelected){rows.UnselectAll();row.IsSelected=true;}
    }
    Button MenuButton(string label,Func<ContextMenu> build){
        Button button=null;
        button=ButtonOf(label,()=>OpenMenu(build(),button,PlacementMode.Bottom),null);
        return button;
    }
    void Batch(){OpenMenu(ModMenu(Selected),Btn("Batch"),PlacementMode.Bottom);}
    void Options(bool sorting){
        var menu=MenuShell();
        foreach(string choice in sorting?new[]{"默认","名称","用途","分组","启用优先","来源"}:new[]{"全部状态","已启用","已停用","创意工坊","本地"}){
            Command(menu,choice,"",()=>{
                if(sorting){p.Sort=choice;Save();}else {filter=choice;filteredFolds.Clear();}
                Draw();ScrollTop(rows);
            },choice=="默认"?"收藏优先":"",Light,choice==(sorting?p.Sort:filter));
        }
        OpenMenu(menu,Btn(sorting?"Sort":"Filter"),PlacementMode.Bottom);
    }
}
}
