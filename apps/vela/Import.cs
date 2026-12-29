// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Markup;
using System.Windows.Threading;
namespace Vela {
public partial class Ui {
    static string[] categories={"Foto","Video","Modifiche","Altri file"};
    bool[] selected={true,true,true,true};
    string connectNote="";
    async Task Discover(bool requested){
        if(finding)return;finding=true;
        try{
            using(var timeout=new CancellationTokenSource(10000)){
                var devices=await Task.Run(()=>Usb.Find(timeout.Token));
                if(busy)return;
                bool changed=!devices.Select(p=>p.Id).SequenceEqual(phones.Select(p=>p.Id));
                phones=devices;
                if(phone==null||!devices.Any(p=>p.Id==phone.Id)){
                    phone=devices.FirstOrDefault();ResetLibrary();
                }
                connectNote=requested&&phone==null?"Nessun iPhone rilevato. Controlla cavo e autorizzazione.":"";
                if((changed||requested)&&(page==0||page==7||page==10))Navigate(page);
                if(phone!=null&&(page==0||page==7)&&(lastInfo!=phone.Id||nextInfo<DateTime.Now)){
                    var device=phone;lastInfo=device.Id;nextInfo=DateTime.Now.AddMinutes(2);
                    var before=device.IOS+device.Battery+device.Free+device.Model;
                    using(var detailStop=new CancellationTokenSource(25000))await Task.Run(()=>DeviceDetails.Read(device,prefs,devices.Count==1,detailStop.Token));
                    if(!busy&&!modal&&page==7&&phone==device&&before!=device.IOS+device.Battery+device.Free+device.Model&&!guided)Navigate(7);
                }
            }
        }catch(Exception e){
            if(requested){connectNote="Ricerca non riuscita. Ricollega il dispositivo e riprova.";if(!busy&&page==0)Navigate(0);Debug.WriteLine(e);}
        }finally{finding=false;}
    }
    void ResetLibrary(){scanned=false;library.Clear();issues.Clear();connectNote="";}
    void Home(){
        bool linked=phone!=null;
        Badge(linked?"iPhone collegato":"In attesa di iPhone",linked);
        var hero=new Grid{Height=190,ClipToBounds=true};
        var art=PhoneArt(327);
        Add(hero,art);
        var left=new StackPanel{VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Left,Margin=new Thickness(25,0,0,0),MaxWidth=390};
        Add(hero,left);
        Add(left,Row(Icon("phone",Blue,16),M(T("CONNESSIONE USB",11,Blue,true),6)));
        var heading=T(linked?(scanned?"Scansione completata":phone.Name):"Collega il tuo iPhone",24,Ink,true);
        heading.TextWrapping=TextWrapping.NoWrap;heading.TextTrimming=TextTrimming.CharacterEllipsis;
        Add(left,M(heading,0,6,0,5));
        string detail=connectNote!=""?connectNote:scanned?library.Count.ToString("N0")+" file disponibili. Seleziona cosa copiare.":linked?"Sblocca l’iPhone e tocca “Autorizza”, se richiesto.":"Usa un cavo dati, sblocca l’iPhone e tocca “Autorizza”.";
        var desc=T(detail,13.5,"#385574");desc.MaxWidth=355;desc.HorizontalAlignment=HorizontalAlignment.Left;
        Add(left,desc);
        var primary=linked?B(scanned?"Nuova scansione":"Scansiona iPhone",Scan,scanned?"refresh":"search",true):B("Cerca iPhone",async()=>await Discover(true),"refresh",true);
        Add(left,M(Row(primary,M(B("Usa Wi-Fi",()=>Navigate(1),"wifi"),10)),0,17));
        hero.SizeChanged+=(s,e)=>{double w=e.NewSize.Width;art.MaxWidth=Math.Min(338,Math.Max(110,w-380));left.MaxWidth=Math.Min(390,Math.Max(260,w-art.MaxWidth-8));};
        var banner=Box(hero,"#EAF3FF",0,17,"#D8E6FC");
        banner.Background=new LinearGradientBrush(Color("#EEF5FF").Color,Color("#CFE4FF").Color,10);
        banner.ClipToBounds=true;
        banner.SizeChanged+=(s,e)=>{banner.Clip=new RectangleGeometry(new Rect(0,0,banner.ActualWidth,banner.ActualHeight),17,17);};
        Add(panel,banner);
        if(phones.Count>1){
            var pick=new ComboBox{ItemsSource=phones,SelectedIndex=phones.FindIndex(p=>p.Id==phone.Id)};
            pick.SelectionChanged+=(s,e)=>{if(pick.SelectedItem!=null){phone=(Phone)pick.SelectedItem;ResetLibrary();Navigate(0);}};
            Add(panel,M(pick,0,10));
        }
        if(issues.Count>0)Add(panel,M(Hint(issues.Count+" cartelle non leggibili. La scansione è parziale. Controlla l’autorizzazione prima di riprovare.","help",true),0,12));
        bool allSelected=scanned?library.All(f=>f.Selected):selected.All(v=>v);
        var all=B(allSelected?"Deseleziona tutto":"Seleziona tutto",()=>{
            bool value=!allSelected;for(int i=0;i<4;i++)selected[i]=value;foreach(var f in library)f.Selected=value;Navigate(0);
        },"",false,true);
        Add(panel,M(Split(T("Cosa vuoi copiare?",18,Ink,true),all),0,17,0,10));
        var grid=new UniformGrid{Columns=4};
        Add(panel,grid);
        for(int i=0;i<4;i++){
            int category=i;
            var files=library.Where(f=>f.Group==categories[i]).ToList();
            int n=files.Count(f=>f.Selected);
            bool on=scanned?n!=0:selected[i];
            var cb=Check("",on);cb.Padding=new Thickness(0);cb.IsHitTestVisible=false;cb.Focusable=false;
            if(n!=0&&n<files.Count)cb.IsChecked=null;
            var label=T(categories[i],15,Ink,true);
            string count=scanned?(n==files.Count?n.ToString("N0")+" file":n+" su "+files.Count):new[]{"HEIC, JPG, RAW…","MOV, MP4…","AAE, XMP","Se disponibili"}[i];
            var icon=Tile(new[]{"photo","video","edit","doc"}[i],new[]{"#1760D2","#7B48DA","#C67313","#00886F"}[i],new[]{"#E0ECFF","#F0E7FF","#FFF0DA","#DAF5EF"}[i],37);
            var contents=Stack(Split(icon,cb),M(label,0,11,0,3),T(count,12.5,Soft));
            var btn=new Button{Content=contents,HorizontalContentAlignment=HorizontalAlignment.Stretch,Background=Color(on?"#F2F7FF":White),BorderBrush=Color(on?"#8DB3FF":Line),Padding=new Thickness(15,13,15,14),Margin=new Thickness(i==0?0:6,0,i==3?0:6,0),IsEnabled=!scanned||files.Count>0};
            btn.Click+=(s,e)=>{selected[category]=!on;foreach(var f in files)f.Selected=!on;Navigate(0);};
            btn.ToolTip=new[]{"Foto e immagini, inclusi i formati originali esposti da iOS","Comprende anche le clip delle Live Photo, se esposte da iOS","File di modifiche da conservare insieme agli originali","Altri file visibili a Windows sul dispositivo USB"}[i];
            Add(grid,btn);
        }
        Add(panel,M(Destination(),0,19));
        var chosen=library.Where(f=>f.Selected).ToList();
        string sum=!scanned?"In attesa della scansione":chosen.Count.ToString("N0")+" file selezionati  ·  "+(chosen.Any(f=>f.Size<0)?"almeno ":"")+Store.Size(chosen.Where(f=>f.Size>0).Sum(f=>f.Size));
        var send=B("Copia sul PC",()=>StartCopy(chosen),"copy",true);send.IsEnabled=scanned&&chosen.Count>0;
        var line=Row(send);
        if(scanned)line.Children.Insert(0,M(B("Scegli file",PickFiles,"list"),0,0,10));
        var info=Stack(T(sum,14,Ink,true),M(Row(Icon("backup",Mint,15),M(T("Gli originali restano sull’iPhone.",12.5,Soft),6)),0,5));
        Add(panel,M(Split(info,line),0,22,0,9));
        if(!scanned){
            var footer=Split(T("Vuoi salvare anche app e impostazioni?",13,Soft),B("Vai al backup",()=>Navigate(2),"backup",false,true));
            var holder=Box(footer,"Transparent",0,0,Line);holder.BorderThickness=new Thickness(0,1,0,0);holder.Padding=new Thickness(0,8,0,0);
            Add(panel,M(holder,0,14));
        }
    }
    void UpdateSelection(){for(int i=0;i<4;i++)if(library.Any(f=>f.Group==categories[i]))selected[i]=library.Any(f=>f.Selected&&f.Group==categories[i]);}
    ManualResetEventSlim gate;bool guided;
    TextBlock activity,status;ProgressBar progress;Stopwatch throttle=new Stopwatch();
    void Begin(string label,bool allowCancel=true,bool pause=false){
        gate=new ManualResetEventSlim(true);
        busy=true;foreach(var btn in nav)btn.IsEnabled=false;
        source=allowCancel?new CancellationTokenSource():null;
        activity=T("Preparazione…",15,Ink,true);activity.TextTrimming=TextTrimming.CharacterEllipsis;activity.TextWrapping=TextWrapping.NoWrap;
        status=T("",13,Soft);
        progress=new ProgressBar{Maximum=1,IsIndeterminate=true,Height=9};
        var box=Stack(Tile("transfer",Blue,"#E9F1FF",54),M(T(label,22,Ink,true),0,17,0,24),activity,M(progress,0,16,0,12),status);
        if(allowCancel){
            var stop=B("Interrompi",()=>{if(source!=null){source.Cancel();activity.Text="Interruzione in corso…";}},"close");
            if(pause){
                Button hold=null;
                hold=B("Pausa",()=>{
                    if(gate.IsSet){gate.Reset();hold.Content=T("Riprendi",13.5,Ink,true);activity.Text="In pausa";}else{gate.Set();hold.Content=T("Pausa",13.5,Ink,true);}
                });
                Add(box,M(Row(hold,M(stop,10)),0,24));
            }else Add(box,M(stop,0,24));
        }else if(label.Contains("Backup"))Add(box,M(Hint("Non scollegare il telefono. Attendi la conclusione del programma di backup."),0,18));
        panel.Children.Clear();Add(panel,Box(box,White,30));throttle.Restart();
    }
    void End(){
        busy=false;foreach(var btn in nav)btn.IsEnabled=true;
        if(source!=null){source.Dispose();source=null;}RefreshSpace();
    }
    void Tick(string item,double ratio,string text=""){
        lock(throttle){if(throttle.ElapsedMilliseconds<80)return;throttle.Restart();}
        var current=activity;
        shell.Dispatcher.BeginInvoke((Action)(()=>{
            if(!busy||activity!=current||!gate.IsSet)return;
            activity.Text=item;status.Text=text;
            progress.IsIndeterminate=ratio<0;if(ratio>=0)progress.Value=Math.Min(1,ratio);
        }));
    }
    async void Scan(){
        if(busy||phone==null)return;
        var device=phone;
        Begin("Scansione dell’iPhone");
        var ct=source.Token;
        try{
            var failed=new List<string>();
            var result=await Task.Run(()=>Usb.Scan(device,ct,(count,path)=>Tick(count.ToString("N0")+" file rilevati",-1,"Lettura di "+path),failed));
            library=result;issues=failed;scanned=result.Count>0;
            foreach(var f in library)f.Selected=selected[Array.IndexOf(categories,f.Group)];
            if(!scanned)connectNote="Nessun file visibile. Sblocca l’iPhone, autorizza il PC e controlla che gli originali siano sul telefono.";
            else{connectNote="";UpdateSelection();}
        }catch(OperationCanceledException){connectNote="Scansione interrotta.";}
        catch(Exception e){connectNote="Accesso non riuscito. Sblocca l’iPhone e riconnetti il cavo.";Alert(connectNote+"\n\n"+e.Message);}
        finally{End();Navigate(page);}
    }
    async void RunJob(string label,string kind,string folder,Func<Batch,CancellationToken,Task> run,bool allowCancel=true,Action after=null){
        if(busy)return;
        Batch job;
        try{job=new Batch(kind,folder);}catch(Exception e){Alert(e.Message);return;}
        Begin(label,allowCancel,kind=="USB"||kind=="File locali"||kind=="Archivio Apple"||kind=="USB automatico");
        job.Pause=gate;job.Stop=source==null?CancellationToken.None:source.Token;
        var ct=source==null?CancellationToken.None:source.Token;
        bool stopped=false;string error="";
        try{await Task.Run(()=>run(job,ct));}
        catch(OperationCanceledException){stopped=true;}
        catch(Exception e){error=e.Message;try{job.Error(error);}catch{}}
        try{job.Finish(stopped);}catch(Exception e){error+="\nRapporto non salvato: "+e.Message;}
        End();
        var r=job.R;
        NotifyResult(r.Status+" • "+job.Summary());
        var box=Stack(Tile(r.Failed==0&&!stopped?"check":"help",r.Failed==0&&!stopped?Mint:Red,r.Failed==0&&!stopped?"#DFF9EE":"#FFEEEE",54),M(T(r.Status,24,Ink,true),0,18,0,7),T(job.Summary(),15,Soft),M(T(r.Folder,13,Soft),0,8));
        if(error!="")Add(box,M(Hint(error,"help",true),0,15));
        if(r.Failed>0)Add(box,M(T("Nel rapporto trovi gli elementi da controllare.",13,Red),0,12));
        var actions=Row(B("Torna indietro",()=>Navigate(page)),M(B("Rapporto",()=>ShowPath(r.Log),"doc"),9));
        if(Directory.Exists(folder))Add(actions,M(B("Apri cartella",()=>ShowPath(folder),"folder",true),9));
        Add(box,M(actions,0,23));
        if(kind.StartsWith("USB")&&page==7){
            Add(box,M(T("Prosegui con la copia delle app e dei dati sincronizzati.",14,Soft),0,24));
            Add(box,M(Row(B("Backup iPhone",()=>Navigate(2),"backup",true),M(B("File e iCloud",()=>Navigate(6),"folder"),10)),0,12));
        }
        panel.Children.Clear();Add(panel,Box(box,White,28));
        if(after!=null&&!stopped&&r.Failed==0)after();
    }
    void StartCopy(List<Media> items){
        if(items.Count==0||phone==null)return;
        CopySelection(items,phone,prefs.OnlyNew,false,false,false);
    }
    async void FullTransfer(bool resume,bool onlyNew,bool direct,bool auto){
        if(busy||phone==null)return;
        var device=phone;
        guided=false;
        Begin("Scansione dei contenuti USB");
        try{
            var ct=source.Token;var failed=new List<string>();
            var result=await Task.Run(()=>Usb.Scan(device,ct,(count,path)=>Tick(count.ToString("N0")+" file rilevati",-1,"Lettura di "+path),failed));
            ct.ThrowIfCancellationRequested();
            library=result;issues=failed;scanned=result.Count>0;
            UpdateSelection();
            if(resume){
                var files=new HashSet<string>(Store.Get<Pending>(Catalog.Queue(device)).Files);
                result=result.Where(f=>files.Contains(Catalog.Source(f))).ToList();
                if(files.Count!=result.Count)failed.Add("Alcuni file della coda mancano o hanno cambiato data o dimensioni. Ripeti la scansione completa.");
            }
            if(result.Count==0)throw new IOException("Non ci sono file USB accessibili. Sblocca e autorizza il telefono, poi riprova.");
            End();CopySelection(result,device,onlyNew,direct,auto,resume);
        }catch(Exception e){
            if(busy)End();
            connectNote=e is OperationCanceledException?"Scansione interrotta.":e.Message;
            Navigate(7);NotifyResult(connectNote);
            if(!auto&&!(e is OperationCanceledException))Alert(connectNote);
        }
    }
    void CopySelection(List<Media> items,Phone device,bool onlyNew,bool direct,bool auto,bool resume){
        string dest=Catalog.Target(prefs,device);
        var config=prefs.At(dest);var missed=issues.ToArray();
        string queue=Catalog.Queue(device);
        var todo=new Pending{Device=device.Key,Destination=dest,Files=items.Select(Catalog.Source).ToList()};
        Action after=null;
        if(direct)after=()=>{
            if(!auto){DirectBackup(false);return;}
            ScheduledBackup(device);
        };
        RunJob("Copia da "+device.Label,auto?"USB automatico":"USB",dest,async (job,ct)=>{
            Store.Sub(dest);
            job.Index=new Catalog(dest);
            var remaining=new List<Media>();
            int i=0;
            foreach(var m in items){
                ct.ThrowIfCancellationRequested();job.Gate();
                Tick("Controllo dei file già copiati…",-1,(++i)+" / "+items.Count);
                if(!onlyNew||!job.Index.Existing(m,job,config.Verify,ct))remaining.Add(m);
            }
            long total=remaining.Sum(f=>Math.Max(0,f.Size));
            if(!resume)Store.Set(queue,todo);
            Store.Space(dest,total);
            foreach(string problem in missed)job.Error("Scansione: "+problem);
            long bytes=0;int errors=0;i=0;
            var speed=Stopwatch.StartNew();
            foreach(Media f in remaining){
                ct.ThrowIfCancellationRequested();job.Gate();
                Action<long> update=n=>{
                    long done=bytes+n;
                    double rate=done/Math.Max(0.1,speed.Elapsed.TotalSeconds);
                    string eta=rate>0&&total>done&&total/rate<86400?TimeSpan.FromSeconds((total-done)/rate).ToString(@"hh\:mm\:ss"):"—";
                    Tick(f.Name,total>0?(double)done/total:(double)i/remaining.Count,
                        (i+1)+" / "+remaining.Count+"    ·    "+Store.Size(done)+"    ·    "+Store.Size((long)rate)+"/s    ·    Tempo residuo "+eta);
                };
                update(0);
                try{
                    await Usb.Copy(f,config,job,ct,update);
                    job.Index.Add(Catalog.Source(f),job.LastPath,job.LastSha);errors=0;
                }catch(OperationCanceledException){throw;}
                catch(Exception e){
                    job.Error(f.Origin+"/"+f.Name+"   ·   "+e.Message);
                    if(++errors>=5)throw new IOException("Cinque errori consecutivi. Controlla cavo, telefono e spazio disponibile. File ancora da elaborare: "+(remaining.Count-i-1)+".");
                }
                bytes+=Math.Max(0,f.Size);i++;
            }
            if(job.R.Failed==0)Store.Set(queue,new Pending());
        },true,after);
    }
}
}
