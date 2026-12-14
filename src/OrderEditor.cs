using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Shell;
using System.Windows.Threading;
namespace Spire {
using Row=NativeOrder.Entry;
public partial class Manager {
    string SteamSettings {get{return useGameData?Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),@"SlayTheSpire2\steam"):Path.Combine(home,"steam");}}
    void ShowOrder(){
        if(installing||closed)return;
        try{new OrderEditor(this).Window.ShowDialog();}
        catch(Exception e){Info("暂时无法读取加载顺序",e.Message);}
    }
    sealed class OrderEditor {
        readonly Manager app;
        internal Window Window;
        internal OrderPlan plan;
        readonly StackPanel list=new StackPanel(),side=new StackPanel();
        readonly ScrollViewer scroll=new ScrollViewer(),details=new ScrollViewer();
        readonly List<Border> visuals=new List<Border>();
        readonly DispatcherTimer pan=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(35)};
        readonly TextBlock stats=Label(""),status=Label(""),last=Label("上次",Muted,12);
        Button undo,redo,reset,apply,fix;
        Row selected,pressed;
        Point anchor;
        int slot=-1;
        bool dragging;
        string file;
        Button B(string label,Action act,string style=null){return app.ButtonOf(label,act,style);}
        bool Ask(string title,string message,string yes){return app.Dialog(title,message,null,yes,null,Window)!=null;}
        internal OrderEditor(Manager manager){
            app=manager;
            Window=new Window{Owner=app.win,Title="加载顺序 · "+Product.Name,WindowStyle=WindowStyle.None,
                WindowStartupLocation=WindowStartupLocation.CenterOwner,ShowInTaskbar=false,Background=Ink("#13181F"),
                FontFamily=app.win.FontFamily,FontSize=13,Foreground=Ink(Light),UseLayoutRounding=true,
                Width=Math.Min(950,SystemParameters.WorkArea.Width-24),Height=Math.Min(710,SystemParameters.WorkArea.Height-28),
                MinWidth=740,MinHeight=450};
            WindowChrome.SetWindowChrome(Window,new WindowChrome{CaptionHeight=46,GlassFrameThickness=new Thickness(0),ResizeBorderThickness=new Thickness(5),CornerRadius=new CornerRadius(0)});
            foreach(object k in app.win.Resources.Keys)Window.Resources[k]=app.win.Resources[k];
            var frame=new DockPanel();
            Window.Content=new Border{Background=Window.Background,Child=frame,BorderThickness=new Thickness(1),BorderBrush=Ink("#434C59")};
            var header=new DockPanel{Margin=new Thickness(21,10,12,9)};
            var close=B("✕",()=>Window.Close(),"Plain");close.ToolTip="关闭  Esc";
            WindowChrome.SetIsHitTestVisibleInChrome(close,true);DockIn(header,close,Dock.Right);
            DockIn(header,Label("加载顺序",Light,19,true),Dock.Left);
            stats.Margin=new Thickness(16,0,0,0);stats.Foreground=Ink(Muted);header.Children.Add(stats);
            DockIn(frame,header,Dock.Top);
            var foot=new DockPanel{Margin=new Thickness(20,12,18,12)};
            apply=B("保存顺序",Save,"Gold");apply.MinWidth=112;apply.Height=38;DockIn(foot,apply,Dock.Right);
            reset=B("放弃调整",()=>Change(()=>plan.Set(plan.Doc.Saved.ToList())),"Plain");DockIn(foot,reset,Dock.Right,9);
            foot.Children.Add(status);DockIn(frame,new Border{Background=Ink("#1B212A"),Child=foot},Dock.Bottom);
            var area=new DockPanel{Margin=new Thickness(19,0,17,14)};
            frame.Children.Add(area);
            details.Content=side;details.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;
            side.Margin=new Thickness(14,15,12,15);
            DockIn(area,new Border{Width=262,Child=details,CornerRadius=new CornerRadius(10),Background=Ink("#1C222C"),
                BorderBrush=Ink("#2D3745"),BorderThickness=new Thickness(1),Margin=new Thickness(14,0,0,0)},Dock.Right);
            var center=new DockPanel();area.Children.Add(center);
            var tools=new DockPanel{Margin=new Thickness(0,1,0,12)};
            var read=B("重新读取",()=>Read(true));DockIn(tools,read,Dock.Right);
            fix=B("修正前置",()=>Change(()=>{if(!plan.Fix())throw new IOException("存在循环依赖，无法排序。请检查前置关系。");}));
            DockIn(tools,fix,Dock.Right,7);
            undo=B("撤销",()=>Change(()=>plan.Step(true)));undo.ToolTip="Ctrl+Z";DockIn(tools,undo,Dock.Left);
            redo=B("重做",()=>Change(()=>plan.Step(false)));redo.ToolTip="Ctrl+Y";DockIn(tools,redo,Dock.Left,6);
            tools.Children.Add(new Border());DockIn(center,tools,Dock.Top);
            var captions=new DockPanel{Margin=new Thickness(9,0,23,7)};
            last.ToolTip="上次完整日志中完成初始化的序号";DockIn(captions,last,Dock.Right);
            captions.Children.Add(Label("计划     模组名称     ·     拖动排序，靠上先加载",Muted,12));
            DockIn(center,captions,Dock.Top);
            scroll.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;
            scroll.HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled;
            scroll.Content=list;scroll.Background=Ink("Transparent");center.Children.Add(scroll);
            scroll.PreviewMouseMove+=MovePointer;
            scroll.PreviewMouseLeftButtonUp+=(s,e)=>{if(pressed!=null){if(dragging)Mark(e.GetPosition(scroll));Finish(true);e.Handled=true;}};
            scroll.LostMouseCapture+=(s,e)=>{if(pressed!=null)Finish(false);};
            pan.Tick+=(s,e)=>{
                var point=Mouse.GetPosition(scroll);double y=point.Y;
                if(y<28||y>scroll.ViewportHeight-28){
                    scroll.ScrollToVerticalOffset(scroll.VerticalOffset+(y<28?-16:16));scroll.UpdateLayout();
                }
                Mark(point);
            };
            Window.PreviewKeyDown+=KeyDown;
            Window.Closing+=(s,e)=>{
                if(pressed!=null)Finish(false);
                if(plan!=null&&plan.Changed>0&&!Ask("放弃顺序调整？","本次调整尚未保存，游戏仍会使用原顺序。","放弃并关闭"))e.Cancel=true;
            };
            Window.Closed+=(s,e)=>pan.Stop();
            try{Read(false);}catch{Window.Close();throw;}
        }
        internal void Read(bool refresh){
            if(refresh&&plan.Changed>0&&!Ask("重新读取？","将丢弃当前顺序草稿。","重新读取"))return;
            try{
                string path=NativeOrder.Locate(app.SteamSettings);
                var next=new OrderPlan(NativeOrder.Read(path),app.All,Session.Read(app.LogFile));
                string key=selected==null?"":selected.Key;
                file=path;plan=next;
                selected=plan.Rows.FirstOrDefault(x=>x.Key==key)??plan.Rows.FirstOrDefault();
                Render();
            }catch(Exception ex){if(!refresh)throw;Message(ex.Message,Warn);}
        }
        void Message(string text,string color){
            status.Text=text;status.ToolTip=text;status.Foreground=Ink(color);
        }
        void Check(){
            if(app.readOnly)throw new IOException("预览模式不会写入游戏设置。");
            if(app.installing||File.Exists(app.tx.Pending)||app.ToApply.Count>0)throw new IOException("请先处理模组开关或工坊更新，再重新打开加载顺序。");
            Data.RequireClosed();
            if(DateTime.UtcNow<app.launchGrace)throw new IOException("游戏正在启动，请稍后重试。");
            if(NativeOrder.Locate(app.SteamSettings)!=file)throw new IOException("账号已变动，请重新读取。");
            if(plan.Block!="")throw new IOException(plan.Block);
            if(plan.Conflicts().Count>0)throw new IOException("请先修正前置顺序。");
        }
        void Save(){
            if(plan.Changed==0)return;
            try{
                Check();
                var preview=plan.Rows.Select((x,i)=>new{row=x,num=i+1}).Where(x=>x.row.Slot+1!=x.num)
                    .Select(x=>(x.row.Slot+1)+" → "+x.num+"    "+x.row.Name);
                var early=plan.EarlySkins(app.SkinOrderTarget);
                string hint=early.Count==0?"":"有 "+early.Count+" 项外观或卡图排在 Skin Changer 之前，可能会提前加载。\n\n";
                if(!Ask("保存加载顺序？",hint+"仅调整游戏设置中的模组顺序，开关不变。保存前自动备份，下次启动生效。\n\n"+
                    string.Join("\n",plan.Warnings.Concat(preview)),"保存顺序"))return;
                var fresh=Catalog.Load(app.p,app.useGameData);
                if(fresh.All.Count!=app.All.Count||fresh.All.Any(x=>x.Previous!=null||
                    !app.All.Any(m=>Data.Same(m.File,x.File)&&m.Hash==x.Hash&&m.Pair==x.Pair)))
                    throw new IOException("模组清单已变化，请关闭此窗口，按 F5 刷新后再排序。");
                plan.Doc.Save(app.home,plan.Rows,Check);
                Read(false);Message("已保存并备份  ·  下次启动游戏生效",Green);
            }catch(Exception ex){Message(ex.Message,Warn);}
        }
        internal void Change(Action action){
            if(pressed!=null)Finish(false);
            try{
                action();Render();
                if(selected!=null){scroll.UpdateLayout();visuals[plan.Rows.IndexOf(selected)].BringIntoView();}
            }catch(Exception ex){Message(ex.Message,Warn);}
        }
        void KeyDown(object sender,KeyEventArgs e){
            Key key=e.Key==Key.System?e.SystemKey:e.Key;
            if(key==Key.Escape){if(pressed!=null)Finish(false);else Window.Close();}
            else if(pressed!=null)return;
            else if(Keyboard.Modifiers==ModifierKeys.Control&&key==Key.Z)Change(()=>plan.Step(true));
            else if(Keyboard.Modifiers==ModifierKeys.Control&&key==Key.Y)Change(()=>plan.Step(false));
            else if(Keyboard.Modifiers==ModifierKeys.Control&&key==Key.S)Save();
            else if(selected!=null&&(key==Key.Up||key==Key.Down)){
                int n=plan.Rows.IndexOf(selected)+(key==Key.Up?-1:1);
                if(Keyboard.Modifiers==ModifierKeys.Alt)Change(()=>plan.Move(selected,n));
                else if(Keyboard.Modifiers==ModifierKeys.None&&n>=0&&n<plan.Rows.Count){
                    Select(plan.Rows[n]);visuals[n].BringIntoView();
                }else return;
            }else return;
            e.Handled=true;
        }
        internal void Start(Row r,Point point){
            Select(r);anchor=point;pressed=r;
        }
        const double Height=54;
        void MovePointer(object sender,MouseEventArgs e){
            if(pressed==null)return;
            if(e.LeftButton!=MouseButtonState.Pressed){Finish(false);return;}
            Point point=e.GetPosition(scroll);
            if(!dragging&&(point-anchor).Length<6)return;
            if(!dragging){dragging=true;scroll.Cursor=Cursors.SizeNS;pan.Start();}
            Mark(point);e.Handled=true;
        }
        internal void Mark(Point point){
            int next=point.X<0||point.X>scroll.ViewportWidth||point.Y<0||point.Y>scroll.ViewportHeight?-1:
                Math.Max(0,Math.Min(visuals.Count,(int)((point.Y+scroll.VerticalOffset+Height/2)/Height)));
            if(next==slot)return;
            slot=next;Paint();
        }
        internal static int Destination(int from,int gap){return gap>from?gap-1:gap;}
        internal void Finish(bool drop){
            pan.Stop();var row=pressed;int gap=slot;pressed=null;slot=-1;dragging=false;
            scroll.Cursor=null;if(scroll.IsMouseCaptured)scroll.ReleaseMouseCapture();
            if(drop&&gap>=0){
                int n=Destination(plan.Rows.IndexOf(row),gap);
                Change(()=>plan.Move(row,n));
            }else Paint();
        }
        void Paint(){
            for(int i=0;i<visuals.Count;i++){
                var v=visuals[i];bool top=slot==i,bottom=slot==visuals.Count&&i==slot-1;
                v.BorderBrush=Ink(top||bottom?Gold:"Transparent");
                v.BorderThickness=new Thickness(0,top?2:0,0,bottom?2:0);
                v.Background=Ink(plan.Rows[i]==selected?"#37322C":"#1B212A");
                v.Opacity=dragging&&plan.Rows[i]==pressed?.6:1;
            }
        }
        void Select(Row r){selected=r;Paint();Sidebar();}
        void Render(){
            list.Children.Clear();visuals.Clear();
            int index=0;
            foreach(var r in plan.Rows){
                var line=new DockPanel{Margin=new Thickness(8,0,12,0)};
                var grip=Icon("\uE700",Muted,12);DockIn(line,grip,Dock.Left);
                var rank=Label((index+1).ToString("00"),index==r.Slot?Muted:Gold,14,true);
                rank.Width=31;DockIn(line,rank,Dock.Left,8);
                int prior;
                string actual=plan.Actual.TryGetValue(r.Id,out prior)&&plan.Rows.Count(x=>Data.Same(x.Id,r.Id))==1?prior.ToString("00"):"—";
                var prev=Label(actual,Muted,12);prev.TextAlignment=TextAlignment.Right;prev.Width=27;DockIn(line,prev,Dock.Right);
                if(r.Match!=null){var tile=app.Tile(r.Match,30);tile.Margin=new Thickness(0,0,10,0);DockIn(line,tile,Dock.Left);}
                var stack=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
                stack.Children.Add(Label(r.Name,r.Active?Light:Muted,13,true));
                string state=!r.Enabled?"游戏内停用":r.Match==null?"未找到清单":!r.Match.Original?"已停用":app.Purpose(r.Match);
                var note=Label(state+"   ·   "+r.Origin+(index==r.Slot?"":"   ·   原第 "+(r.Slot+1)+" 位"),index==r.Slot?Muted:Gold,12);
                note.Margin=new Thickness(0,2,0,0);stack.Children.Add(note);line.Children.Add(stack);
                var card=new Border{Height=Height-4,Child=line,Margin=new Thickness(0,2,5,2),CornerRadius=new CornerRadius(7),
                    Cursor=Cursors.Hand,ToolTip=r.Name+"  ·  "+r.Id};
                card.PreviewMouseLeftButtonDown+=(s,e)=>{
                    if(scroll.CaptureMouse())Start(r,e.GetPosition(scroll));
                    e.Handled=true;
                };
                visuals.Add(card);list.Children.Add(card);index++;
            }
            if(index==0)list.Children.Add(Wrap("游戏还没有记录模组。请启用模组，启动游戏到主菜单后正常退出，再重新读取。"));
            undo.IsEnabled=plan.CanUndo;redo.IsEnabled=plan.CanRedo;
            var errors=plan.Conflicts();fix.IsEnabled=errors.Count>0;
            reset.IsEnabled=plan.Changed>0;
            string block=plan.Block;
            if(app.ToApply.Count>0)block="请先处理 "+app.ToApply.Count+" 项待应用的模组改动。";
            if(errors.Count>0)block=errors.Count+" 项前置冲突 · "+errors[0];
            int diff=plan.Rows.Count(r=>plan.Actual.ContainsKey(r.Id)&&plan.Actual[r.Id]!=plan.Rows.IndexOf(r)+1);
            bool comparable=index>0&&plan.Actual.Count==index&&plan.Rows.All(r=>plan.Actual.ContainsKey(r.Id))&&
                plan.Rows.Select(r=>r.Id).Distinct(StringComparer.OrdinalIgnoreCase).Count()==index;
            stats.Text=index+" 项记录    ·    "+(plan.Changed>0?plan.Changed+" 项位置变化":
                !comparable?"游戏已记录":diff==0?"与上次初始化顺序一致":diff+" 项与上次初始化顺序不同");
            apply.IsEnabled=plan.Changed>0&&block==""&&!app.readOnly;
            if(block!="")Message(block,Warn);
            else if(plan.Changed>0)Message("顺序尚未保存  ·  不会改变模组开关",Gold);
            else Message("按游戏设置排列  ·  保存后下次启动生效",Muted);
            Paint();Sidebar();
        }
        void Sidebar(){
            side.Children.Clear();details.ScrollToTop();
            if(selected!=null){
                int i=plan.Rows.IndexOf(selected);
                side.Children.Add(Label("第 "+(i+1)+" 位   /   "+plan.Rows.Count,Gold,12,true));
                side.Children.Add(Wrap(selected.Name,Light,16));
                if(selected.Name!=selected.Id)side.Children.Add(Wrap(selected.Id,Muted,12));
                var controls=new System.Windows.Controls.Primitives.UniformGrid{Columns=4,Margin=new Thickness(0,11,0,0)};
                int j=0;
                foreach(string label in new[]{"置顶","上移","下移","置底"}){
                    int n=new[]{0,i-1,i+1,plan.Rows.Count-1}[j++];
                    var b=B(label,()=>Change(()=>plan.Move(selected,n)));
                    b.Margin=new Thickness(1);b.Padding=new Thickness(0,8,0,8);b.IsEnabled=n>=0&&n<plan.Rows.Count&&i!=n;
                    controls.Children.Add(b);
                }
                side.Children.Add(controls);
                Divider(side);
                side.Children.Add(Label("前置关系",Light,13,true));
                var parents=plan.Parents[selected];
                var children=plan.Rows.Where(x=>plan.Parents[x].Contains(selected)).ToList();
                if(parents.Count+children.Count==0)side.Children.Add(Wrap("没有已识别的启用依赖",Muted,12));
                foreach(var other in parents.Concat(children).Distinct()){
                    bool before=parents.Contains(other);int rank=plan.Rows.IndexOf(other);
                    var text=Label((before?"需要  ":"被依赖  ")+(rank+1)+" · "+other.Name,(before?rank<i:rank>i)?Muted:Warn,12);
                    var b=B(text.Text,()=>{Select(other);visuals[rank].BringIntoView();},"Plain");
                    b.Content=text;b.ToolTip=other.Name;b.HorizontalContentAlignment=HorizontalAlignment.Left;b.Padding=new Thickness(0,5,0,5);
                    side.Children.Add(b);
                }
            }
            if(plan.Switcher()!=null){
                Divider(side);
                var early=plan.EarlySkins(app.SkinOrderTarget);
                side.Children.Add(Label("Skin Changer",Gold,14,true));
                if(early.Count>0){
                    side.Children.Add(Wrap(early.Count+" 项排在切换器之前，可能提前加载。",Gold,12));
                    side.Children.Add(Wrap(string.Join("、",early.Take(4).Select(x=>x.Name))+(early.Count>4?"…":""),Muted,12));
                    var nudge=B("将切换器移到它们之前",()=>Change(()=>{
                        plan.PrioritizeSwitcher(app.SkinOrderTarget);
                        selected=plan.Switcher();
                    }));
                    nudge.Margin=new Thickness(0,7,0,5);
                    nudge.IsEnabled=app.ToApply.Count==0&&plan.Block==""&&plan.Warnings.Count==0&&plan.Conflicts().Count==0;
                    side.Children.Add(nudge);
                    side.Children.Add(Wrap("只调整草稿，可撤销。保存后重启游戏再核对。",Muted,12));
                }else side.Children.Add(Wrap("已记录的启用项里，未发现外观或卡图排在切换器之前。",Muted,12));
            }
            foreach(string warning in plan.Warnings.Concat(plan.Conflicts()).Distinct())side.Children.Add(Wrap(warning,Warn,12));
            Divider(side);
            side.Children.Add(Label("顺序与覆盖",Light,13,true));
            side.Children.Add(Wrap("前置应排在依赖它的模组之前。同路径资源可能由后者覆盖，代码和独立模型不一定遵循此规则。",Muted,12));
            side.Children.Add(Wrap(plan.Actual.Count>0?"「上次」为上次日志中的初始化完成顺序。":"上次日志不完整，无法核对实际顺序。",Muted,12));
            if(plan.Unlisted.Count>0){
                side.Children.Add(Wrap("游戏尚未记录  ·  "+plan.Unlisted.Count,Gold,13));
                side.Children.Add(Wrap(string.Join("、",plan.Unlisted.Select(x=>x.Name))+"。启动游戏后正常退出，再重新读取。",Muted,12));
            }
            Divider(side);
            var prior=B("上次保存前的顺序",()=>Change(()=>plan.Set(plan.Doc.Previous(app.home))));
            prior.IsEnabled=File.Exists(plan.Doc.Backup(app.home));side.Children.Add(prior);
            side.Children.Add(Wrap("仅载入草稿，确认保存后生效。\nAlt + ↑ / ↓ 移动，Ctrl + S 保存。",Muted,12));
        }
    }
}
}
