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
    static readonly string[] Words={"Ironclad|Iron_?Clad","Silent","Defect","Regent","Necrobinder|Osty","Fool"};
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
    string HeroOf(Mod m) {
        if(p.Heroes.ContainsKey(m.Id))return p.Heroes[m.Id];
        for(int i=0;i<Heroes.Length;i++)if(m.Category.EndsWith("/"+Heroes[i]))return Heroes[i];
        for(int i=0;i<Heroes.Length;i++)
            if(Regex.IsMatch(m.Id,Words[i],RegexOptions.IgnoreCase)||m.Name.Contains(Heroes[i]))return Heroes[i];
        return "";
    }
    void AssignHero(IEnumerable<Mod> mods) {
        var s=Pick("设置角色",Heroes.Concat(new[]{"通用模组","自动识别"}),"设置会覆盖自动识别结果，不改变分组。");
        if(s==null)return;
        foreach(var m in mods)if(s=="自动识别")p.Heroes.Remove(m.Id);else p.Heroes[m.Id]=s=="通用模组"?"":s;
        Edited();
    }
    // Only explicitly categorized appearance mods compete for a slot.
    // Additional members of a named bundle travel together after a preview.
    bool IsBody(Mod m) {
        if(p.Body.ContainsKey(m.Id))return p.Body[m.Id];
        return m.Category=="角色外观"||m.Category.StartsWith("角色外观/");
    }
    bool HasActiveBody(List<Mod> group){return group.Any(m=>m.On&&IsBody(m));}
    void SetBody(Mod m){
        var s=Pick("搭配规则",new[]{"外观主体","跟随套装或独立切换","根据自定义分组判断"},"外观主体决定可选搭配。切换时，同一套装中的所有组件一起变动。未入套装的非主体保持独立。");
        if(s==null)return;
        if(s=="根据自定义分组判断")p.Body.Remove(m.Id);else p.Body[m.Id]=s=="外观主体";
        Edited();
    }
    List<List<Mod>> Outfits(string hero) {
        return All.Where(x=>HeroOf(x)==hero && IsBody(x))
            .GroupBy(x=>x.Bundle==""?"m:"+x.File:"b:"+x.Bundle)
            .Select(g=>g.First().Bundle==""?g.ToList():All.Where(m=>m.Bundle==g.First().Bundle).ToList()).ToList();
    }
    string OutfitName(List<Mod> set){
        var m=set.First();return m.Bundle!=""?m.Bundle:m.Name;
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
        var prompt=Wrap("选择角色搭配外观、卡面和特效。所有改动都可以先预览。",Muted);
        prompt.Margin=new Thickness(0,0,0,14);top.Children.Add(prompt);
        for(int i=0;i<Heroes.Length;i++){
            var hero=Heroes[i];var color=Colors[i];
            var outfits=Outfits(hero);
            var on=outfits.Where(g=>g.Any(m=>m.On)).ToList();
            var related=All.Where(m=>HeroOf(m)==hero||outfits.Any(g=>g.Contains(m))).ToList();
            var row=new DockPanel{Height=92};
            DockIn(row,Seal(i),Dock.Left,14);
            var side=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(6,0,12,0)};
            var choose=ButtonOf("换搭配",()=>OutfitMenu(hero));
            choose.Foreground=Ink(color);choose.Background=Ink("#18"+color.Substring(1));choose.Padding=new Thickness(13,6,13,6);
            side.Children.Add(choose);
            var more=ButtonOf("相关模组  "+related.Count,()=>Navigate("h:"+hero));more.FontSize=12;more.Foreground=Ink(Muted);more.Padding=new Thickness(6,6,6,2);side.Children.Add(more);
            if(on.Count==1&&Cover(on[0])!=null)side.Background=Ink("#D5191E26");
            DockIn(row,side,Dock.Right);
            var body=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
            var namebar=new DockPanel();
            DockIn(namebar,Label(hero,color,16,true),Dock.Left);
            DockIn(namebar,Label(related.Any(m=>m.NeedsApply)?"待应用":outfits.Count+" 套可选",related.Any(m=>m.NeedsApply)?Gold:Muted,12),Dock.Left,12);
            body.Children.Add(namebar);
            int bodies=on.Count(HasActiveBody);
            string current=on.Count==0?"原版外观":string.Join("  +  ",on.Select(OutfitName));
            if(bodies>1)current="多套已开  ·  "+current;
            else if(on.Count>1)current=(bodies==0?"仅组件  ·  ":"混搭  ·  ")+current;
            else if(on.Count==1&&on[0].Any(m=>!m.On))current+="  ·  部分启用";
            if(on.Count==1&&!on[0].Any(m=>IsBody(m)&&m.On))current="仅组件  ·  "+OutfitName(on[0]);
            var now=Label(current,bodies>1?Warn:Light,14);now.Margin=new Thickness(0,7,0,0);now.ToolTip=current;body.Children.Add(now);
            DockIn(row,body,Dock.Left);
            var bg=new LinearGradientBrush((Color)ColorConverter.ConvertFromString("#28"+color.Substring(1)),(Color)ColorConverter.ConvertFromString("#051E222B"),0);
            var card=new Border{Background=Ink("#1B2029"),CornerRadius=new CornerRadius(10),Margin=new Thickness(0,0,6,10),
                Child=new Border{Background=bg,CornerRadius=new CornerRadius(10),Child=WithCover(row,on.Count==1?Cover(on[0]):null)}};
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
        if(UpdateCount>0)ActionButton(box,"核对工坊更新  ·  "+UpdateCount+" 项",()=>Navigate("updates"));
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
        ActionButton(box,"如何配置搭配",()=>Info("如何配置搭配","在模组库设置角色，将搭配规则设为「外观主体」。默认把「自定义」中的「角色外观」分组及其子分组视为主体。把需要一起切换的卡面、图标和文本加入同名套装。\n\n每套只需一个主体。不同套装视为备选外观，独立效果不会跟随切换。角色可自动识别，也可手动纠正。"));
    }
}
}
