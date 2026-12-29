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
namespace Vela {
public static partial class Tests {
    static void Check(bool ok,string name){if(!ok)throw new Exception("Test fallito: "+name);Console.WriteLine("OK "+name);}
    static byte[] Render(FrameworkElement el,int w,int h,string dest){
        el.Measure(new Size(w,h));el.Arrange(new Rect(0,0,w,h));el.UpdateLayout();
        var bitmap=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);
        bitmap.Render(el);
        var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using(var buf=new MemoryStream()){encoder.Save(buf);byte[] bytes=buf.ToArray();if(dest!=null)File.WriteAllBytes(dest,bytes);return bytes;}
    }
    static void Screens(){
        var app=new Application();Ui.LoadStyles();
        var ui=new Ui(true);var view=ui.Build();
        Render(view,1130,742,"usb.png");ui.FakeConnected();Render(view,1130,742,"connected.png");
        Render(view,886,570,"small.png");
        for(int i=0;i<=10;i++){ui.Navigate(i);Render(view,1130,742,"view"+i+".png");}
        ui.DemoChart();Render(view,1170,780,"chart.png");
        var darkView=ui.DarkPreview();Render(darkView,1170,780,"dark.png");
        for(int i=0;i<=10;i++){ui.Navigate(i);Render(darkView,1130,742,"dark"+i+".png");}
        byte[] png=Render(Ui.Logo(256),256,256,null);
        using(var wr=new BinaryWriter(File.Create("Vela.ico"))){
            wr.Write((short)0);wr.Write((short)1);wr.Write((short)1);wr.Write(0);wr.Write((short)1);wr.Write((short)32);wr.Write(png.Length);wr.Write(22);wr.Write(png);
        }
        Check(true,"interfaccia e icona");
    }
    static string Post(Wifi server,string route,string id,int off,int size,byte[] buf,bool authorize=true){
        string[] addr=server.Url.Split('#');
        var req=(HttpWebRequest)WebRequest.Create(addr[0]+route);req.Proxy=null;req.ServerCertificateValidationCallback=(o,cert,chain,err)=>{
            using(var sha=System.Security.Cryptography.SHA256.Create())return BitConverter.ToString(sha.ComputeHash(cert.GetRawCertData()))==server.Fingerprint;
        };ServicePointManager.SecurityProtocol=(SecurityProtocolType)0;req.Method="POST";req.Timeout=15000;
        req.Headers["X-Vela"]=authorize?addr[1]:"invalid";req.Headers["X-Name"]=Uri.EscapeDataString("invìo 1.pdf");
        req.Headers["X-Pos"]=off.ToString();req.Headers["X-Size"]=size.ToString();req.Headers["X-Date"]="1735689600000";req.Headers["X-Id"]=id;
        req.ContentLength=buf.Length;
        if(buf.Length>0)using(var o=req.GetRequestStream())o.Write(buf,0,buf.Length);
        try{using(var r=req.GetResponse())using(var stream=new StreamReader(r.GetResponseStream()))return stream.ReadToEnd();}
        catch(WebException e){if(e.Response==null)throw;using(var r=(HttpWebResponse)e.Response)return ((int)r.StatusCode).ToString();}
    }
    static void Network(Prefs prefs){
        ServicePointManager.Expect100Continue=false;
        var nic=new Adapter{Address=IPAddress.Loopback,Label="Test"};
        Console.WriteLine("Collaudo TLS 1.2 in loopback");
        using(var s=new Wifi(nic,prefs)){
            byte[] empty=new byte[0];
            Check(Post(s,"pair","abcdef",0,0,empty,false)=="403","rifiuto token errato");
            Check(Post(s,"pair","abcdef",0,0,empty)=="wait","richiesta di consenso");
            Check(Post(s,"send","abcdef",0,0,empty)=="403","rifiuto prima del consenso");
            s.Approve();Check(Post(s,"pair","abcdef",0,0,empty)=="ok","associazione");
            byte[] first=new byte[4194304];new Random(42).NextBytes(first);
            byte[] last={6,5,4,3};int len=first.Length+last.Length;
            Check(Post(s,"send","abcdef",0,len,first)=="next","blocco 4 MB");
            Check(Post(s,"send","abcdef",first.Length,len,last)=="Copiato","fine file");
            Check(Post(s,"send","abcdef",first.Length,len,last)=="Copiato"&&s.Job.R.Copied==1,"conferma ripetuta");
            var file=Directory.GetFiles(prefs.Folder,"*.pdf",SearchOption.AllDirectories).Single();
            Check(File.ReadAllBytes(file).SequenceEqual(first.Concat(last)),"integrità e nome Unicode");
            Check(Post(s,"send","abcdeg",0,len,last)=="next","secondo invio");
            Check(Post(s,"stop","abcdeg",0,0,empty)=="ok"&&!Directory.EnumerateFiles(prefs.Folder,"*.part",SearchOption.AllDirectories).Any(),"pulizia incompleto");
        }
    }
    static void Disk(Prefs prefs){
        var batch=new Batch("test",prefs.Folder);
        foreach(var b in new[]{new byte[]{1,2,3},new byte[]{1,2,3},new byte[]{1,2,4}}){
            using(var target=new Sink(prefs,batch,prefs.Folder,"IMG_001.heic",DateTime.Now,b.Length)){
                target.Write(b,b.Length);target.Commit(CancellationToken.None);
            }
        }
        Check(batch.R.Copied==2 && batch.R.Skipped==1 && File.ReadAllBytes(Path.Combine(prefs.Folder,"IMG_001.heic"))[2]==3,"omonimie e deduplica");
        Check(Store.Clean("..")!=".."&&Store.SafeFile("..\\..\\aux.lnk").EndsWith(".inattivo")&&Store.Clean("CON.a").StartsWith("_"),"nomi Windows");
        batch.Finish(false);Store.Set("impostazioni.json",prefs);
        Check(Store.Get<Prefs>("impostazioni.json").Folder==prefs.Folder&&Store.Get<List<Record>>("cronologia.json").Count==1,"salvataggio");
        try{using(var sink=new Sink(prefs,batch,prefs.Folder,"incompleto.jpg",DateTime.Now,123))sink.Commit(CancellationToken.None);throw new Exception("errore non rilevato");}catch(IOException){}
        Check(!File.Exists(Path.Combine(prefs.Folder,"incompleto.jpg")),"conteggio byte");
        var matrix=Qr.Matrix("https://192.168.10.11:64233/#0123456789abcdef0123456789abcdef");
        using(var file=new StreamWriter("qr.txt")){for(int y=0;y<33;y++){for(int x=0;x<33;x++)file.Write(matrix[x,y]);file.WriteLine();}}
    }
    static async Task MediaTest(Prefs prefs){
        var src=Store.Sub(Store.Home,"Media");
        var path=Path.Combine(src,"IMG_2031.MOV");
        var raw=new byte[1048587];new Random(27).NextBytes(raw);File.WriteAllBytes(path,raw);
        var ct=CancellationToken.None;
        var sub=Store.Sub(src,"DCIM");
        for(int i=0;i<130;i++)File.WriteAllText(Path.Combine(sub,"Test"+i+".AAE"),"prova");
        var root=await Windows.Storage.StorageFolder.GetFolderFromPathAsync(src).WaitFor(ct);
        var list=new List<Media>();var issues=new List<string>();
        await Usb.Walk(root,"",0,list,ct,(a,b)=>{},issues);
        Check(issues.Count==0&&list.Count==131&&list.Count(m=>m.Group=="Modifiche")==130,"scansione ricorsiva WinRT con paginazione");
        var item=list.Single(m=>m.Group=="Video");
        Check(item.Size==raw.Length,"dimensione del file video");
        var batch=new Batch("Media",prefs.Folder);
        await Usb.Copy(item,prefs,batch,ct,b=>{});
        string dest=Directory.GetFiles(prefs.Folder,"*.MOV",SearchOption.AllDirectories).Single();
        Check(File.ReadAllBytes(dest).SequenceEqual(raw),"flusso WinRT multiblocco e copia multimediale simulata");
        await Usb.Copy(item,prefs,batch,ct,b=>{});
        Check(batch.R.Skipped==1,"seconda importazione dello stesso video");
    }
    static void Archive(Prefs prefs,string path){
        var b=Backup.Inspect(Path.GetFullPath(path));
        Check(b!=null&&b.Finished&&b.Plain&&b.Name=="Test iPhone","riconoscimento backup");
        var job=new Batch("test",Path.Combine(prefs.Folder,"archive"));
        b.Archive(prefs,job,CancellationToken.None,(v,r)=>{});
        Check(Backup.Inspect(job.R.Folder).Finished,"archiviazione");
        job=new Batch("test",Path.Combine(prefs.Folder,"export"));
        b.Export(Backup.Groups.ToList(),prefs,job,CancellationToken.None,(v,r)=>{});
        if(job.R.Failed>0)Console.WriteLine(File.ReadAllText(job.R.Log));
        Check(job.R.Failed==0 && File.ReadAllText(Path.Combine(job.R.Folder,"Contatti.vcf")).Contains("Rossi") && File.ReadAllText(Path.Combine(job.R.Folder,"Messaggi.csv")).Contains("Prova"),"esportazione vCard, CSV e dati");
        var notes=File.ReadAllText(Path.Combine(job.R.Folder,"Anteprime note.csv"));
        Check(File.ReadAllText(Path.Combine(job.R.Folder,"Calendario.csv")).Contains("Incontro di prova")&&notes.Contains("Anteprima di prova")&&!notes.Contains("Esclusa"),"calendario e anteprime delle sole note non protette");
    }
    [STAThread] public static int Main(string[] args){
        try{
            System.Threading.Thread.CurrentThread.CurrentCulture=System.Globalization.CultureInfo.GetCultureInfo("it-IT");
            if(args.Contains("session")){
                Store.Home=Path.GetFullPath(Path.Combine("TestData",Guid.NewGuid().ToString("N")));
                var app=new Application();
                Ui.LoadStyles();var instance=new Ui(true);instance.Start();
                Check(instance.Simulated,"sessione WPF con trasferimento, riepilogo, secondo avvio e tema");
            }
            if(args.Contains("ui"))Screens();
            if(args.Contains("test")||args.Contains("local")){
                Store.Home=Path.GetFullPath(Path.Combine("TestData",Guid.NewGuid().ToString("N")));
                var config=new Prefs{Folder=Store.Sub(Store.Home,"Prova")};
                Disk(config);Task.Run(()=>MediaTest(config)).GetAwaiter().GetResult();
                Pro(config);
                if(args.Contains("test")){
                    Network(config);
                    var sealedLocal=Auth.Seal("esempio locale di prova");
                    Check(Auth.Matches("esempio locale di prova",sealedLocal)&&!Auth.Matches("password errata",sealedLocal),"controllo accesso DPAPI");
                }
                if(Directory.Exists("MockBackupPro"))Archive(config,"MockBackupPro");
            }
            if(args.Contains("usb")){
                var devices=Task.Run(()=>Usb.Find(CancellationToken.None)).GetAwaiter().GetResult();
                Console.WriteLine("iPhone esposti a WPD: "+devices.Count);
                foreach(var phone in devices){
                    using(var timeout=new CancellationTokenSource(10000))Task.Run(()=>DeviceDetails.Read(phone,new Prefs(),true,timeout.Token)).GetAwaiter().GetResult();
                    Console.WriteLine("Campi WPD disponibili: modello="+(phone.Model!="")+", denominazione specifica="+System.Text.RegularExpressions.Regex.IsMatch(phone.Model,@"iPhone\s*\d")+", memoria="+(phone.Total>0)+", batteria="+(phone.Battery!="")+", iOS="+(phone.IOS!=""));
                }
            }
            return 0;
        }catch(Exception e){Console.WriteLine(e);return 1;}
    }
}
}
#endif
