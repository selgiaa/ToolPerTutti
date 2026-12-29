// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Windows.Media.Transcoding;
using Windows.Media.MediaProperties;
using Windows.Storage;
using Windows.Foundation;
namespace Vela {
public static class Converter {
    public static void Jpeg(string file,string target){
        using(var input=File.OpenRead(file)){
            var img=BitmapDecoder.Create(input,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);
            var frame=img.Frames[0];
            var enc=new JpegBitmapEncoder{QualityLevel=94};
            enc.Frames.Add(BitmapFrame.Create(new FormatConvertedBitmap(frame,PixelFormats.Bgr24,null,0)));
            using(var output=File.Open(target,FileMode.CreateNew,FileAccess.Write))enc.Save(output);
        }
    }
    public static async Task Mp4(string file,string target,bool hd,CancellationToken ct,Action<double> progress){
        var input=await StorageFile.GetFileFromPathAsync(file).WaitFor(ct);
        using(File.Create(target)){}
        var output=await StorageFile.GetFileFromPathAsync(target).WaitFor(ct);
        var config=MediaEncodingProfile.CreateMp4(hd?VideoEncodingQuality.HD1080p:VideoEncodingQuality.HD720p);
        var original=await input.Properties.GetVideoPropertiesAsync().WaitFor(ct);
        if(original.Width>1&&original.Height>1){
            double ratio=Math.Min(1.0,(hd?1920.0:1280.0)/Math.Max(original.Width,original.Height));
            config.Video.Width=(uint)(original.Width*ratio/2)*2;config.Video.Height=(uint)(original.Height*ratio/2)*2;
        }
        var transcoder=new MediaTranscoder();
        var prepared=await transcoder.PrepareFileTranscodeAsync(input,output,config).WaitFor(ct);
        if(!prepared.CanTranscode)throw new IOException("Windows non può convertire il filmato. Controlla il codec di origine. "+prepared.FailureReason);
        var task=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var op=prepared.TranscodeAsync();
        op.Progress=(s,v)=>progress(v/100.0);
        op.Completed=(s,state)=>{
            if(state==AsyncStatus.Canceled)task.TrySetCanceled();
            else try{s.GetResults();task.TrySetResult(true);}catch(Exception e){task.TrySetException(e);}
        };
        using(var reg=ct.Register(()=>{try{op.Cancel();}catch{}}))await task.Task;
    }
    public static async Task Run(string[] files,bool hd,Prefs config,Batch job,CancellationToken ct,Action<string,double> progress){
        string root=Store.Sub(job.R.Folder);
        for(int i=0;i<files.Length;i++){
            string file=files[i],name=Path.GetFileName(file);
            bool video=Store.Group(file)=="Video";string ext=video?".mp4":".jpg";
            string temp=Path.Combine(root,".vela-"+Guid.NewGuid().ToString("N")+ext);
            try{
                ct.ThrowIfCancellationRequested();
                Store.Space(root,new FileInfo(file).Length);progress(name,(double)i/files.Length);
                if(video)await Mp4(file,temp,hd,ct,n=>progress(name,(i+n)/files.Length));
                else Jpeg(file,temp);
                ct.ThrowIfCancellationRequested();
                if(new FileInfo(temp).Length==0)throw new IOException("Il codec ha prodotto un file vuoto.");
                using(var output=File.OpenRead(temp))
                using(var target=new Sink(config,job,root,Path.GetFileNameWithoutExtension(name)+ext,File.GetLastWriteTime(file),output.Length)){
                    byte[] buf=new byte[262144];int n;
                    while((n=output.Read(buf,0,buf.Length))>0){ct.ThrowIfCancellationRequested();target.Write(buf,n);}
                    target.Commit(ct);
                }
            }catch(OperationCanceledException){throw;}
            catch(Exception e){job.Error(name+" · "+e.Message);}
            finally{try{if(File.Exists(temp))File.Delete(temp);}catch{}}
        }
    }
}
public partial class Ui {
    void ConvertPage(){
        var type=new ComboBox{ItemsSource=new[]{"MP4 H.264   ·   fino a 1080p","MP4 H.264   ·   fino a 720p"},SelectedIndex=0};
        var selectedFiles=new string[0];var summary=T("Nessun file selezionato",14,Soft);
        var start=B("Converti",()=>{
            if(selectedFiles.Length==0)return;
            bool hd=type.SelectedIndex==0;string root=Path.Combine(prefs.Folder,"Conversioni");
            RunJob("Conversione dei file","Conversione",root,(job,ct)=>Converter.Run(selectedFiles,hd,prefs,job,ct,(a,p)=>Tick(a,p)));
        },"edit",true);start.IsEnabled=false;
        var choose=B("Seleziona file",()=>{
            var d=new Microsoft.Win32.OpenFileDialog{Multiselect=true,Title="Seleziona foto e video sul PC",Filter="Foto e filmati|*.heic;*.heif;*.hif;*.jpg;*.jpeg;*.png;*.tiff;*.mov;*.mp4;*.m4v"};
            if(Directory.Exists(prefs.Folder))d.InitialDirectory=prefs.Folder;
            if(d.ShowDialog()!=true)return;
            selectedFiles=d.FileNames;start.IsEnabled=true;summary.Text=selectedFiles.Length+" file   ·   "+Store.Size(selectedFiles.Sum(f=>new FileInfo(f).Length));
        },"folder");
        var cards=Cols(-1,-1);
        Add(cards,M(Box(Stack(Row(Tile("photo",Blue,"#EAF1FF"),M(T("HEIC → JPG",18,Ink,true),12)),M(T("Foto in JPEG di alta qualità. Per immagini animate viene convertito solo il primo fotogramma.",13.5,Soft),0,15),M(T("Qualità JPEG   ·   94%",14,Ink,true),0,14))),0,0,7));
        Add(cards,M(Box(Stack(Row(Tile("video","#7B48DA","#F0E7FF"),M(T("HEVC → MP4",18,Ink,true),12)),M(T("Video compatibili con lettori H.264. Il profilo limita il lato lungo a 1920 o 1280 pixel.",13.5,Soft),0,15),M(type,0,13))),7),1);
        Add(panel,cards);
        Add(panel,M(Box(Stack(T("File già disponibili sul PC",17,Ink,true),M(summary,0,12,0,14),Row(choose,M(start,10)))),0,17));
        Add(panel,M(Destination(),0,17));
        Add(panel,M(Hint("I risultati vengono salvati nella sottocartella Conversioni. La conversione dipende dai codec HEIF e HEVC disponibili in Windows e può cambiare qualità, colore, audio o metadati. Conserva gli originali.","help"),0,16));
    }
}
}
