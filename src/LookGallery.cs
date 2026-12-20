using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Spire {
public partial class Manager {
    sealed class LookPhoto {
        public List<Mod> Group;
        public BitmapImage Image;
        public string Source;
    }
    List<LookPhoto> Photos(IEnumerable<List<Mod>> groups){
        var result=new List<LookPhoto>();
        foreach(var group in groups.OrderByDescending(HasActiveBody).ThenBy(OutfitName)){
            string source;
            var image=Cover(group,out source);
            if(image!=null)result.Add(new LookPhoto{Group=group,Image=image,Source=source});
        }
        return result;
    }
    string LookState(List<Mod> group){
        var body=group.First(IsBody);
        if(body.On!=body.Original)return body.On?"待启用":"待停用";
        if(!body.On)return "未启用";
        return CandidateMode&&CandidateGroup(group)?"已加入候选":"主体已启用";
    }
    Button PhotoButton(string hero,List<LookPhoto> photos,LookPhoto focus){
        var button=ButtonOf(Thumbnail(focus.Image),()=>Gallery(hero,photos,focus).ShowDialog());
        button.Padding=new Thickness(0);
        button.ToolTip=OutfitName(focus.Group)+" · "+LookState(focus.Group)+"\n"+focus.Source+
            (photos.Count>1?" · 点击对比":" · 点击放大");
        return button;
    }
    Window Gallery(string hero,List<LookPhoto> photos,LookPhoto focus){
        var others=photos.Where(x=>x!=focus).ToList();
        bool compare=others.Count>0;
        var viewer=new Window{Owner=win,Title=hero+(compare?" · 外观对比":" · 外观预览"),
            WindowStartupLocation=WindowStartupLocation.CenterOwner,ShowInTaskbar=false,FontFamily=win.FontFamily,
            Background=Ink("#12161C"),Width=Math.Min(win.ActualWidth*.94,1160),Height=Math.Min(win.ActualHeight*.93,890),
            MinWidth=680,MinHeight=410};
        var root=new DockPanel{Margin=new Thickness(16),Background=viewer.Background};
        viewer.Content=root;
        var footer=new DockPanel{Margin=new Thickness(5,12,5,0)};
        DockIn(root,footer,Dock.Bottom);
        DockIn(footer,ButtonOf("关闭",viewer.Close),Dock.Right);
        var count=Label("",Gold);
        int index=0;
        var pair=new UniformGrid{Rows=1,Columns=compare?2:1};
        Func<LookPhoto,FrameworkElement> card=photo=>{
            var group=photo.Group;
            var panel=new DockPanel{Margin=new Thickness(14)};
            var header=new DockPanel{Margin=new Thickness(0,0,0,12)};
            DockIn(header,Label(LookState(group),HasActiveBody(group)?Green:Muted),Dock.Right,6);
            var title=Label(OutfitName(group),Light,16,true);title.ToolTip=title.Text;
            header.Children.Add(title);DockIn(panel,header,Dock.Top);
            var actions=new DockPanel{Margin=new Thickness(0,12,0,0)};
            DockIn(panel,actions,Dock.Bottom);
            var body=group.First(IsBody);
            if(!readOnly&&!body.On&&!group.Any(m=>m.Pair)&&group.Count(IsBody)==1){
                var pick=ButtonOf(CandidateMode?(CandidateGroup(group)?"加入候选":"启用主体"):"选用这套",()=>{
                    viewer.Close();
                    if(All.Contains(body)&&!body.On&&Outfits(hero).Any(g=>g.SequenceEqual(group)))SelectLook(hero,group);
                    else OutfitMenu(hero);
                },"Gold");
                DockIn(actions,pick,Dock.Right);
            }
            var enlarge=ButtonOf("放大",()=>ViewCover(photo.Image,OutfitName(group),viewer));
            DockIn(actions,enlarge,Dock.Right,4);
            actions.Children.Add(Label(photo.Source,Muted,12));
            panel.Children.Add(new Image{Source=photo.Image,Stretch=Stretch.Uniform});
            return new Border{Background=Ink("#1C222C"),CornerRadius=new CornerRadius(10),Margin=new Thickness(4,0,4,0),Child=panel};
        };
        pair.Children.Add(card(focus));
        Action<int> cycle=delta=>{
            if(!compare)return;
            index=(index+delta+others.Count)%others.Count;
            if(pair.Children.Count==2)pair.Children.RemoveAt(1);
            pair.Children.Add(card(others[index]));
            count.Text=(index+1)+" / "+others.Count;
        };
        cycle(0);
        if(others.Count>1){
            DockIn(footer,ButtonOf("下一套  →",()=>cycle(1)),Dock.Right);
            DockIn(footer,count,Dock.Right,8);
            DockIn(footer,ButtonOf("←  上一套",()=>cycle(-1)),Dock.Right);
        }
        footer.Children.Add(Wrap((others.Count>1?"左图固定，方向键切换右图。":"")+
            (CandidateMode?"实际外观在游戏内选择。":"选用后仍需应用更改。"),Muted,12));
        root.Children.Add(pair);
        viewer.PreviewKeyDown+=(s,e)=>{
            if(e.Key==Key.Escape)viewer.Close();
            else if(e.Key==Key.Left||e.Key==Key.Right)cycle(e.Key==Key.Left?-1:1);
            else return;
            e.Handled=true;
        };
        return viewer;
    }
}
}
