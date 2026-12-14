using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Shape=System.Windows.Shapes.Path;
namespace Spire {
public partial class Manager {
    static readonly string[] Heroes={"铁甲战士","静默猎手","故障机器人","储君","骨妹","愚者"};
    static readonly string[] Colors={"#F18E72","#87D6AF","#7CCCF3","#F1C275","#CAAAFA","#F2A8C2"};
    // Original geometric seals, drawn at 48 units.
    static readonly string[] Seals={
        "M24 3 L42 11 39 31 24 45 9 31 6 11Z M12 14 L20 18 24 11 28 18 36 14 33 25 28 27 28 35 24 39 20 35 20 27 15 25Z M17 22 L21 24 M31 22 L27 24",
        "M24 44 Q21 20 38 6 Q38 30 24 36 M24 40 Q10 36 8 15 Q22 20 24 34 M24 42 L35 14 M24 42 L13 22 M14 9 L18 5 22 9 18 13Z",
        "M24 3 L42 13 42 35 24 45 6 35 6 13Z M24 12 L35 18 35 30 24 36 13 30 13 18Z M24 3 L24 12 M42 35 L35 30 M6 35 L13 30 M27 16 L19 25 26 25 22 32 30 22 23 22Z",
        "M5 14 L15 23 24 6 33 23 43 14 37 34 11 34Z M12 39 L36 39 M24 18 L29 24 24 30 19 24Z M5 7 L5 10 M43 7 L43 10",
        "M24 3 Q45 19 35 30 L29 31 28 39 24 44 20 39 19 31 13 30 Q3 19 24 3Z M16 18 L21 23 16 24Z M32 18 L27 23 32 24Z M24 29 L24 36 M8 8 L11 12 M40 8 L37 12",
        "M24 3 L29 18 44 23 29 28 24 43 19 28 4 23 19 18Z M24 15 L27 23 24 31 21 23Z M8 10 L12 14 M36 32 L40 36 M8 36 L12 32 M36 14 L40 10"
    };
    void AssignHero(IEnumerable<Mod> mods) {
        var s=Pick("设置角色",Heroes.Concat(new[]{"通用模组","自动识别"}),"设置会覆盖自动识别结果，不改变分组。");
        if(s!=null)SetHero(mods,s);
    }
    void SetHero(IEnumerable<Mod> mods,string s){
        foreach(var m in mods)if(s=="自动识别")p.Heroes.Remove(m.Id);else p.Heroes[m.Id]=s=="通用模组"?"":s;
        Edited();
    }
    bool HasActiveBody(List<Mod> group){return group.Any(m=>m.On&&IsBody(m));}
    void SetBody(Mod m){
        var s=Pick("搭配规则",new[]{"外观主体","跟随套装或独立切换","自动识别"},Explain(m)+"\n\n外观主体决定可选搭配。跟随套装的组件随主体切换，独立组件可自由混搭。");
        if(s==null)return;
        if(s=="自动识别")p.Body.Remove(m.Id);else p.Body[m.Id]=s=="外观主体";
        Edited();
    }
    List<List<Mod>> Outfits(string hero) {
        return All.Where(x=>HeroOf(x)==hero&&IsBody(x))
            .Select(m=>Linked(m)?All.Where(x=>!IsSkinTool(x)&&x.Bundle==m.Bundle&&(HeroOf(x)==hero||HeroOf(x)=="")).ToList():new List<Mod>{m}).ToList();
    }
    string OutfitName(List<Mod> set){
        var m=set.First(IsBody);return Linked(m)?m.Bundle:m.Name;
    }
    Dictionary<Mod,bool> OutfitPlan(List<List<Mod>> outfits,List<Mod> chosen) {
        var result=new Dictionary<Mod,bool>();
        foreach(var set in outfits)foreach(var m in set)result[m]=chosen!=null&&chosen.Contains(m);
        return result;
    }
    void OutfitMenu(string hero){Navigate("edit:"+hero);}
    static FrameworkElement Seal(int i) {
        var root=new Grid{Width=68,Height=68};
        var brush=Ink(Colors[i]);
        root.Children.Add(new System.Windows.Shapes.Ellipse{Stroke=brush,Opacity=.28,Margin=new Thickness(3)});
        root.Children.Add(new System.Windows.Shapes.Rectangle{Stroke=brush,Opacity=.24,Margin=new Thickness(10),RenderTransformOrigin=new Point(.5,.5),RenderTransform=new RotateTransform(45)});
        var icon=new Shape{Data=Geometry.Parse(Seals[i]),Stroke=brush,StrokeThickness=1.65,StrokeLineJoin=PenLineJoin.Round,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round};
        var canvas=new Canvas{Width=48,Height=48};canvas.Children.Add(icon);root.Children.Add(canvas);return root;
    }
    void Studio(){
        var top=Stack("StudioTop");top.Children.Clear();
        var looks=Stack("Looks");looks.Children.Clear();
        var box=Stack("Details");box.Children.Clear();
        bool candidates=CandidateMode;
        var prompt=Wrap(candidates?"管理已启用的外观候选，在游戏内选择实际皮肤。":"选择角色搭配外观、卡面和特效。所有改动都可以先预览。",Muted);
        prompt.Margin=new Thickness(0,0,0,14);top.Children.Add(prompt);
        for(int i=0;i<Heroes.Length;i++){
            var hero=Heroes[i];var color=Colors[i];
            var outfits=Outfits(hero);
            var on=outfits.Where(g=>g.Any(m=>m.On)).ToList();
            var related=All.Where(m=>HeroOf(m)==hero||outfits.Any(g=>g.Contains(m))).ToList();
            var row=new DockPanel{Height=92};
            DockIn(row,Seal(i),Dock.Left,14);
            var side=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(6,0,12,0)};
            var choose=ButtonOf(candidates?(outfits.Count>0?"管理候选":"查看搭配"):"换搭配",()=>OutfitMenu(hero));
            choose.Foreground=Ink(color);choose.Background=Ink("#18"+color.Substring(1));choose.Padding=new Thickness(13,6,13,6);
            side.Children.Add(choose);
            var more=ButtonOf("相关模组  "+related.Count,()=>Navigate("h:"+hero));more.FontSize=12;more.Foreground=Ink(Muted);more.Padding=new Thickness(6,6,6,2);side.Children.Add(more);
            var picture=!candidates&&on.Count==1&&HasActiveBody(on[0])?Cover(on[0]):null;
            if(picture!=null)side.Background=Ink("#D5191E26");
            DockIn(row,side,Dock.Right);
            var body=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
            var namebar=new DockPanel();
            DockIn(namebar,Label(hero,color,16,true),Dock.Left);
            DockIn(namebar,Label(related.Any(m=>m.NeedsApply)?"待应用":outfits.Count+" 套可选",related.Any(m=>m.NeedsApply)?Gold:Muted,12),Dock.Left,12);
            body.Children.Add(namebar);
            int bodies=on.Count(HasActiveBody);
            string current=on.Count==0?"原版外观":string.Join("  +  ",on.Select(OutfitName));
            bool selector=bodies>1&&on.SelectMany(group=>group).Any(m=>m.SkinHint!="");
            if(bodies>1)current=(selector?"游戏内核对  ·  ":"多套已开  ·  ")+current;
            else if(on.Count>1)current=(bodies==0?"仅组件  ·  ":"混搭  ·  ")+current;
            else if(on.Count==1&&on[0].Any(m=>!m.On))current+="  ·  部分启用";
            if(on.Count==1&&!on[0].Any(m=>IsBody(m)&&m.On))current="仅组件  ·  "+OutfitName(on[0]);
            if(candidates)current=outfits.Count==0?(related.Count==0?"尚未发现角色外观":"仅有独立组件"):
                bodies==0?"尚未启用外观主体":"已启用 "+bodies+" 个主体    ·    游戏内选择";
            var now=Label(current,!candidates&&bodies>1&&!selector?Warn:Light,14);now.Margin=new Thickness(0,7,0,0);now.ToolTip=current;body.Children.Add(now);
            DockIn(row,body,Dock.Left);
            var bg=new LinearGradientBrush((Color)ColorConverter.ConvertFromString("#28"+color.Substring(1)),(Color)ColorConverter.ConvertFromString("#051E222B"),0);
            var card=new Border{Background=Ink("#1B2029"),CornerRadius=new CornerRadius(10),Margin=new Thickness(0,0,6,10),
                Child=new Border{Background=bg,CornerRadius=new CornerRadius(10),Child=WithCover(row,picture)}};
            card.Cursor=System.Windows.Input.Cursors.Hand;
            card.MouseLeftButtonUp+=(s,e)=>{if(!e.Handled){e.Handled=true;OutfitMenu(hero);}};
            looks.Children.Add(card);
        }
        box.Children.Add(Label("本次出发",Gold,17,true));box.Children.Add(Wrap("按当前计划统计，应用后生效。",Muted,12));
        var stats=new System.Windows.Controls.Primitives.UniformGrid{Columns=3,Margin=new Thickness(0,10,0,0)};
        foreach(var key in new[]{"已启用","待应用","需处理"}) {
            int count=key=="已启用"?All.Count(x=>x.On):key=="待应用"?ToApply.Count:All.Count(x=>x.Issues.Count>0);
            var col=new StackPanel();col.Children.Add(Label(count.ToString(),key=="已启用"?Green:count==0?Light:Gold,22,true));col.Children.Add(Wrap(key,Muted,12));
            var b=ButtonOf(col,()=>{if(key=="需处理")Review();else if(key=="待应用")Navigate("dirty");else{Navigate("all");filter="已启用";Draw();}});
            b.Padding=new Thickness(2);stats.Children.Add(b);
        }
        box.Children.Add(stats);Divider(box);
        SkinPanel(box);
        if(UpdateCount>0)ActionButton(box,"核对工坊更新  ·  "+UpdateCount+" 项",()=>Navigate("updates"));
        var unknown=All.Where(m=>IsBody(m)&&HeroOf(m)=="").ToList();
        if(unknown.Count>0)ActionButton(box,"未指定角色的外观  ·  "+unknown.Count+" 项",()=>{
            var choices=unknown.Select((m,i)=>(i+1)+"    "+m.Name).ToList();
            var selection=Pick("选择要指定角色的外观",choices,"只记录角色归属，不会改变开关。");
            if(selection!=null)AssignHero(new[]{unknown[choices.IndexOf(selection)]});
        });
        if(Dirty.Count>0){
            box.Children.Add(Label("改动预览",Light,14,true));
            foreach(var m in Dirty.OrderByDescending(x=>x.On)){
                var line=ButtonOf(Label((m.On==m.Original?"归档   ":m.On?"＋  ":"－  ")+m.Name,m.On==m.Original?Gold:m.On?Green:Warn,12),()=>SetMods(new[]{m},m.Baseline));
                line.ToolTip="点击撤销此项 · "+m.Name;line.HorizontalContentAlignment=HorizontalAlignment.Left;line.Padding=new Thickness(3,6,3,6);box.Children.Add(line);
            }
            if(Report()!="")ActionButton(box,"核对提醒",Review);
        }else{
            box.Children.Add(Label("常用模组",Light,14,true));
            foreach(var item in All.Where(x=>x.Star))Property(box,item.On?"已开":"已关",item.Name,()=>FocusMod(item));
            if(!All.Any(x=>x.Star))box.Children.Add(Wrap("在模组库中点亮星标，即可在这里快速访问。"));
            Divider(box);box.Children.Add(Label("启动检查",Light,14,true));
            box.Children.Add(Wrap(Report()==""?"未发现缺失前置或清单冲突。":"发现需要核对的项目。",Report()==""?Green:Warn));
            ActionButton(box,"查看检查结果",Review);
        }
        Divider(box);
        if(session.Complete){
            box.Children.Add(Label("上次启动",Light,14,true));
            box.Children.Add(Wrap(session.Time+"    ·    已加载 "+session.Total+" 个模组",Muted,12));
            ActionButton(box,"对比上次加载列表",CompareSession);
        }
        ActionButton(box,"保存或载入全局预设",Presets);
        ActionButton(box,"如何配置搭配",()=>Info("如何配置搭配",(CandidateMode?"切换器启用时，点击候选只改变该主体。套装组件可分别设置，原版在游戏内选择。停用切换器后恢复单选。\n\n":"")+"首次打开会自动识别角色和外观主体。点模组详情里的「识别依据」可查看来源或手动纠正。自定义分组不会影响换装。把需要一起切换的卡面、图标和文本加入同名套装。\n\n每套只需一个主体。不同套装视为备选外观，独立效果不会跟随切换。角色可自动识别，也可手动纠正。"));
    }
}
}
