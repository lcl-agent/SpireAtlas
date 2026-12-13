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
        if(images.TryGetValue(file,out image))return image;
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
        if(images.Count>=16)images.Clear();images[file]=image;return image;
    }
    BitmapImage Cover(List<Mod> group){
        if(group==null)return null;
        string file;if(!covers.TryGetValue(CoverKey(group),out file))return null;
        try{return Picture(file);}catch(Exception){return null;}
    }
    void ChooseCover(List<Mod> group){
        if(coverError!=null){Info("预览图设置无法读取",coverError);return;}
        string key=CoverKey(group);
        var updated=new Dictionary<string,string>(covers);
        if(covers.ContainsKey(key)){
            var choice=Pick(OutfitName(group),new[]{"更换预览图","移除预览图"},"仅引用本机图片，移除不会删除原文件。");
            if(choice==null)return;
            if(choice=="移除预览图"){updated.Remove(key);Data.Write(CoverFile,updated);covers=updated;Draw();return;}
        }
        var dlg=new OpenFileDialog{Title="为「"+OutfitName(group)+"」选择本地预览图",Filter="预览图|*.png;*.jpg;*.jpeg;*.bmp"};
        if(dlg.ShowDialog(win)!=true)return;
        try {
            images.Remove(dlg.FileName);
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
