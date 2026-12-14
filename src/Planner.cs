using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
namespace Spire {
public class SavedLook {
    public string Hero,Name;
    public Dictionary<string,bool> Switches=new Dictionary<string,bool>();
}
public partial class Manager {
    readonly SwitchPlan switches=new SwitchPlan();
    bool Editing {get{return section.StartsWith("edit:");}}
    void UpdatePlan(){
        InspectPlan(m=>m.On).Publish();
        Btn("UndoPlan").IsEnabled=switches.CanUndo;
        Btn("RedoPlan").IsEnabled=switches.CanRedo;
    }
    bool EditPlan(IEnumerable<KeyValuePair<Mod,bool>> changes){
        if(!switches.Edit(changes))return false;
        UpdatePlan();return true;
    }
    void RestorePlan(IEnumerable<Mod> mods){
        if(EditPlan(mods.Where(m=>m.Dirty).ToDictionary(m=>m,m=>m.Baseline)))Draw();
    }
    void StepPlan(int delta){
        if(switches.Step(delta)){UpdatePlan();Draw();}
    }
    List<SavedLook> looks=new List<SavedLook>();
    string LooksFile{get{return Path.Combine(home,"outfits.json");}}
    string lookError;
    void LoadLooks(){
        if(!File.Exists(LooksFile))return;
        try {
            var loaded=Data.Json().Deserialize<List<SavedLook>>(File.ReadAllText(LooksFile));
            if(loaded==null||loaded.Any(x=>x==null||x.Hero==null||x.Name==null||x.Switches==null))throw new InvalidDataException("方案数据不完整");
            looks=loaded;
        }catch(Exception e){lookError=e.Message;}
    }
    void UpdateLook(SavedLook look,bool remove){
        var copy=looks.Where(x=>x.Hero!=look.Hero||!Data.Same(x.Name,look.Name)).ToList();
        if(!remove)copy.Add(look);
        Data.Write(LooksFile,copy);looks=copy;Draw(remove?"已移除方案":"已保存方案 · "+look.Name);
    }
    List<Mod> ForHero(string hero){
        var linked=Outfits(hero).SelectMany(g=>g);
        return linked.Concat(All.Where(x=>HeroOf(x)==hero)).Where(m=>!IsSkinTool(m)).Distinct().ToList();
    }
    void MakeSet(List<Mod> members){
        if(members.Any(x=>All.Count(y=>Data.Same(y.Id,x.Id))!=1)){
            Info("需要先核对重复 ID","请在模组库中检查同名清单。");return;
        }
        var hero=Pick("归属角色",Heroes,"仅整理所选模组，不更改开关或原有分类。");
        if(hero==null)return;
        var names=members.Select((x,i)=>(i+1)+"    "+x.Name+"   ·   "+x.Id).ToList();
        var choice=members.Count==1?names[0]:Pick("选择外观主体",names,"其他项目会作为套装组件，可以逐一开关。");
        if(choice==null)return;
        var body=members[names.IndexOf(choice)];
        var existing=members.Select(m=>m.Bundle).Where(s=>s!="").Distinct().ToList();
        var title=Ask("创建外观套装",body.Name.Split('·')[0].Trim(),hero+"   ·   "+members.Count+" 件"+(existing.Count>0?"\n所选组件将离开原套装  "+string.Join("、",existing):""));
        if(!Valid(title,p.bundles.Values))return;
        foreach(var item in members){
            p.Heroes[item.Id]=hero;p.Body[item.Id]=item==body;p.bundles[item.Id]=title;
        }
        Edited();OutfitMenu(hero);
    }
    void SaveLook(string hero) {
        if(lookError!=null){Info("方案文件无法读取",lookError);return;}
        var members=ForHero(hero);
        if(members.Count==0||members.GroupBy(x=>x.Id,StringComparer.OrdinalIgnoreCase).Any(g=>g.Count()>1)){
            Info("无法保存","请检查是否有重复 ID 或尚未指定角色。");return;
        }
        string name=Ask("保存"+hero+"搭配","","仅记录这个角色当前关联的 "+members.Count+" 项开关。全局预设不会改变。");
        if(!Valid(name,new string[0]))return;
        if(looks.Any(x=>x.Hero==hero&&Data.Same(x.Name,name))&&!Confirm("替换同名搭配？",name,"替换"))return;
        UpdateLook(new SavedLook{Hero=hero,Name=name,Switches=members.ToDictionary(x=>x.Id,x=>x.On)},false);
    }
    Dictionary<Mod,bool> LookPlan(SavedLook look){
        var members=ForHero(look.Hero);
        var plan=new Dictionary<Mod,bool>();
        foreach(var pair in look.Switches){
            var matches=members.Where(m=>Data.Same(m.Id,pair.Key)).ToList();
            if(matches.Count==1&&!matches[0].Pair)plan[matches[0]]=pair.Value;
        }
        return plan;
    }
    void UseLook(SavedLook look){
        var plan=LookPlan(look);
        var skipped=look.Switches.Keys.Except(plan.Keys.Select(x=>x.Id),StringComparer.OrdinalIgnoreCase);
        var changes=plan.Where(k=>k.Key.On!=k.Value).Select(k=>(k.Value?"＋  ":"－  ")+k.Key.Name).ToList();
        var summary=changes.Count==0?"已匹配的项目无需调整。":string.Join("\n",changes);
        if(skipped.Any())summary+="\n\n已跳过缺失、重复或不再关联的项目\n"+string.Join("\n",skipped);
        if(changes.Count==0){Info(look.Name,summary);return;}
        if(!Confirm(look.Hero+"  /  "+look.Name,summary+SkinPlanNote(plan)+"\n\n新安装和未记录的项目保持原样。","载入搭配"))return;
        EditPlan(plan);
        if(section=="presets")OutfitMenu(look.Hero);else Draw();
    }
    void SelectLook(string hero,List<Mod> selected){
        if(CandidateMode){
            if(selected!=null)ChangeCandidate(selected);
            return;
        }
        EditPlan(OutfitPlan(Outfits(hero),selected));
        Draw();
    }
    Button Component(Mod m,bool inSet=false) {
        var dock=new DockPanel();
        var check=new Border{Width=19,Height=19,CornerRadius=new CornerRadius(5),BorderBrush=Ink(m.On?Green:"#596577"),BorderThickness=new Thickness(1),Background=Ink(m.On?"#26473F":"Transparent")};
        if(m.On){var t=Icon("\uE73E",Green,11);t.HorizontalAlignment=HorizontalAlignment.Center;check.Child=t;}
        DockIn(dock,check,Dock.Left);
        DockIn(dock,Label(m.Issues.Count>0?"需核对":m.NeedsApply?m.On==m.Original?"待归档":m.On?"待启用":"待停用":m.On?"已启用":"已停用",m.Issues.Count>0?Warn:m.NeedsApply?Gold:m.On?Green:Muted,12),Dock.Right,4);
        if(inSet){
            var kind=Label(IsBody(m)?"外观主体":Purpose(m),IsBody(m)?Gold:Muted,12);
            kind.Width=68;DockIn(dock,kind,Dock.Right,6);
        }
        var label=Label(m.Name,m.On?Light:Muted);DockIn(dock,label,Dock.Left,12);
        var btn=ButtonOf(dock,()=>SetMods(new[]{m},!m.On));
        btn.HorizontalContentAlignment=HorizontalAlignment.Stretch;
        btn.ToolTip=m.Name+"\n"+m.Id+(String.IsNullOrEmpty(m.Note)?"":"\n"+m.Note)+(m.Issues.Count>0?"\n"+string.Join("\n",m.Issues):"");
        btn.Padding=new Thickness(10,9,10,9);return btn;
    }
    void OutfitCard(Panel parent,string hero,string accent,List<Mod> group,bool active){
        bool plain=group==null;
        bool multiple=CandidateMode&&!plain;
        var body=new StackPanel();
        var dock=new DockPanel();
        var dot=new Border{Width=17,Height=17,CornerRadius=new CornerRadius(10),BorderThickness=new Thickness(1.5),BorderBrush=Ink(active?accent:"#637086")};
        if(multiple){
            dot.CornerRadius=new CornerRadius(4);
            if(active)dot.Child=Icon("\uE73E",accent,11);
        }else if(active)dot.Child=new Border{Background=Ink(accent),CornerRadius=new CornerRadius(6),Margin=new Thickness(3)};
        DockIn(dock,dot,Dock.Left);
        var photo=Cover(group);
        if(photo!=null){
            var thumb=ButtonOf(Thumbnail(photo),()=>ViewCover(photo,OutfitName(group)));
            thumb.Padding=new Thickness(0);thumb.ToolTip=covers.ContainsKey(CoverKey(group))?"本地预览 · 点击放大":"模组自带封面 · 点击放大";DockIn(dock,thumb,Dock.Left);
        }
        var title=plain?"原版外观":OutfitName(group);
        var state=plain?"":group.Count==1?group[0].Version:group.Count(x=>x.On)+" / "+group.Count+" 件";
        if(multiple)state=CandidateGroup(group)?(active?"已加入候选":"加入候选"):(active?"主体已开":"主体已关");
        else if(active)state=state==""?"已选择":"已选择    "+state;
        else if(!plain&&group.Any(m=>m.On))state="仅组件    "+state;
        DockIn(dock,Label(state,active?accent:Muted,12),Dock.Right);
        if(!plain){
            var assign=ButtonOf(Icon("\uEB9F",photo==null?Muted:accent,15),()=>ChooseCover(group));
            assign.Padding=new Thickness(8);assign.ToolTip=photo==null?"添加本地预览图":"更换或移除预览图";DockIn(dock,assign,Dock.Right,4);
        }
        var t=Label(title,active?accent:Light,14,true);DockIn(dock,t,Dock.Left,12);
        var b=ButtonOf(dock,()=>SelectLook(hero,group));b.HorizontalContentAlignment=HorizontalAlignment.Stretch;b.ToolTip=multiple?title+" · 只"+(active?"停用":"启用")+"主体，组件单独设置":title;b.Padding=new Thickness(12,plain?13:7,12,plain?13:7);
        body.Children.Add(b);
        if(!plain&&group.Count>1&&(multiple||group.Any(m=>m.On))){
            var inner=new StackPanel{Margin=new Thickness(12,0,8,9)};
            foreach(var item in group.Where(m=>!multiple||!IsBody(m)).OrderByDescending(IsBody).ThenBy(m=>m.Name))inner.Children.Add(Component(item,true));
            body.Children.Add(inner);
        }
        parent.Children.Add(new Border{Background=Ink(active?"#12"+accent.Substring(1):"#1B212B"),BorderBrush=Ink(active?"#94"+accent.Substring(1):"#303744"),
            BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(9),Child=body,Margin=new Thickness(0,0,6,8)});
    }
    void Editor(string hero){
        int i=Array.IndexOf(Heroes,hero);
        var color=Colors[i];var groups=Outfits(hero);
        bool candidates=CandidateMode;
        var top=Stack("StudioTop");var body=Stack("Looks");var box=Stack("Details");
        top.Children.Clear();body.Children.Clear();box.Children.Clear();
        Txt("Title").Text="角色搭配   /   "+hero;
        var toolbar=new DockPanel{Margin=new Thickness(0,0,4,13)};
        DockIn(toolbar,ButtonOf("‹  全部角色",()=>Navigate("studio")),Dock.Left);
        DockIn(toolbar,ButtonOf("保存搭配",()=>SaveLook(hero),null),Dock.Right);
        var strip=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center};
        for(int j=0;j<Heroes.Length;j++){
            var other=Heroes[j];var mini=ButtonOf(new Viewbox{Width=25,Height=25,Child=Seal(j)},()=>OutfitMenu(other));
            mini.Padding=new Thickness(4);mini.Margin=new Thickness(1,0,1,0);mini.ToolTip=other;
            if(j==i)mini.Background=Ink("#2C"+color.Substring(1));strip.Children.Add(mini);
        }
        toolbar.Children.Add(strip);top.Children.Add(toolbar);
        var banner=new DockPanel{Margin=new Thickness(4,11,8,11)};
        DockIn(banner,Seal(i),Dock.Left,10);
        var info=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
        info.Children.Add(Label(hero,color,19,true));
        info.Children.Add(Wrap(candidates?"Skin Changer   ·   已开 "+groups.Count(HasActiveBody)+" / "+groups.Count+" 个主体   ·   可多选":groups.Count+" 套外观可选  ·  独立组件保持当前开关",Light,12));banner.Children.Add(info);
        body.Children.Add(new Border{Background=new LinearGradientBrush((Color)ColorConverter.ConvertFromString("#32"+color.Substring(1)),(Color)ColorConverter.ConvertFromString("#1B212B"),0),
            CornerRadius=new CornerRadius(10),Child=WithCover(banner,candidates?null:Cover(groups.FirstOrDefault(HasActiveBody))),Margin=new Thickness(0,0,6,15)});
        var local=looks.Where(x=>x.Hero==hero).ToList();
        if(local.Count>0){
            var chips=new WrapPanel{Margin=new Thickness(0,0,0,10)};
            foreach(var entry in local){
                var chip=ButtonOf(Label(entry.Name,color,12),()=>UseLook(entry),null);
                chip.MaxWidth=165;chip.ToolTip="载入 · "+entry.Name;
                var pair=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,0,8,5)};
                pair.Children.Add(chip);pair.Children.Add(DeleteButton(()=>DeleteLook(entry),entry.Name));chips.Children.Add(pair);
            }
            body.Children.Add(chips);
        }
        if(lookError!=null)body.Children.Add(Wrap("搭配文件读取失败 · "+lookError,Warn));
        var enabled=groups.Where(HasActiveBody).ToList();
        if(candidates){
            var note=Wrap("点击只切换这套外观的主体，其他候选和组件保持原样。实际皮肤或原版请在游戏内选择。",Muted,12);
            note.Margin=new Thickness(2,0,9,10);body.Children.Add(note);
            if(groups.Any(g=>!CandidateGroup(g)))body.Children.Add(Wrap("带玩法或有清单冲突的模组需单独核对，切换器可能无法接管。",Gold,12));
        }else{
            if(enabled.Count>1)body.Children.Add(Wrap("多套外观同时开启，请选择需要保留的一套。",Warn));
            OutfitCard(body,hero,color,null,enabled.Count==0);
        }
        foreach(var group in groups.OrderBy(g=>OutfitName(g)))OutfitCard(body,hero,color,group,HasActiveBody(group));
        var related=ForHero(hero);var extras=related.Except(groups.SelectMany(g=>g)).ToList();
        if(extras.Count>0){
            var sub=Label("独立组件",Light,14,true);sub.Margin=new Thickness(0,11,0,6);body.Children.Add(sub);
            foreach(var kind in Kinds){
                var members=extras.Where(x=>Purpose(x)==kind).OrderBy(x=>x.Name).ToList();
                if(members.Count==0)continue;
                var label=Label(kind+"   ·   "+members.Count,Muted,12);label.Margin=new Thickness(10,9,0,3);
                body.Children.Add(label);
                foreach(var item in members)body.Children.Add(Component(item));
            }
        }
        if(groups.Count==0)body.Children.Add(Wrap("没有识别到主体？在模组库选择皮肤，核对「角色」并把「搭配」设为外观主体。"));
        ActionButton(body,"在模组库中管理",()=>Navigate(related.Count==0?"all":"h:"+hero));
        var delta=related.Where(m=>m.NeedsApply).OrderByDescending(x=>x.On).ToList();
        box.Children.Add(Label("搭配预览",color,17,true));
        int archives=delta.Count(m=>m.On==m.Original);
        box.Children.Add(Wrap("启用 "+delta.Count(m=>m.On&&!m.Original)+" 项    ·    停用 "+delta.Count(m=>!m.On&&m.Original)+" 项"+(archives==0?"":"    ·    仅归档 "+archives+" 项")));
        if(delta.Count>0){
            foreach(var m in delta) {
                string action=m.On==m.Original?"归档   ":m.On?"＋  ":"－  ";
                var row=ButtonOf(Wrap(action+m.Name,m.On==m.Original?Gold:m.On?Green:Warn,12),()=>{
                    if(m.Dirty)SetMods(new[]{m},m.Baseline);else FocusMod(m);
                });
                row.Padding=new Thickness(2,1,2,1);row.HorizontalContentAlignment=HorizontalAlignment.Left;row.ToolTip=m.Dirty?"还原此项开关":"在模组库查看工坊更新";box.Children.Add(row);
            }
            if(delta.Any(m=>m.Dirty))ActionButton(box,"还原此角色",()=>RestorePlan(related));
        } else box.Children.Add(Wrap("这个角色的计划与磁盘一致。"));
        if(ToApply.Count>delta.Count)ActionButton(box,"另有 "+(ToApply.Count-delta.Count)+" 项改动 · 查看全部",()=>Navigate("dirty"));
        Divider(box);
        box.Children.Add(Label("兼容性提醒",Light,14,true));
        var advice=SkinAdvice();
        if(advice!="")box.Children.Add(Wrap(advice,Gold,12));
        if(candidates)ActionButton(box,"核对加载顺序",ShowOrder);
        ActionButton(box,"检查资源覆盖",ScanResources);
        var bundles=new HashSet<string>(groups.SelectMany(g=>g).Where(IsBody).Select(m=>m.Bundle).Where(x=>x!=""));
        var shared=All.Where(m=>bundles.Contains(m.Bundle)&&HeroOf(m)!=""&&HeroOf(m)!=hero).ToList();
        if(shared.Count>0)box.Children.Add(Wrap("以下项目属于其他角色，不随本次换装切换 · "+string.Join("、",shared.Select(m=>m.Name)),Warn,12));
        var warnings=related.SelectMany(m=>m.Issues.Select(x=>m.Name+" · "+x)).Distinct().ToList();
        foreach(var warning in warnings)box.Children.Add(Wrap(warning,Warn,12));
        if(warnings.Count==0&&shared.Count==0)box.Children.Add(Wrap("当前角色未发现清单问题。",Green,12));
        if(Report()!="")ActionButton(box,"检查全局依赖",Review);
        Divider(box);
        box.Children.Add(Label("搭配与预览",Light,14,true));
        box.Children.Add(Wrap("优先显示你指定的图片，其次使用模组自带封面。点击缩略图放大，图片按钮可更换或隐藏。",Muted,12));
        box.Children.Add(Wrap("保存搭配只记录此角色。底部「应用更改」会写入所有待应用项。",Muted,12));
    }
}
}
