using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace Spire {
public partial class Manager {
    void Setting(Panel host,string title,string state,string tone,string description,string caption,Action action,bool primary=false){
        var card=new StackPanel();
        var line=new DockPanel();
        DockIn(line,Label(state,tone,12,true),Dock.Right);
        line.Children.Add(Label(title,Light,16,true));
        card.Children.Add(line);
        var note=Wrap(description);
        note.Margin=new Thickness(0,5,0,9);card.Children.Add(note);
        var button=ButtonOf(caption,action,primary?"Gold":null);
        button.HorizontalAlignment=HorizontalAlignment.Left;
        card.Children.Add(button);
        host.Children.Add(new Border{Background=Ink("#1D232D"),CornerRadius=new CornerRadius(10),
            Child=card,Padding=new Thickness(18,12,18,12),Margin=new Thickness(0,0,6,9)});
    }
    void SettingsPage(){
        Txt("Title").Text="设置";
        var top=Stack("StudioTop");var body=Stack("Looks");var side=Stack("Details");
        top.Children.Clear();body.Children.Clear();side.Children.Clear();
        var tabs=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,0,0,14)};
        foreach(string key in new[]{"settings","settings-updates"}){
            bool active=section==key;
            var tab=ButtonOf(Label(key=="settings"?"游戏与工坊":"更新与保护",active?Gold:Muted,14,active),
                ()=>Navigate(key),active?"NavCurrent":"NavEntry");
            tab.Margin=new Thickness(0,0,6,0);tab.Padding=new Thickness(16,9,16,9);tabs.Children.Add(tab);
        }
        top.Children.Add(tabs);
        if(section=="settings"){
            bool workshop=Directory.Exists(p.Workshop),off=string.IsNullOrWhiteSpace(p.Workshop);
            Setting(body,"游戏目录",gameReady?"已找到游戏":"未找到游戏",gameReady?Green:Warn,
                gameReady?p.Game:"选择包含 SlayTheSpire2.exe 的文件夹。"+(string.IsNullOrWhiteSpace(p.Game)?"":"\n"+p.Game),
                gameReady?"更改游戏目录":"选择游戏目录",()=>ChooseDirectory(true),!gameReady);
            Setting(body,"创意工坊",off?"扫描已关闭":workshop?"已找到目录":"未找到目录",workshop?Green:Muted,
                off?"只使用本地模组时可以留空。":p.Workshop,workshop?"更改工坊目录":"选择工坊目录",()=>ChooseDirectory(false));
            Setting(body,"搭配封面",p.OfflineCovers?"仅本地与缓存":"自动补图",p.OfflineCovers?Muted:Green,
                "打开角色搭配或选中模组时，按工坊编号向 Steam 补图。手选和隐藏设置优先。",
                p.OfflineCovers?"开启自动补图":"仅用本地与缓存",()=>{
                    p.OfflineCovers=!p.OfflineCovers;
                    try{Save();}catch{p.OfflineCovers=!p.OfflineCovers;throw;}
                    if(coverJob!=null)coverJob.Cancel();
                    coverAttempts.Clear();missingCovers=0;Details();
                });
        }else{
            Setting(body,"工坊保护",GuardMode,Gold,"Steam 补回已停用的清单时，决定是否自动恢复停用状态。","选择保护方式",GuardSettings);
            int count=LocalRepositories(LocalMods()).Count();
            Setting(body,"本地模组版本","手动检查",Muted,
                count==0?"没有已绑定的 GitHub 仓库。其他网站下载的模组请回原发布页核对。":
                "已绑定 "+count+" 个仓库。仅在你点击检查时查询 GitHub 正式版。","管理发布来源",LocalUpdates);
            Setting(body,"管理器更新",p.CheckUpdates?"启动检查已开启":"启动检查已关闭",p.CheckUpdates?Green:Muted,
                "当前版本 "+Product.Version+"。只检查尖塔万象本身。","检查与设置",UpdateOptions);
        }
        side.Children.Add(Label("第一次使用",Gold,17,true));
        side.Children.Add(Wrap("1   确认游戏目录，回到模组库。"));
        side.Children.Add(Wrap("2   点击模组右侧的开关，到「待应用」核对更改。"));
        side.Children.Add(Wrap("3   点「应用并启动」。进游戏后，可在「运行日志」核对加载结果。"));
        ActionButton(side,"返回模组库",()=>Navigate("all"));
        Divider(side);
        side.Children.Add(Label("帮助与数据",Light,14,true));
        ActionButton(side,"快捷键与操作说明",Help);
        ActionButton(side,"打开数据目录",()=>Open(home));
    }
}
}
