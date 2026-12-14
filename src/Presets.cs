using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;

namespace Spire {
public partial class Manager {
    void Presets(){Navigate("presets");}
    string[] ActiveIds(){return All.Where(m=>m.On).Select(m=>m.Id).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();}
    void WritePresets(Dictionary<string,string[]> next,string message){
        var old=p.presets;p.presets=next;
        try {Save();}catch{p.presets=old;throw;}
        Draw(message);
    }
    void SaveGlobal(){
        var ids=ActiveIds();
        var name=Ask("保存全局预设","","包含所有角色与工具，当前计划启用 "+ids.Length+" 个模组。");
        if(!Valid(name,p.presets.Keys))return;
        var copy=new Dictionary<string,string[]>(p.presets);copy[name]=ids;
        WritePresets(copy,"已保存预设 · "+name);
    }
    void DeleteGlobal(string name){
        if(!Confirm("删除全局预设？","「"+name+"」将从预设列表移除。模组文件和当前开关保持不变。","删除"))return;
        var copy=new Dictionary<string,string[]>(p.presets);copy.Remove(name);
        WritePresets(copy,"已删除预设 · "+name);
    }
    void DeleteLook(SavedLook look){
        if(Confirm("删除角色搭配？",look.Hero+"  /  "+look.Name+"\n仅删除保存的搭配，不更改模组开关。","删除"))UpdateLook(look,true);
    }
    Dictionary<Mod,bool> GlobalPlan(string[] ids){
        var on=new HashSet<string>(ids,StringComparer.OrdinalIgnoreCase);
        return All.GroupBy(m=>m.Id,StringComparer.OrdinalIgnoreCase).Where(g=>g.Count()==1&&!g.First().Pair)
            .ToDictionary(g=>g.First(),g=>on.Contains(g.Key));
    }
    void LoadGlobal(string name){
        var stored=p.presets[name];var plan=GlobalPlan(stored);
        var changes=plan.Where(k=>k.Key.On!=k.Value).OrderByDescending(k=>k.Value).ToList();
        string summary="全局预设会停用未记录的项目。计划改变 "+changes.Count+" 个开关。";
        var missing=stored.Where(id=>!All.Any(m=>Data.Same(m.Id,id))).ToList();
        var skipped=All.Where(m=>!plan.ContainsKey(m)).Select(x=>x.Id).Distinct().ToList();
        if(missing.Count>0)summary+="\n未安装 · "+string.Join("、",missing);
        if(skipped.Count>0)summary+="\n重复或双清单保持原样 · "+string.Join("、",skipped);
        if(changes.Count==0){Info(name,summary);return;}
        summary+="\n\n"+string.Join("\n",changes.Select(x=>(x.Value?"＋  ":"－  ")+x.Key.Name));
        if(!Confirm("载入  ·  "+name,summary+SkinPlanNote(plan),"载入计划"))return;
        EditPlan(changes);
        Navigate(ToApply.Count>0?"dirty":"all");
        Draw("已载入 · "+name+"    "+ToApply.Count+" 项待应用");
    }
    void ManageGlobal(string key){
        switch(Pick(key,new[]{"重命名","用当前组合覆盖"})){
            case "重命名":
                string next=Ask("重命名预设",key);if(!Valid(next,p.presets.Keys.Where(x=>x!=key)))return;
                var copy=new Dictionary<string,string[]>(p.presets);copy[next]=copy[key];copy.Remove(key);
                WritePresets(copy,"预设已改名 · "+next);break;
            case "用当前组合覆盖":
                if(!Confirm("覆盖预设？","用当前 "+ActiveIds().Length+" 个启用项替换「"+key+"」。","覆盖"))return;
                var replaced=new Dictionary<string,string[]>(p.presets);replaced[key]=ActiveIds();
                WritePresets(replaced,"已覆盖 · "+key);break;
        }
    }
    Button DeleteButton(Action remove,string title){
        var b=ButtonOf("删除",remove);
        b.Foreground=Ink("#F1AB9F");b.Padding=new Thickness(9,7,9,7);b.ToolTip="删除 · "+title;
        System.Windows.Automation.AutomationProperties.SetName(b,"删除 "+title);
        return b;
    }
    void PresetLine(Panel panel,string name,string note,Action use,Action remove,Action more=null){
        var dock=new DockPanel();
        DockIn(dock,DeleteButton(remove,name),Dock.Right);
        var load=ButtonOf("载入",use,null);load.Padding=new Thickness(12,6,12,6);DockIn(dock,load,Dock.Right,4);
        if(more!=null){
            var edit=ButtonOf("管理",more);edit.ToolTip="重命名或覆盖";edit.Foreground=Ink(Muted);DockIn(dock,edit,Dock.Right);
        }
        var icon=Icon(more==null?"\uE790":"\uE8F1",more==null?Green:Gold,17);
        DockIn(dock,icon,Dock.Left,8);
        var info=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(5,0,4,0)};
        info.Children.Add(Label(name,Light,14,true));info.ToolTip=name+"\n"+note;
        info.Children.Add(Label(note,Muted,12));dock.Children.Add(info);
        panel.Children.Add(new Border{Background=Ink("#1D232D"),CornerRadius=new CornerRadius(9),Child=dock,Padding=new Thickness(8,12,8,12),Margin=new Thickness(0,0,5,8)});
    }
    void PresetPage(){
        Txt("Title").Text="模组预设";
        var top=Stack("StudioTop");var body=Stack("Looks");var box=Stack("Details");
        top.Children.Clear();body.Children.Clear();box.Children.Clear();
        var head=new DockPanel{Margin=new Thickness(0,0,5,15)};
        DockIn(head,ButtonOf("＋  保存当前组合",SaveGlobal,"Gold"),Dock.Right);
        DockIn(head,Label("全局预设    "+p.presets.Count,Light,15,true),Dock.Left);top.Children.Add(head);
        foreach(var key in p.presets.Keys){
            var ids=p.presets[key];int n=GlobalPlan(ids).Count(x=>x.Key.On!=x.Value);
            int missing=ids.Count(id=>!All.Any(m=>Data.Same(m.Id,id)));
            PresetLine(body,key,ids.Length+" 个启用项   ·   "+n+" 项差异"+(missing==0?"":"   ·   缺少 "+missing+" 项"),()=>LoadGlobal(key),()=>DeleteGlobal(key),()=>ManageGlobal(key));
        }
        if(p.presets.Count==0)body.Children.Add(Wrap("还没有全局预设。点「保存当前组合」记录所有开关。"));
        Divider(body);var title=Label("角色搭配    "+looks.Count,Light,15,true);title.Margin=new Thickness(0,0,0,12);body.Children.Add(title);
        foreach(var entry in looks.OrderBy(x=>x.Hero).ThenBy(x=>x.Name)){
            PresetLine(body,entry.Name,entry.Hero+"   ·   "+entry.Switches.Count(k=>k.Value)+" 个启用项",()=>UseLook(entry),()=>DeleteLook(entry));
        }
        if(looks.Count==0)body.Children.Add(Wrap(lookError??"在角色编辑页点击「保存搭配」，就可以在这里管理。"));
        box.Children.Add(Label("当前组合",Gold,17,true));
        box.Children.Add(Wrap("计划启用 "+All.Count(x=>x.On)+" 个模组，"+ToApply.Count+" 项待应用。"));
        ActionButton(box,"分享与快照",()=>Navigate("share"));
        ActionButton(box,"查看模组库",()=>Navigate("all"));ActionButton(box,"编辑角色搭配",()=>Navigate("studio"));
        Divider(box);box.Children.Add(Label("全局预设",Light,14,true));
        box.Children.Add(Wrap("记录所有模组的启用状态，包含筛选隐藏项。载入前会列出开关变化。"));
        Divider(box);box.Children.Add(Label("角色搭配",Light,14,true));
        box.Children.Add(Wrap("只调整已记录且仍与该角色关联的项目。其他开关保持原样。"));
        Divider(box);box.Children.Add(Wrap("删除只移除保存的方案，不会删除模组或修改当前开关。",Muted,12));
    }
}
}
