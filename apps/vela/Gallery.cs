// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Input;
using System.Linq;
using System.Collections.Generic;
using Windows.Storage.FileProperties;
using Windows.Storage.Streams;
namespace Vela {
public static class Thumb {
    public static async Task<BitmapSource> Read(Media file,uint px,CancellationToken cancel){
        using(var stream=await file.File.GetThumbnailAsync(ThumbnailMode.SingleItem,px,ThumbnailOptions.UseCurrentScale).WaitFor(cancel)){
            if(stream==null||stream.Type!=ThumbnailType.Image||stream.Size>16*1024*1024||stream.Size==0)return null;
            using(var reader=new DataReader(stream)){
                uint count=await reader.LoadAsync((uint)stream.Size).WaitFor(cancel);
                byte[] b=new byte[count];reader.ReadBytes(b);
                var value=new BitmapImage();
                using(var data=new MemoryStream(b)){
                    value.BeginInit();value.CacheOption=BitmapCacheOption.OnLoad;
                    value.DecodePixelWidth=(int)px;value.StreamSource=data;value.EndInit();value.Freeze();
                }
                return value;
            }
        }
    }
}
public partial class Ui {
    void Zoom(Window owner,Media f,ImageSource small){
        var photo=new Image{Source=small,Stretch=Stretch.Uniform};
        var w=new Window{Owner=owner,Background=Color(Paper),Title=f.Name,Width=Math.Min(880,owner.ActualWidth),Height=Math.Min(680,owner.ActualHeight),WindowStartupLocation=WindowStartupLocation.CenterOwner};
        var dock=new DockPanel{Margin=new Thickness(22)};w.Content=dock;
        var line=Split(Stack(T(f.Name,17,Ink,true),M(T(f.Origin+"   ·   "+f.DateText+"   ·   "+f.SizeText,13,Soft),0,3)),B("Chiudi",()=>w.Close(),"close"));
        DockPanel.SetDock(line,Dock.Bottom);Add(dock,M(line,0,14));Add(dock,photo);
        var cancel=new CancellationTokenSource();
        w.Loaded+=async(s,e)=>{try{var b=await Task.Run(()=>Thumb.Read(f,1280,cancel.Token));if(b!=null)photo.Source=b;}catch{}};
        w.Closed+=(s,e)=>cancel.Cancel();w.KeyDown+=(s,e)=>{if(e.Key==Key.Escape)w.Close();};w.ShowDialog();
    }
    void PickFiles(){
        var w=new Window{Owner=window,Title="Vela Pro   •   Galleria USB",Width=Math.Min(1050,SystemParameters.WorkArea.Width),Height=Math.Min(775,SystemParameters.WorkArea.Height),MinHeight=570,MinWidth=860,WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=Color(Paper)};
        var host=new DockPanel{Margin=new Thickness(22)};w.Content=host;
        var search=new TextBox{FontSize=14,Padding=new Thickness(10,8,10,8),BorderBrush=Color(Line),ToolTip="Cerca per nome o cartella"};
        var type=new ComboBox{ItemsSource=new[]{"Tutti i tipi"}.Concat(categories),SelectedIndex=0,Width=149};
        var dateFrom=new DatePicker{Width=120,Height=32,ToolTip="Data di modifica iniziale"};
        var dateTo=new DatePicker{Width=120,Height=32,ToolTip="Data di modifica finale"};
        var size=new ComboBox{Width=160,ItemsSource=new[]{"Tutte le dimensioni","Meno di 10 MB","10–100 MB","Oltre 100 MB","Oltre 1 GB"},SelectedIndex=0};
        var filters=Row(T("Dal",13,Soft),M(dateFrom,7,0,14),T("al",13,Soft),M(dateTo,7,0,14),type,M(size,10));
        var headline=T("Scegli file",21,Ink,true);
        var tally=T("",14,Blue,true);
        var top=Stack(Split(headline,tally),M(T("Cerca per nome o cartella",12.5,Soft),0,10,0,5),search,M(filters,0,10,0,10));
        Add(host,top);DockPanel.SetDock(top,Dock.Top);
        var gallery=new UniformGrid{Rows=2,Columns=4};
        var original=library.Select(x=>x.Selected).ToArray();
        int pageNum=0;
        var result=library.ToList();var indicator=T("",13,Soft,true);
        Button prev=null,next=null;var cancel=new CancellationTokenSource();
        var loading=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(280)};
        Action update=()=>{tally.Text=library.Count(f=>f.Selected).ToString("N0")+" selezionati  ·  "+result.Count.ToString("N0")+" corrispondenze";};
        Action show=()=>{
            cancel.Cancel();cancel=new CancellationTokenSource();var ct=cancel.Token;
            gallery.Children.Clear();int pages=Math.Max(1,(result.Count+7)/8);pageNum=Math.Max(0,Math.Min(pageNum,pages-1));
            prev.IsEnabled=pageNum>0;next.IsEnabled=pageNum+1<pages;indicator.Text=(pageNum+1)+" / "+pages;update();
            var placeholders=new List<Tuple<Media,Grid,Image>>();
            foreach(var file in result.Skip(pageNum*8).Take(8)){
                var f=file;var g=new Grid();var photo=new Image{Stretch=Stretch.Uniform,Cursor=Cursors.Hand};
                var label=T(f.Name,13,Ink,true);label.TextWrapping=TextWrapping.NoWrap;label.TextTrimming=TextTrimming.CharacterEllipsis;
                var cb=Check("",f.Selected);cb.Padding=new Thickness(0);cb.Click+=(s,e)=>{f.Selected=cb.IsChecked==true;update();};
                var text=M(Stack(Split(M(label,0,0,8),cb),M(T(f.DateText+"  ·  "+f.SizeText,12,Soft),0,4)),0,8);
                var layout=new DockPanel();DockPanel.SetDock(text,Dock.Bottom);Add(layout,text);Add(layout,g);
                Add(g,Tile(f.Group=="Foto"?"photo":f.Group=="Video"?"video":"doc",Blue,"#EAF1FF",42));Add(g,photo);
                var card=Box(layout,White,11,12);card.ToolTip=f.Origin+"/"+f.Name;
                card.MouseLeftButtonUp+=(s,e)=>{
                    if(e.Handled||cb.IsMouseOver)return;
                    if(photo.IsMouseOver&&photo.Source!=null){Zoom(w,f,photo.Source);return;}
                    f.Selected=!f.Selected;cb.IsChecked=f.Selected;update();
                };
                Add(gallery,M(card,5,5,5,5));if(f.Group=="Foto"||f.Group=="Video")placeholders.Add(Tuple.Create(f,g,photo));
            }
            FillThumbnails(placeholders,ct);
        };
        Action apply=()=>{
            var lo=dateFrom.SelectedDate;var hi=dateTo.SelectedDate;var key=search.Text.Trim();int idx=type.SelectedIndex,sz=size.SelectedIndex;
            result=library.Where(f=>{
                double mb=f.Size/1048576d;
                return (idx<=0||f.Group==categories[idx-1])&&(key.Length==0||(f.Name+" "+f.Origin).IndexOf(key,StringComparison.OrdinalIgnoreCase)>=0)
                    &&(!lo.HasValue||f.Stamp.Date>=lo.Value)&&(!hi.HasValue||f.Stamp.Date<=hi.Value)
                    &&(sz<=0||(sz==1&&mb>=0&&mb<10)||(sz==2&&mb>=10&&mb<=100)||(sz==3&&mb>100)||(sz==4&&mb>1024));
            }).ToList();
            pageNum=0;show();
        };
        loading.Tick+=(s,e)=>{loading.Stop();apply();};
        search.TextChanged+=(s,e)=>{loading.Stop();loading.Start();};type.SelectionChanged+=(s,e)=>apply();size.SelectionChanged+=(s,e)=>apply();
        dateFrom.SelectedDateChanged+=(s,e)=>apply();dateTo.SelectedDateChanged+=(s,e)=>apply();
        Action<bool> mark=value=>{foreach(var f in result)f.Selected=value;show();};
        prev=B("Indietro",()=>{pageNum--;show();});next=B("Avanti",()=>{pageNum++;show();});
        var bottom=M(Stack(Split(T("Apri una miniatura per ingrandirla. Alcuni file mostrano solo l’icona.",12.5,Soft),Row(prev,M(indicator,8,0,8),next)),
            M(Split(Row(B("Seleziona risultati",()=>mark(true)),M(B("Deseleziona risultati",()=>mark(false)),8)),B("Applica selezione",()=>w.DialogResult=true,"check",true)),0,10)),0,12);
        DockPanel.SetDock(bottom,Dock.Bottom);Add(host,bottom);Add(host,gallery);
        timer.Stop();modal=true;
        try{
            show();if(w.ShowDialog()!=true)for(int i=0;i<original.Length;i++)library[i].Selected=original[i];
        }finally{loading.Stop();cancel.Cancel();timer.Start();modal=false;}
        UpdateSelection();Navigate(0);
    }
    async void FillThumbnails(List<Tuple<Media,Grid,Image>> list,CancellationToken ct){
        foreach(var t in list){
            if(ct.IsCancellationRequested)return;
            try{
                var img=await Task.Run(()=>Thumb.Read(t.Item1,300,ct));
                if(img!=null&&!ct.IsCancellationRequested){t.Item2.Children[0].Visibility=Visibility.Hidden;t.Item3.Source=img;}
            }catch{}
        }
    }
}
}
