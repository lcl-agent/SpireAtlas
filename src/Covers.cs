using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Win32;

namespace Spire {
public partial class Manager {
    // Covers are local display preferences. Never place them inside the game or workshop.
    string CoverFile {get{return Path.Combine(home,"covers.json");}}
    Dictionary<string,string> covers=new Dictionary<string,string>();
    readonly Dictionary<string,BitmapImage> images=new Dictionary<string,BitmapImage>();
    string coverError;
    void LoadCovers(){
        if(!File.Exists(CoverFile))return;
        try {
            var data=Data.Json().Deserialize<Dictionary<string,string>>(File.ReadAllText(CoverFile));
            if(data==null)throw new InvalidDataException("预览图设置为空");
            covers=data;
        }catch(Exception e){coverError=e.Message;}
    }
    static string CoverKey(List<Mod> group){
        return string.Join("|",group.Select(x=>Uri.EscapeDataString(x.Id)).OrderBy(x=>x,StringComparer.Ordinal));
    }
    BitmapImage Picture(string file){
        if(string.IsNullOrWhiteSpace(file)||!Path.IsPathRooted(file)||file.StartsWith(@"\\")||!File.Exists(file))return null;
        BitmapImage image;
        var detail=new FileInfo(file);
        var cacheKey=file+"|"+detail.Length+"|"+detail.LastWriteTimeUtc.Ticks;
        if(images.TryGetValue(cacheKey,out image))return image;
        using(var input=File.OpenRead(file)){
            var decoder=BitmapDecoder.Create(input,BitmapCreateOptions.DelayCreation,BitmapCacheOption.None);
            var first=decoder.Frames[0];
            if(first.PixelWidth<1||first.PixelHeight<1||(long)first.PixelWidth*first.PixelHeight>60000000)throw new InvalidDataException("请选择不超过 6000 万像素的图片。");
            int w=first.PixelWidth,h=first.PixelHeight;
            input.Position=0;
            image=new BitmapImage();image.BeginInit();image.StreamSource=input;
            image.CacheOption=BitmapCacheOption.OnLoad;
            if(w>=h)image.DecodePixelWidth=Math.Min(1024,w);else image.DecodePixelHeight=Math.Min(1024,h);
            image.EndInit();image.Freeze();
        }
        if(images.Count>=16)images.Clear();images[cacheKey]=image;return image;
    }
    // Only explicit sidecar covers from the selected body. No archive extraction or network fallback.
    internal static IEnumerable<string> Sidecars(Mod m){
        if(m==null||m.Pair||string.IsNullOrEmpty(m.File))yield break;
        string folder=Path.GetDirectoryName(m.File);
        if(!Path.IsPathRooted(folder)||folder.StartsWith(@"\\")||!Directory.Exists(folder)||Data.Link(folder))yield break;
        foreach(var name in new[]{"preview.png","preview.jpg","preview.jpeg","mod_image.png","mod_image.jpg","mod_image.jpeg"}){
            var file=Path.Combine(folder,name);
            if(File.Exists(file)&&!Data.Link(file)&&new FileInfo(file).Length<=8388608)yield return file;
        }
    }
    BitmapImage Cover(List<Mod> group){
        if(group==null||readOnly)return null;
        string file;
        try{
            if(covers.TryGetValue(CoverKey(group),out file))return Picture(file);
            var owner=group.FirstOrDefault(IsBody);
            foreach(var image in Sidecars(owner)){
                try{return Picture(image);}catch(Exception){}
            }
        }catch(Exception){}
        return null;
    }
    void OfferPreview(DockPanel head,Mod m){
        if(readOnly||m.Pair)return;
        try{
            if(!Sidecars(m).Any())return;
            var view=ButtonOf(Icon("\uEB9F",Muted,16),()=>{
                foreach(var file in Sidecars(m)){
                    BitmapImage photo;
                    try{photo=Picture(file);}catch(Exception){continue;}
                    if(photo!=null){ViewCover(photo,m.Name+" · 模组自带封面");return;}
                }
                Info("无法显示封面","文件可能已更新，或格式不受支持。");
            });
            view.Padding=new Thickness(8,6,8,6);view.ToolTip="查看模组自带封面";
            DockIn(head,view,Dock.Left);
        }catch(IOException){}catch(UnauthorizedAccessException){}
    }
    void ChooseCover(List<Mod> group){
        if(coverError!=null){Info("预览图设置无法读取",coverError);return;}
        string key=CoverKey(group);
        var updated=new Dictionary<string,string>(covers);
        if(covers.ContainsKey(key)||Cover(group)!=null){
            bool hidden=covers.ContainsKey(key)&&covers[key]=="";
            var options=new List<string>{"选择本地预览图"};
            if(!hidden)options.Add("隐藏预览图");
            if(covers.ContainsKey(key))options.Add("恢复自动选择");
            var choice=Pick(OutfitName(group),options,"只在本机显示，原图留在原处。分享码和快照都不含图片。");
            if(choice==null)return;
            if(choice!="选择本地预览图"){
                if(choice=="隐藏预览图")updated[key]="";else updated.Remove(key);
                Data.Write(CoverFile,updated);covers=updated;Draw();return;
            }
        }
        var dlg=new OpenFileDialog{Title="为「"+OutfitName(group)+"」选择本地预览图",Filter="预览图|*.png;*.jpg;*.jpeg;*.bmp"};
        if(dlg.ShowDialog(win)!=true)return;
        try {
            images.Clear();
            if(Picture(dlg.FileName)==null)throw new IOException("请使用本机图片。");
        }catch(Exception e){Info("无法显示图片",e.Message);return;}
        updated[key]=dlg.FileName;Data.Write(CoverFile,updated);covers=updated;Draw();
    }
    static FrameworkElement WithCover(FrameworkElement content,BitmapImage picture){
        if(picture==null)return content;
        var frame=new Grid{ClipToBounds=true};
        var art=new Border{Background=new ImageBrush(picture){Stretch=Stretch.UniformToFill},CornerRadius=new CornerRadius(10)};
        var fade=new LinearGradientBrush{StartPoint=new Point(0,0),EndPoint=new Point(1,0)};
        fade.GradientStops.Add(new GradientStop(ColorsFrom("#00000000"),.25));
        fade.GradientStops.Add(new GradientStop(ColorsFrom("#40000000"),.55));
        fade.GradientStops.Add(new GradientStop(ColorsFrom("#DB000000"),.84));
        fade.GradientStops.Add(new GradientStop(ColorsFrom("#60000000"),1));
        art.OpacityMask=fade;
        frame.Children.Add(art);frame.Children.Add(content);return frame;
    }
    static Color ColorsFrom(string hex){return (Color)ColorConverter.ConvertFromString(hex);}
    void ViewCover(BitmapImage image,string title){
        var viewer=new Window{Owner=win,Title=title,Background=Ink("#10141A"),WindowStartupLocation=WindowStartupLocation.CenterOwner,
            Width=Math.Min(win.ActualWidth*.85,1050),Height=Math.Min(win.ActualHeight*.9,850),ShowInTaskbar=false};
        viewer.Content=new Image{Source=image,Stretch=Stretch.Uniform};
        viewer.KeyDown+=(s,e)=>{if(e.Key==System.Windows.Input.Key.Escape)viewer.Close();};
        viewer.MouseLeftButtonUp+=(s,e)=>viewer.Close();
        viewer.ShowDialog();
    }
    static Border Thumbnail(BitmapImage source){
        return new Border{Background=new ImageBrush(source){Stretch=Stretch.UniformToFill},Width=68,Height=40,
            CornerRadius=new CornerRadius(6),Margin=new Thickness(12,0,0,0)};
    }
}
}
