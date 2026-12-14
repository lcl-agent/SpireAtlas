using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace Spire {
public partial class Manager {
    void OpenItem(Mod member){
        Navigate("w:"+member.Workshop);
        int index=shown.IndexOf(member);
        if(index>=0){rows.SelectedIndex=index;rows.ScrollIntoView(rows.SelectedItem);}
    }
    void ItemSummary(Panel box){
        string id=section.Substring(2);
        var members=All.Where(m=>m.Workshop==id).ToList();
        int count=members.Count,enabled=members.Count(m=>m.On);
        var top=new DockPanel();
        DockIn(top,Label(enabled+" / "+count,Green,14,true),Dock.Right);
        top.Children.Add(Label(members.Any(m=>m.NeedsApply)?"项目计划启用":"项目内启用",Light,14,true));
        box.Children.Add(top);
        var bar=new Grid{Height=4,Margin=new Thickness(0,10,0,8)};
        bar.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(enabled,GridUnitType.Star)});
        bar.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(count-enabled,GridUnitType.Star)});
        var fill=new Border{Background=Ink(Green),CornerRadius=new CornerRadius(2)};
        bar.Background=Ink("#373F4D");bar.Children.Add(fill);
        box.Children.Add(bar);
        var info=Label("工坊编号  "+id,Muted,12);info.ToolTip=id;box.Children.Add(info);
        if(shown.Count<count){
            box.Children.Add(Wrap("当前只显示部分模组。清除筛选后可整组切换。",Muted,12));
            ActionButton(box,"显示项目全部 "+count+" 项",()=>Navigate(section));
        }else if(members.Any(m=>m.Pair)){
            box.Children.Add(Wrap("请先核对并存的清单，再整组切换。",Warn,12));
        }else{
            var pair=new UniformGrid{Columns=2,Margin=new Thickness(0,12,0,0)};
            foreach(bool state in new[]{true,false}){
                var act=ButtonOf(state?"全部启用":"全部停用",()=>SetMods(members,state),null);
                act.FontSize=12;act.Padding=new Thickness(3,7,3,7);
                act.Margin=new Thickness(state?0:3,0,state?3:0,0);
                act.IsEnabled=members.Any(m=>m.On!=state);
                act.ToolTip="仅调整此工坊项目的 "+count+" 项开关，应用后生效";
                pair.Children.Add(act);
            }
            box.Children.Add(pair);
            var legacy=members.Where(m=>m.FileOff&&m.Account!=null&&!m.On).ToList();
            if(legacy.Count>0&&!ToApply.Any()&&cat.Errors.Count==0&&!readOnly){
                ActionButton(box,"保留原文件并继续停用  ·  "+legacy.Count,()=>{
                    if(!Rescan(true)||ToApply.Any()||cat.Errors.Count>0)return;
                    if(!Confirm("改用游戏内开关",string.Join("\n",legacy.Select(m=>m.Name))+
                        "\n\n先在游戏设置中停用以上组件，再恢复工坊要求的原文件名，避免 Steam 反复补回。可撤回。","保持停用"))return;
                    if(!Rescan(true)||ToApply.Any()||cat.Errors.Count>0)return;
                    tx.Commit(legacy.Select(Change.Preserve).ToList());
                    foreach(var m in legacy)p.Applied[m.Key]=false;
                    Reload();Save();Navigate("w:"+id);
                    Draw("已保留工坊原文件  ·  "+legacy.Count+" 项继续停用");
                });
            }else if(members.Any(m=>m.Native)){
                box.Children.Add(Wrap("游戏开关控制的组件停用时保留工坊原文件。",Muted,12));
            }
        }
        Divider(box);
    }
}
}
