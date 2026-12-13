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
    readonly Dictionary<Mod,string> purposes=new Dictionary<Mod,string>();
    string Purpose(Mod m){return purposes[m];}
    static bool Has(string input,string pattern){return Regex.IsMatch(input,pattern,RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);}
    string Classify(Mod m){
        string forced=p.Get(p.Kinds,m.Id);
        if(Kinds.Contains(forced))return forced;
        var label=m.Id+" "+m.Name;
        if(Has(label,@"(Lib|Library|Framework|LibCompatibilityHelper)\b|前置库|框架|核心库"))return "前置库";
        if(Has(label,@"compatfix|fix\b|perf(opt|compat)|优化|修复|补丁|performance"))return "性能与修复";
        if(Has(label,@"locali[sz]ation|translation|汉化|翻译|文本|简体中文|text\b"))return "文本与翻译";
        if(Has(label,@"icons?\b|cursor|图标|鼠标|光标|界面|\bui\b"))return "界面与图标";
        if(Has(label,@"新角色|新卡牌|新增卡牌|新遗物|扩展包|(?:new|add|more)[ _-]?cards|newcharacter|newrelics"))return "玩法内容";
        if(Has(label,@"portraits?|card[ _-]?(art|skin|back)|卡面|卡背|插画")||
           ((m.Bundle!=""||m.Category.StartsWith("卡面"))&&Has(label,@"cards\b")))return "卡牌插画";
        if(Has(label,@"anim(ation|mod|s\b)|\wfx\b|特效|动画|动效")||m.Category=="特效动画")return "特效与动画";
        if(IsBody(m)||Has(label,@"skin|costume|皮肤|外观|立绘|换装"))return "角色外观";
        if(Has(label,@"quick|advisor|helper|assist|工具|助手|辅助|快捷")||m.Category=="工具")return "便捷工具";
        if(Has(m.Description,@"modding (utility|library|framework)|模组前置"))return "前置库";
        return "待归类";
    }
    HashSet<Mod> assigned;
    void Reclassify(){
        assigned=new HashSet<Mod>(Heroes.SelectMany(h=>ForHero(h)));
        purposes.Clear();foreach(var m in All)purposes[m]=Classify(m);
    }
    void SetPurpose(IEnumerable<Mod> list,string choice){
        foreach(var x in list){
            if(choice=="自动识别")p.Kinds.Remove(x.Id);
            else p.Kinds[x.Id]=choice;
        }
        Edited();
    }
    void ChoosePurpose(List<Mod> list){
        string chosen=Pick("设置用途",new[]{"自动识别"}.Concat(Kinds),"按名称、清单 ID 和已有分组推断。手动设置优先，不改变套装和启停状态。");
        if(chosen!=null)SetPurpose(list,chosen);
    }
    bool Faceted(string key){return key.StartsWith("t:")||key.StartsWith("c:")||key.StartsWith("h:")||key=="shared"||key=="none";}
    void SwitchFacet(string mode){
        if(p.Facet==mode)return;
        Navigate(Faceted(section)?"all":section,mode);
    }
    void FacetMenu(){
        var tabs=new UniformGrid{Columns=3};
        foreach(var name in new[]{"用途","角色","自定义"}){
            var on=p.Facet==name;
            var b=ButtonOf(Label(name,on?Gold:Muted,12,on),()=>SwitchFacet(name),on?"NavCurrent":"NavEntry");
            b.Height=29;b.Padding=new Thickness(1);
            b.ToolTip=name=="用途"?"自动按功能分类，支持手动调整":name=="角色"?"同一角色的外观、卡面、文本和特效":"原有分组及子分组";
            tabs.Children.Add(b);
        }
        Stack("Nav").Children.Add(new Border{Background=Ink("#11161C"),Child=tabs,CornerRadius=new CornerRadius(8),Padding=new Thickness(3),Margin=new Thickness(0,12,0,7)});
        if(p.Facet=="用途"){
            for(int i=0;i<Kinds.Length;i++){
                string kind=Kinds[i];if(All.Any(m=>Purpose(m)==kind)||section=="t:"+kind)NavItem(kind,"t:"+kind,Symbols[i]);
            }
            if(All.Count==0)NavItem("待归类","t:待归类",Symbols.Last());
        }else if(p.Facet=="角色"){
            foreach(string hero in Heroes)NavItem(hero,"h:"+hero,"\uE77B");
            NavItem("通用与未指定","shared","\uE716");
        }else{
            Heading("我的分组",()=>NewCategory(""));
            foreach(var pair in p.categories) {
                NavItem(pair.Key,"c:"+pair.Key,"\uE8B7",false,pair.Value.Count>0);
                if(!p.Closed.Contains(pair.Key))foreach(var sub in pair.Value)NavItem(sub,"c:"+pair.Key+"/"+sub,"\uE915",true);
            }
            NavItem("未分组","none","\uE8B7");
        }
    }
}
}
