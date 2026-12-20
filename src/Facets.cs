using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace Spire {
public partial class Manager {
    static readonly string[] Kinds={"角色外观","卡牌插画","特效与动画","界面与图标","文本与翻译","玩法内容","便捷工具","性能与修复","前置库","待归类"};
    static readonly string[] Symbols={"\uE77B","\uE8B9","\uE945","\uE80A","\uE8C1","\uE7FC","\uE90F","\uE9D9","\uE950","\uE8B7"};
    static readonly string[] Palette={"#B4A1F2","#81D5BF",Gold,"#9DAAF6","#E4ABCD","#EFA08D","#92BFF7","#BACE8C","#75C8DA",Muted};
    HashSet<Mod> assigned;
    void Reclassify(){
        Recognize();
        assigned=new HashSet<Mod>(Heroes.SelectMany(h=>ForHero(h)));
    }
    void SetPurpose(IEnumerable<Mod> list,string choice){
        foreach(var x in list){
            if(choice=="自动识别")p.Kinds.Remove(x.Id);
            else p.Kinds[x.Id]=choice;
        }
        Edited();
    }
    void ChoosePurpose(List<Mod> list){
        string chosen=Pick("设置用途",new[]{"自动识别"}.Concat(Kinds),"结合资源索引、名称、清单 ID 和说明推断。手动设置优先，不改变套装和启停状态。");
        if(chosen!=null)SetPurpose(list,chosen);
    }
    bool Faceted(string key){return key.StartsWith("t:")||key.StartsWith("c:")||key.StartsWith("b:")||key=="none";}
    bool showBundles;
    void SwitchFacet(string mode){
        if(p.Facet==mode)return;
        if(IsDashboard||HeroList){
            p.Facet=mode;
            LibraryNavigation();
            return;
        }
        Navigate(Faceted(section)?"all":section,mode);
    }
    void FacetMenu(){
        var tabs=new UniformGrid{Columns=2};
        foreach(var name in new[]{"用途","自定义"}){
            var on=p.Facet==name;
            var b=ButtonOf(Label(name=="用途"?"按用途":"我的分组",on?Light:Muted,12,on),()=>SwitchFacet(name),"NavEntry");
            if(on)b.Background=Ink("#303946");
            b.Tag=name;b.Height=29;b.Padding=new Thickness(1);
            b.ToolTip=name=="用途"?"自动按功能分类，支持手动调整":"自定义分组及子分组";
            tabs.Children.Add(b);
        }
        Stack("Nav").Children.Add(new Border{Background=Ink("#11161C"),Child=tabs,CornerRadius=new CornerRadius(8),Padding=new Thickness(3),Margin=new Thickness(0,12,0,7)});
        if(p.Facet=="用途"){
            for(int i=0;i<Kinds.Length;i++){
                string kind=Kinds[i];if(All.Any(m=>Purpose(m)==kind)||section=="t:"+kind)NavItem(kind,"t:"+kind,Symbols[i]);
            }
        }else{
            Heading("自定义分组",()=>NewCategory(""));
            foreach(var pair in p.categories) {
                NavItem(pair.Key,"c:"+pair.Key,"\uE8B7",false,pair.Value.Count>0);
                if(!p.Closed.Contains(pair.Key))foreach(var sub in pair.Value)NavItem(sub,"c:"+pair.Key+"/"+sub,"\uE915",true);
            }
            NavItem("未分组","none","\uE8B7");
            var sets=p.bundles.Values.Where(x=>!string.IsNullOrWhiteSpace(x)).Distinct().OrderBy(x=>x).ToList();
            if(sets.Count>0){
                var toggle=ButtonOf((showBundles?"▾  ":"▸  ")+"手动套装  ·  "+sets.Count,()=>{
                    showBundles=!showBundles;LibraryNavigation();
                },"NavEntry");
                toggle.Foreground=Ink(Muted);toggle.HorizontalContentAlignment=HorizontalAlignment.Left;
                toggle.ToolTip="管理已有套装。工坊外观会自动列出配件，无需新建套装。";
                Stack("Nav").Children.Add(toggle);
                foreach(var name in sets.Where(x=>showBundles||section=="b:"+x))NavItem(name,"b:"+name,"\uE8F1",true);
            }
        }
    }
}
}
