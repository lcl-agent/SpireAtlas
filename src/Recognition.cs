using System;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace Spire {
public partial class Manager {
    // Keep the evidence separate from display preferences. A filter correction
    // never changes a switch, and a group rename cannot rewire the outfit editor.
    sealed class Recognition {
        public string Kind,Source,Hero="",HeroSource="未找到唯一角色";
        public bool Ambiguous;
    }
    readonly Dictionary<Mod,Recognition> detected=new Dictionary<Mod,Recognition>();
    readonly HashSet<string> mixedBundles=new HashSet<string>();
    static readonly string[] Aliases={
        @"iron[ _-]?clad|铁甲战士|鐵甲戰士",
        @"silent(?!ly|mode)|静默猎手|靜默獵手|猎宝",
        @"defect(?!ive)|故障机器人|故障機器人|鸡煲",
        @"regent|储君|儲君",
        @"necrobinder|osty|亡灵契约师|亡靈契約師|骨妹",
        @"fool(?!ish)|愚者"
    };
    static bool Has(string input,string pattern){
        return Regex.IsMatch(input,pattern,RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    }
    static string UniqueHero(string text){
        string result="";
        for(int i=0;i<Heroes.Length;i++)if(Has(text,Aliases[i])){
            if(result!="")return null;
            result=Heroes[i];
        }
        return result;
    }
    static string LabelKind(string label){
        if(Has(label,@"compatfix|fix(?:es|mod)?\b|perf(opt|compat)|优化|修复|补丁|performance|\bpatch(?:es|mod)?\b|(?:skin|compat|costume)patch"))return "性能与修复";
        if(Has(label,@"(lib|library|framework|libcompatibilityhelper)\b|前置库|框架|核心库"))return "前置库";
        if(Has(label,@"locali[sz]ation|translation|汉化|翻译|文本|简体中文|text\b"))return "文本与翻译";
        if(Has(label,@"icons?\b|cursor|图标|鼠标|光标|界面|\bui\b"))return "界面与图标";
        if(Has(label,@"新角色|新卡牌|新增卡牌|新遗物|扩展包|(?:new|add|more)[ _-]?cards|newcharacter|newrelics"))return "玩法内容";
        if(Has(label,@"portraits?|card[ _-]?(art|skin|back|illustration)|卡面|卡背|卡图|卡牌插图|插画"))return "卡牌插画";
        if(Has(label,@"anim(ation|mod|s\b)|\wfx\b|\bvfx\b|特效|动画|动效"))return "特效与动画";
        if(Has(label,@"skin[ _-]?(manager|loader|selector|switcher)|皮肤管理|皮肤切换器"))return "便捷工具";
        if(Has(label,@"skin(?!ny|ning)|costume|resprite|皮肤|外观|立绘|换装|角色美化"))return "角色外观";
        if(Has(label,@"quick|advisor|helper|assist|工具|助手|辅助|快捷|复盘"))return "便捷工具";
        return "";
    }
    static string DescriptionKind(string text){
        if(Has(text,@"^compatibility (fix|patch)|^兼容补丁|^修复"))return "性能与修复";
        if(Has(text,@"modding (utility|library|framework)|模组前置"))return "前置库";
        if(Has(text,@"^.{0,50}(?:角色美化|皮肤美化|战斗模型|角色模型|整体换成)|\b(?:battle skin|character skin|reskin|costume|character appearance|selectable [^\r\n.]{0,64}appearances?\b)"))return "角色外观";
        if(Has(text,@"^.{0,48}(?:卡图|卡面|卡牌插图|card portraits?|card art)"))return "卡牌插画";
        if(Has(text,@"^.{0,50}(?:鼠标|光标|图标|cursor|icons?\b)"))return "界面与图标";
        if(Has(text,@"^.{0,55}(?:特效|动画|animations?\b)"))return "特效与动画";
        return "";
    }
    Recognition Detect(Mod m){
        var info=new Recognition();
        string label=m.Id+" "+m.Name,description=(m.Description??"").Trim();
        if(description.Length>480)description=description.Substring(0,480);
        string legacy=p.LegacyHints==null?"":p.Get(p.LegacyHints,m.Id);
        info.Kind=LabelKind(label);info.Source="名称或 ID";
        if(info.Kind==""){
            info.Kind=DescriptionKind(description);info.Source="模组说明";
        }
        if(info.Kind==""){
            info.Source="旧版分组记录";
            if(Has(label,@"cards\b")&&(m.Bundle!=""||legacy.StartsWith("卡面"))){info.Kind="卡牌插画";if(m.Bundle!="")info.Source="套装与名称";}
            else if(legacy=="角色外观"||legacy.StartsWith("角色外观/"))info.Kind="角色外观";
            else if(legacy=="工具")info.Kind="便捷工具";
            else if(legacy=="特效动画")info.Kind="特效与动画";
            else {info.Kind="待归类";info.Source="没有可靠线索";}
        }
        var index=m.Profile;
        if(IsSkinTool(m)){
            info.Kind="便捷工具";info.Source="换肤工具标识";return info;
        }
        bool infer=index!=null&&index.Error==""&&(info.Kind=="待归类"||Visual(info.Kind));
        // A code-driven skin may ship only cards in the pack. Absence of a skeleton proves nothing.
        bool strong=infer&&(!m.HasCode||index.Kind=="角色外观"||index.Kind=="卡牌插画"&&index.Hero!="");
        if(infer&&index.Kind!=""&&(index.Kind==info.Kind||strong&&(info.Kind=="待归类"||info.Source=="旧版分组记录"&&!m.HasCode))){
            info.Kind=index.Kind;info.Source="资源索引";
        }
        string hero=UniqueHero(label);
        if(hero==""){
            hero=Heroes.FirstOrDefault(x=>legacy.EndsWith("/"+x))??"";
            if(hero!="")info.HeroSource="旧版分组记录";
            else if(Visual(info.Kind)){
                hero=UniqueHero(description);
                if(!string.IsNullOrEmpty(hero))info.HeroSource="模组说明";
            }
        }else if(hero!=null)info.HeroSource="名称或 ID";
        if(infer&&Visual(info.Kind)){
            bool body=info.Kind=="角色外观";
            if(!body||index.Kind=="角色外观"){
                if(index.Multiple)hero=null;
                else if(index.Hero!=""){
                    if(hero==""||hero==index.Hero||info.HeroSource=="旧版分组记录"){hero=index.Hero;info.HeroSource="资源索引";}
                    else hero=null;
                }
            }
        }
        info.Hero=hero??"";info.Ambiguous=hero==null;
        if(info.Ambiguous)info.HeroSource="角色线索不唯一";
        return info;
    }
    static bool Visual(string kind){
        return kind=="角色外观"||kind=="卡牌插画"||kind=="特效与动画"||kind=="界面与图标"||kind=="文本与翻译";
    }
    string HeroOf(Mod m){
        return p.Heroes.ContainsKey(m.Id)?p.Heroes[m.Id]:detected[m].Hero;
    }
    string Purpose(Mod m){
        string forced=p.Get(p.Kinds,m.Id);
        return Kinds.Contains(forced)?forced:detected[m].Kind;
    }
    bool IsBody(Mod m){
        if(IsSkinTool(m))return false;
        bool value;
        return p.Body.TryGetValue(m.Id,out value)?value:detected[m].Kind=="角色外观";
    }
    bool Linked(Mod m){return m.Bundle!=""&&!mixedBundles.Contains(m.Bundle);}
    void Recognize(){
        detected.Clear();mixedBundles.Clear();
        foreach(var m in All)detected[m]=Detect(m);
        foreach(var g in All.Where(m=>m.Bundle!=""&&IsBody(m)).GroupBy(m=>m.Bundle))
            if(g.Count()>1)mixedBundles.Add(g.Key);
        // An unambiguous workshop project can suggest a character for an icon etc.
        // It never grants permission to toggle another manifest.
        foreach(var project in All.Where(x=>Has(x.Workshop,@"^[0-9]+$")).GroupBy(m=>m.Workshop)){
            var bodies=project.Where(IsBody).ToList();
            if(bodies.Count!=1)continue;
            string hero=HeroOf(bodies[0]);
            if(hero==""||project.Any(x=>HeroOf(x)!=""&&HeroOf(x)!=hero))continue;
            foreach(var m in project){
                var r=detected[m];
                if(r.Hero!=""||r.Ambiguous||p.Heroes.ContainsKey(m.Id)||!Visual(r.Kind))continue;
                r.Hero=hero;r.HeroSource="同一工坊项目的唯一主体";
            }
        }
    }
    string Explain(Mod m){
        var r=detected[m];
        return "用途    "+Purpose(m)+"  ·  "+(p.Kinds.ContainsKey(m.Id)?"手动指定":r.Source)+
            "\n角色    "+(HeroOf(m)==""?"通用或未指定":HeroOf(m))+"  ·  "+(p.Heroes.ContainsKey(m.Id)?"手动指定":r.HeroSource)+
            "\n搭配    "+RoleLabel(m)+"  ·  "+(p.Body.ContainsKey(m.Id)?"手动指定":r.Source);
    }
    string RoleLabel(Mod m){
        if(IsBody(m))return "外观主体";
        return !CandidateMode&&Linked(m)&&All.Any(b=>b.Bundle==m.Bundle&&IsBody(b)&&(HeroOf(m)==""||HeroOf(b)==HeroOf(m)))?"随外观联动":"独立切换";
    }
    void InspectRecognition(Mod m){
        string msg=Explain(m)+(m.Profile==null?"":"\n\n"+m.Profile.Details())+"\n\n角色和搭配决定换装范围。用途只影响分类，自定义分组只用于整理。\n";
        var choice=Pick("识别依据",new[]{"修改用途","修改角色","修改搭配规则"},msg);
        if(choice=="修改用途")ChoosePurpose(new List<Mod>{m});
        if(choice=="修改角色")AssignHero(new[]{m});
        if(choice=="修改搭配规则")SetBody(m);
    }
}
}
