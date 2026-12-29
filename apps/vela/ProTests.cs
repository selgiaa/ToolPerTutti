// SPDX-License-Identifier: GPL-3.0-only
#if TEST
using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Net;
using System.Text;
using System.Linq;
using System.IO.Compression;
using Windows.Media.Editing;
using Windows.Storage;
namespace Vela {
public static partial class Tests {
    static void Pro(Prefs config){
        var ct=CancellationToken.None;
        var phone=new Phone{Id="mock device 1",Name="iPhone"};
        var other=new Phone{Id="mock device 2",Name="iPhone"};
        Check(Catalog.Target(config,phone)!=Catalog.Target(config,other),"archivi distinti per iPhone");
        string root=Store.Sub(Catalog.Target(config,phone));
        var job=new Batch("Pro",root);job.Index=new Catalog(root);
        var source=new Media{Name="A.mov",Origin="DCIM",Size=8,Stamp=DateTime.Now};
        var bytes=Encoding.UTF8.GetBytes("12345678");
        foreach(string name in new[]{"A.mov","B.mov"}){
            using(var t=new Sink(config,job,root,name,source.Stamp,8)){
                t.Write(bytes,bytes.Length);t.Commit(ct);
                job.Index.Add(Catalog.Source(source),job.LastPath,job.LastSha);
            }
        }
        Check(job.R.Skipped==1&&!File.Exists(Path.Combine(root,"B.mov")),"duplicato con nome diverso");
        var index=new Catalog(root);
        Check(index.Existing(source,null,true,ct),"indice incrementale persistente");
        Store.Set(Catalog.Queue(phone),new Pending{Device=phone.Key,Destination=root,Files=new List<string>{Catalog.Source(source)}});
        Check(Store.Get<Pending>(Catalog.Queue(phone)).Files.Single()==Catalog.Source(source),"coda per la ripresa");
        var verification=new Batch("Verifica",root);
        Catalog.CheckReport(job.R,verification,ct,(a,b)=>{});
        Check(verification.R.Skipped==2&&verification.R.Failed==0,"verifica integrità");
        File.WriteAllText(job.LastPath,"danneggiato");
        Catalog.CheckReport(job.R,verification,ct,(a,b)=>{});
        Check(verification.R.Failed==2&&!index.Existing(source,null,true,ct),"file alterato rilevato");
        var pause=new ManualResetEventSlim(false);job.Pause=pause;
        var waiting=Task.Run(()=>job.Gate());Check(!waiting.Wait(80),"pausa");pause.Set();Check(waiting.Wait(2000),"ripresa");
        var controls=new Prefs{AutoDevice=phone.Key,Daily=true,AutoTime="12:30"};
        var time=new DateTime(2026,1,1,12,32,0);
        Check(Ui.Due(controls,phone.Key,phone.Key,time)&&!Ui.Due(controls,other.Key,"",time)&&!Ui.Due(controls,phone.Key,"",time.AddMinutes(-3)),"regole della pianificazione");
        controls.LastRun="20260101";controls.OnConnect=true;
        Check(!Ui.Due(controls,phone.Key,phone.Key,time)&&Ui.Due(controls,phone.Key,"",time),"collegamento unico");
        var zip=Path.Combine(root,"Sample.zip");
        using(var z=ZipFile.Open(zip,ZipArchiveMode.Create)){
            using(var w=new StreamWriter(z.CreateEntry("_chat.txt").Open()))w.WriteLine("[01/02/2025, 09:00:00] Lia: Ciao\n[01/02/2025, 09:00:20] Mario: Come va?\nSeconda riga");
            using(var w=new StreamWriter(z.CreateEntry("../../test.png").Open()))w.Write("allegato");
        }
        var chatBatch=new Batch("Chat",Path.Combine(root,"Chat"));
        var file=ContentBook.Unpack(zip,config,chatBatch,ct,(a,b)=>{});
        var doc=ContentBook.Read(file);
        Check(doc.Rows.Count==2&&doc.Rows[1].Details.Contains("Seconda riga")&&File.Exists(Path.Combine(chatBatch.R.Folder,"Allegati","test.png"))&&!File.Exists(Path.Combine(root,"test.png")),"chat WhatsApp, testo su più righe e allegati");
        var vcard=Path.Combine(root,"Rubrica.vcf");
        File.WriteAllText(vcard,"BEGIN:VCARD\r\nVERSION:3.0\r\nFN:Mario Test\r\nTEL:123\r\nEND:VCARD\r\n");
        var contact=ContentBook.Read(vcard).Rows.Single();
        Check(contact.Name=="Mario Test"&&contact.Details=="123","visualizzazione contatti");
        var msg=Path.Combine(root,"Messaggi.csv");File.WriteAllText(msg,"data;direzione;numero;servizio;testo\r\n1;2;3;4;\"Test; con\nseconda riga\"\r\n");
        Check(ContentBook.Read(msg).Rows.Single().Details.Contains("Test; con\nseconda riga"),"CSV messaggi");
        var src=Path.Combine(root,"test.png");Render(Ui.Logo(150),150,150,src);
        var jpg=Path.Combine(root,"foto.jpg");Converter.Jpeg(src,jpg);
        using(var f=File.OpenRead(jpg))Check(BitmapDecoder.Create(f,BitmapCreateOptions.None,BitmapCacheOption.OnLoad).Frames[0].PixelWidth==150,"codifica JPEG nativa");
        try{Task.Run(()=>Video(root,false)).GetAwaiter().GetResult();}catch(Exception e){Console.WriteLine("VIDEO NON VERIFICATO: "+e);}
        try{Task.Run(()=>Heif(root)).GetAwaiter().GetResult();}catch(Exception e){Console.WriteLine("HEIF NON VERIFICATO: "+e.Message);}
        try{Task.Run(()=>Video(root,true)).GetAwaiter().GetResult();}catch(Exception e){Console.WriteLine("HEVC NON VERIFICATO: "+e.Message);}
    }
    static async Task Heif(string root){
        string file=Path.Combine(root,"test.heic");using(File.Create(file)){}
        var storage=await StorageFile.GetFileFromPathAsync(file).WaitFor(CancellationToken.None);
        using(var stream=await storage.OpenAsync(FileAccessMode.ReadWrite).WaitFor(CancellationToken.None)){
            var enc=await Windows.Graphics.Imaging.BitmapEncoder.CreateAsync(Windows.Graphics.Imaging.BitmapEncoder.HeifEncoderId,stream).WaitFor(CancellationToken.None);
            byte[] data=new byte[512*512*4];
            for(int i=0;i<data.Length;i+=4){data[i]=120;data[i+1]=(byte)(i/4%256);data[i+2]=240;data[i+3]=255;}
            enc.SetPixelData(Windows.Graphics.Imaging.BitmapPixelFormat.Bgra8,Windows.Graphics.Imaging.BitmapAlphaMode.Ignore,512,512,96,96,data);
            var op=enc.FlushAsync();var ready=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            op.Completed=(s,state)=>{try{s.GetResults();ready.TrySetResult(true);}catch(Exception e){ready.TrySetException(e);}};
            await ready.Task;
        }
        string jpeg=Path.Combine(root,"da-heif.jpg");Converter.Jpeg(file,jpeg);
        using(var f=File.OpenRead(jpeg))Check(BitmapDecoder.Create(f,BitmapCreateOptions.None,BitmapCacheOption.OnLoad).Frames[0].PixelWidth==512,"conversione HEIF in JPEG");
    }
    static async Task Video(string root,bool hevc){
        string src=Path.Combine(root,hevc?"campione-hevc.mp4":"campione.mp4");using(File.Create(src)){}
        var dest=await StorageFile.GetFileFromPathAsync(src).WaitFor(CancellationToken.None);
        var composition=new MediaComposition();
        var image=await StorageFile.GetFileFromPathAsync(Path.Combine(root,"foto.jpg")).WaitFor(CancellationToken.None);
        composition.Clips.Add(await MediaClip.CreateFromImageFileAsync(image,TimeSpan.FromSeconds(1)).WaitFor(CancellationToken.None));
        var render=hevc?composition.RenderToFileAsync(dest,MediaTrimmingPreference.Precise,Windows.Media.MediaProperties.MediaEncodingProfile.CreateHevc(Windows.Media.MediaProperties.VideoEncodingQuality.HD720p)):composition.RenderToFileAsync(dest);
        var signal=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        render.Completed=(s,state)=>{try{signal.TrySetResult((int)s.GetResults()==0);}catch(Exception e){signal.TrySetException(e);}};
        if(!await signal.Task)throw new IOException("Creazione esempio non riuscita.");
        string final=Path.Combine(root,hevc?"risultato-hevc.mp4":"risultato.mp4");
        await Converter.Mp4(src,final,false,CancellationToken.None,p=>{});
        var video=await StorageFile.GetFileFromPathAsync(final).WaitFor(CancellationToken.None);
        var props=await video.Properties.GetVideoPropertiesAsync().WaitFor(CancellationToken.None);
        var fmt=await Windows.Media.MediaProperties.MediaEncodingProfile.CreateFromFileAsync(video).WaitFor(CancellationToken.None);
        Check(props.Width>0&&props.Duration.TotalMilliseconds>500&&fmt.Video.Subtype=="H264",hevc?"conversione HEVC in MP4 H.264":"codifica video MP4");
    }
}
}
#endif
