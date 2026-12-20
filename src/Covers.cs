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
        using(var input=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete))image=DecodeCover(input);
        if(images.Count>=32)images.Remove(images.Keys.First());
        images[cacheKey]=image;return image;
    }
    internal static BitmapImage DecodeCover(Stream input){
            var decoder=BitmapDecoder.Create(input,BitmapCreateOptions.DelayCreation,BitmapCacheOption.None);
            var first=decoder.Frames[0];
            if(first.PixelWidth<1||first.PixelHeight<1||(long)first.PixelWidth*first.PixelHeight>60000000)throw new InvalidDataException("请选择不超过 6000 万像素的图片。");
            int w=first.PixelWidth,h=first.PixelHeight;
            input.Position=0;
            var image=new BitmapImage();image.BeginInit();image.StreamSource=input;
            image.CacheOption=BitmapCacheOption.OnLoad;
            if(w>=h)image.DecodePixelWidth=Math.Min(1024,w);else image.DecodePixelHeight=Math.Min(1024,h);
            image.EndInit();image.Freeze();return image;
    }
    // Never use arbitrary sprites, icons or a different item's artwork.
    static IEnumerable<string> Sidecars(string folder){
        if(!Path.IsPathRooted(folder)||folder.StartsWith(@"\\")||!Directory.Exists(folder)||Data.Link(folder))yield break;
        foreach(var name in new[]{"preview","mod_image","cover","workshop_preview","thumbnail"})
        foreach(var extension in new[]{".png",".jpg",".jpeg"}){
            var file=Path.Combine(folder,name+extension);
            if(File.Exists(file)&&!Data.Link(file)&&new FileInfo(file).Length<=8388608)yield return file;
        }
    }
    BitmapImage LocalPicture(Mod m){
        if(m==null||m.Pair||string.IsNullOrEmpty(m.File))return null;
        try{
            var folder=Path.GetDirectoryName(m.File);
            var files=Sidecars(folder);
            if(WorkshopCovers.ValidId(m.Workshop)&&!string.IsNullOrEmpty(p.Workshop)){
                var root=Path.Combine(p.Workshop,m.Workshop);
                if(!Data.Same(root,folder)&&Data.Under(m.File,root))files=files.Concat(Sidecars(root));
            }
            foreach(var file in files){
                try{var photo=Picture(file);if(photo!=null)return photo;}catch(Exception){}
            }
        }catch(Exception){}
        return null;
    }
    BitmapImage CachedPicture(Mod m){
        if(m==null||m.Pair||!WorkshopCovers.ValidId(m.Workshop))return null;
        try{
            string file=WorkshopCovers.CacheFile(home,m.Workshop);
            if(File.Exists(file)&&!Data.Link(Path.GetDirectoryName(file))&&!Data.Link(file)&&new FileInfo(file).Length<=8388608)
                return Picture(file);
        }catch(Exception){}
        return null;
    }
    BitmapImage ModPicture(Mod m,out string origin){
        origin="模组自带封面";
        if(readOnly)return null;
        var image=LocalPicture(m);
        if(image!=null)return image;
        origin="Steam 工坊项目封面";
        return CachedPicture(m);
    }
    BitmapImage Cover(List<Mod> group){
        string origin;return Cover(group,out origin);
    }
    BitmapImage Cover(List<Mod> group,out string origin){
        origin="自选图片";
        if(group==null||readOnly)return null;
        string file;
        if(covers.TryGetValue(CoverKey(group),out file)){
            try{return Picture(file);}catch(Exception){return null;}
        }
        return ModPicture(group.FirstOrDefault(IsBody),out origin);
    }
    void OfferPreview(DockPanel head,Mod m){
        string origin;
        var photo=ModPicture(m,out origin);
        if(photo==null)return;
        var thumb=Thumbnail(photo);thumb.Width=50;thumb.Height=36;thumb.Margin=new Thickness(3,0,0,0);
        var view=ButtonOf(thumb,()=>ViewCover(photo,m.Name+" · "+origin));
        view.Padding=new Thickness(0);view.ToolTip=origin+" · 点击放大";
        DockIn(head,view,Dock.Left);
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
    void ViewCover(BitmapImage image,string title,Window owner=null){
        var viewer=new Window{Owner=owner??win,Title=title,Background=Ink("#10141A"),WindowStartupLocation=WindowStartupLocation.CenterOwner,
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
