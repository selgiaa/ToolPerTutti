// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Security.Cryptography.X509Certificates;
using System.Linq;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;

namespace Vela {
public partial class Ui {
    DispatcherTimer wifiTimer;
    void Wireless(){
        if(wifi!=null){WifiActive();return;}
        var options=Adapter.All();
        var nic=new ComboBox{ItemsSource=options,SelectedIndex=options.Count>0?0:-1,MaxDropDownHeight=150};
        X509Certificate2 chosen=null;
        var certLabel=T("Certificato temporaneo di Vela",13,Soft);
        var certPicker=B("Scegli certificato",()=>{
            using(var personal=new X509Store(StoreName.My,StoreLocation.CurrentUser)){
                personal.Open(OpenFlags.ReadOnly);
                var compatible=new X509Certificate2Collection();
                foreach(var c in personal.Certificates)if(c.HasPrivateKey&&c.NotAfter>DateTime.Now&&c.NotBefore<DateTime.Now)compatible.Add(c);
                if(compatible.Count==0){Alert("Non ci sono certificati personali con chiave privata disponibili.");return;}
                var results=X509Certificate2UI.SelectFromCollection(compatible,"Vela Pro","Scegli un certificato server già attendibile per l’IP selezionato.",X509SelectionFlag.SingleSelection);
                if(results.Count>0){chosen=results[0];certLabel.Text=chosen.GetNameInfo(X509NameType.SimpleName,false);}
            }
        },"lock",false,true);
        var activate=B("Avvia sessione",()=>{
            if(nic.SelectedItem==null)return;
            wifi=new Wifi((Adapter)nic.SelectedItem,prefs,chosen);
            WifiActive();
        },"wifi",true);
        activate.IsEnabled=options.Count>0;
        var inner=Stack(M(Row(Tile("wifi",Blue,"#EAF1FF",43),M(T("Collegamento locale",19,Ink,true),13)),0,0,0,20),
            T("1. Collega l’iPhone alla stessa rete del computer.",14,Ink,true),
            M(T("2. Scegli la rete del PC, avvia la sessione e inquadra il QR con Fotocamera.",14,Ink,true),0,11),
            M(T("3. Autorizza la richiesta qui, poi scegli i file in Safari.",14,Ink,true),0,11,0,20),
            Split(M(nic,0,0,12),activate));
        if(options.Count==0)Add(inner,M(Hint("Nessuna rete IPv4 privata trovata. Connettiti al Wi-Fi o al router con un cavo di rete e riprova.","help",true),0,12));
        Add(inner,M(Split(T("Se Windows lo chiede, consenti l’accesso solo su reti private.",12.5,Soft),B("Aggiorna",()=>Navigate(1),"refresh",false,true)),0,8));
        Add(inner,M(Split(certLabel,certPicker),0,10));
        Add(panel,Box(inner,White,23));
        Add(panel,M(Destination(),0,17));
        Add(panel,M(Hint("Connessione HTTPS con TLS 1.2 o successivo. Safari può rifiutare il certificato temporaneo. Se non riesci a verificarlo, seleziona un certificato attendibile per questo IP oppure usa USB.","lock",true),0,17));
        Add(panel,M(T("Puoi inviare foto, filmati e qualsiasi file selezionabile in Safari, inclusi PDF, archivi, contatti .vcf, calendari .ics e memo vocali salvati in File.",13,Soft),3,14,4));
    }
    void WifiActive(){
        panel.Children.Clear();var host=wifi;
        if(wifiTimer!=null)wifiTimer.Stop();
        Badge("Sessione attiva",true);
        var qr=new Image{Source=Qr.Image(host.Url),Width=205,Height=205};
        RenderOptions.SetBitmapScalingMode(qr,BitmapScalingMode.NearestNeighbor);
        var text=T("Inquadra il codice QR",20,Ink,true);
        var info=T("Apri Fotocamera su iPhone, inquadra il codice e tocca il collegamento. Poi autorizza la richiesta sul PC.",14,Soft);
        var approve=B("Autorizza",()=>host.Approve(),"check",true);
        var stop=B("Chiudi sessione",()=>EndWifi(false,true),"close");
        var copy=B("Copia link",()=>System.Windows.Clipboard.SetText(host.Url),"link",false,true);
        approve.Visibility=Visibility.Collapsed;
        var actions=new WrapPanel();Add(actions,M(approve,0,0,9,5));Add(actions,M(stop,0,0,0,5));
        var details=Stack(text,M(info,0,10,0,17),actions,copy);
        details.VerticalAlignment=VerticalAlignment.Center;
        var g=Cols(0,-1);Add(g,M(qr,0,0,20));Add(g,details,1);Add(panel,Box(g));
        var statusLine=T("In attesa di file…",14,Ink,true);statusLine.TextTrimming=TextTrimming.CharacterEllipsis;statusLine.TextWrapping=TextWrapping.NoWrap;
        var summary=T(host.Job.Summary(),13,Soft);
        var bar=new ProgressBar{Maximum=1};
        Add(panel,M(Box(Stack(statusLine,M(bar,0,13,0,10),summary)),0,16));
        Add(panel,M(Destination(false),0,16));
        Add(panel,M(Hint("HTTPS • Confronta il codice e verifica il certificato prima di autorizzare. Scadenza dopo 15 minuti di inattività. Impronta SHA-256\n"+host.Fingerprint,"lock",false),0,16));
        host.Changed=(msg,n)=>shell.Dispatcher.BeginInvoke((Action)(()=>{if(host==wifi){statusLine.Text=msg;bar.Value=n;summary.Text=host.Job.Summary();}}));
        wifiTimer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(650)};
        wifiTimer.Tick+=(s,e)=>{
            if(host!=wifi)return;
            if(host.Expired){EndWifi(true,true);return;}
            if(host.Peer!=""){
                text.Text="Telefono autorizzato";info.Text=host.Peer+"   ·   Scegli i file su iPhone e tocca “Invia al PC”.";
                approve.Visibility=copy.Visibility=Visibility.Collapsed;
                if(g.Children.Contains(qr)){
                    g.Children.Remove(qr);var tile=Tile("check",Mint,"#DCFAEF",90);
                    Add(g,M(tile,32,28,44,28));
                }
            }else if(host.Request!=""){
                text.Text="Codice  "+host.Url.Substring(host.Url.Length-6).ToUpperInvariant();info.Text="Richiesta da "+host.Request+". Autorizza solo se il codice in Safari coincide.";
                approve.Visibility=Visibility.Visible;copy.Visibility=Visibility.Collapsed;
            }
            summary.Text=host.Job.Summary();
        };wifiTimer.Start();
    }
    void EndWifi(bool expired,bool render){
        if(wifiTimer!=null)wifiTimer.Stop();
        var host=wifi;if(host==null)return;wifi=null;
        host.Dispose();var job=host.Job;
        if(job.R.Copied+job.R.Failed+job.R.Skipped>0){
            try{job.Finish(false);NotifyResult(job.Summary());}catch(Exception e){Alert(e.Message);}
        }else try{File.Delete(job.R.Log);}catch{}
        if(render){Navigate(1);panel.Children.Insert(0,M(Hint((expired?"Sessione scaduta. ":"Sessione chiusa. ")+job.Summary(),"history"),0,0,0,12));}
    }
    string extra="";
    List<Backup> backups=new List<Backup>();
    void Backups(){
        var apple=B("Dispositivi Apple",OpenApple,"link",true);
        var line=Split(Stack(T("Crea un backup locale",18,Ink,true),M(T("Tramite l’app ufficiale per Windows",13,Soft),0,4)),apple);
        var block=Stack(line,M(T("1. Collega e autorizza l’iPhone. In Dispositivi Apple seleziona l’iPhone e apri Generali.",13.5,Soft),0,19),
            M(T("2. Seleziona il backup di tutti i dati sul PC. Attiva la codifica locale per includere anche Salute, password e reti Wi-Fi. Conserva la password.",13.5,Soft),0,9),
            M(T("3. Premi “Esegui backup adesso”. Quando ha finito, torna qui e aggiorna l’elenco.",13.5,Soft),0,9));
        Add(panel,Box(block));
        var links=Row(B("Scegli cartella",()=>{string p=Choose(extra);if(p!=null){extra=p;Navigate(2);}},"folder",false,true),M(B("Aggiorna",()=>Navigate(2),"refresh",false,true),6));
        Add(panel,M(Split(T("Backup sul PC",18,Ink,true),links),0,16,0,10));
        var results=Stack();Add(panel,results);
        Add(panel,M(Destination(),0,16));
        if(!string.IsNullOrEmpty(prefs.BackupTool)){
            var wireless=Check("Tramite Wi-Fi già abbinato",false);
            Add(panel,M(Box(Stack(Split(T("Backup diretto opzionale",16,Ink,true),B("Avvia backup",()=>DirectBackup(wireless.IsChecked==true),"backup")),wireless,
                M(T("Usa idevicebackup2 e le impostazioni di cifratura già presenti sul dispositivo. Collega un solo iPhone e chiudi Dispositivi Apple.",13,Soft),0,8))),0,16));
        }
        Add(panel,M(Hint("I contenuti già sincronizzati in iCloud possono essere esclusi. Face ID, Apple Pay e altri dati protetti non vengono copiati. Il ripristino si esegue in Dispositivi Apple.","backup"),0,16));
        LoadBackups(results);
    }
    async void LoadBackups(StackPanel results){
        Add(results,Box(T("Ricerca delle copie locali…",14,Soft)));
        if(!preview)backups=await Task.Run(()=>Backup.Find(extra));
        results.Children.Clear();
        if(backups.Count==0)Add(results,Box(Stack(T("Nessun backup trovato",15,Ink,true),M(T("Vela controlla le cartelle MobileSync di Apple e iTunes. Per un disco esterno seleziona la cartella che contiene Manifest.db.",13,Soft),0,5))));
        foreach(var record in backups){
            var b=record;
            var archive=B("Archivia copia",()=>{
                if(!Confirm("Copiare l’intero backup nella destinazione scelta? Attendi che Dispositivi Apple abbia terminato. Non avviare altre operazioni sul backup durante la copia."))return;
                string dest=Path.Combine(prefs.Folder,"Backup",DateTime.Now.ToString("yyyyMMdd-HHmmss"),new DirectoryInfo(b.Folder).Name);
                RunJob("Archiviazione del backup","Archivio Apple",dest,(job,ct)=>Task.Run(()=>b.Archive(prefs,job,ct,(a,p)=>Tick(a,p)),ct));
            },"copy");
            archive.IsEnabled=b.Finished;
            var export=B("Esporta dati",()=>ExportDialog(b),"doc",true);export.IsEnabled=b.Plain&&b.Finished;
            var buttons=new WrapPanel();Add(buttons,M(archive,0,0,9,5));Add(buttons,M(export,0,0,9,5));Add(buttons,M(B("Apri cartella",()=>ShowPath(b.Folder),"folder",false,true),0,0,0,5));
            var card=Stack(T(b.Title,15,Ink,true),M(T(b.Folder,12,Soft),0,5,0,12),buttons);
            if(!b.Finished||!b.Plain)Add(card,M(T(!b.Finished?"Attendi il completamento e aggiorna. Stato del backup non confermato.":"L’archivio può essere copiato per intero. L’esportazione dei singoli file richiede un indice non cifrato.",12.5,Soft),0,7));
            Add(results,M(Box(card),0,0,0,8));
        }
    }
    void DirectBackup(bool network){
        if(!ToolReady()){Alert("Il programma è cambiato o non è disponibile. Selezionalo di nuovo in Impostazioni.");return;}
        if(!Confirm("Avviare il programma esterno idevicebackup2 per un nuovo backup completo? Collegare un solo iPhone. Il programma può creare una copia non cifrata se la codifica sul dispositivo non è attiva. Attendi il termine prima di chiudere Vela.\n\n"+prefs.BackupTool))return;
        extra=Path.Combine(prefs.Folder,"Backup",DateTime.Now.ToString("yyyyMMdd-HHmmss"));
        RunJob("Backup tramite libimobiledevice","Backup diretto",extra,(job,ct)=>Task.Run(()=>Backup.Direct(prefs.BackupTool,network,job,(a,p)=>Tick(a,p))),false);
    }
    void ExportDialog(Backup backup){
        var choices=Backup.Groups.Select(g=>Check(g,false)).ToArray();
        var grid=new UniformGrid{Columns=2};
        foreach(var c in choices)Add(grid,M(c,0,8,4,8));
        var box=Stack(T("Esporta dal backup",19,Ink,true),M(T(backup.Title,13,Soft),0,6,0,18),grid,M(Hint("I file esportati sono in chiaro. Vela copia i dati disponibili nei formati nativi e prova anche a creare Contatti.vcf e Messaggi.csv. Alcuni testi o allegati potrebbero mancare.","lock",true),0,16));
        var actions=Row(B("Annulla",()=>Navigate(2)),M(B("Seleziona tutto",()=>{foreach(var c in choices)c.IsChecked=true;}),9),M(B("Esporta",()=>{
            var groups=choices.Where(c=>c.IsChecked==true).Select(c=>(string)c.Content).ToList();
            if(groups.Count==0){Alert("Seleziona almeno una categoria.");return;}
            string folder=Path.Combine(prefs.Folder,"Esportazioni",DateTime.Now.ToString("yyyyMMdd-HHmmss"));
            RunJob("Esportazione dei dati","Esportazione",folder,(job,ct)=>Task.Run(()=>backup.Export(groups,prefs,job,ct,(a,p)=>Tick(a,p)),ct));
        },"copy",true),9));
        Add(box,M(actions,0,20));panel.Children.Clear();Add(panel,Box(box));Add(panel,M(Destination(false),0,16));
    }
    void History(){
        var records=preview?new List<Record>():Store.Get<List<Record>>("cronologia.json");
        if(records.Count==0){
            var icon=Tile("history",Blue,"#E9F1FF",58);icon.HorizontalAlignment=HorizontalAlignment.Center;
            var w=Stack(icon,M(T("Ancora nessun trasferimento",20,Ink,true),0,16,0,6),T("Le copie e i rapporti di verifica compariranno qui.",14,Soft),M(B("Importa da iPhone",()=>Navigate(0),"phone",true),0,22));
            foreach(FrameworkElement el in w.Children)el.HorizontalAlignment=HorizontalAlignment.Center;
            Add(panel,Box(w,White,48));return;
        }
        Add(panel,M(Split(T(records.Count+" operazioni recenti",15,Ink,true),B("Apri rapporti",()=>ShowPath(Path.Combine(Store.Home,"Rapporti")),"folder")),0,0,0,15));
        foreach(var r in records){
            var h=r;
            var top=Split(T(h.Kind+"  ·  "+h.When,15,Ink,true),T(h.Status,13,h.Status=="Completato"?Mint:Red,true));
            var actions=Row(B("Verifica",()=>RunJob("Verifica SHA-256","Verifica",h.Folder,(job,ct)=>Task.Run(()=>Catalog.CheckReport(h,job,ct,(a,p)=>Tick(a,p)),ct)),"backup",false,true),B("Rapporto",()=>ShowPath(h.Log),"doc",false,true),B("Cartella",()=>ShowPath(h.Folder),"folder",false,true));
            var detail=T(h.Copied+" copiati    ·    "+h.Skipped+" presenti    ·    "+h.Failed+" errori    ·    "+Store.Size(h.Bytes),13,Soft);
            Add(panel,M(Box(Stack(top,M(T(h.Folder,12.5,Soft),0,6,0,4),Split(detail,actions))),0,0,0,12));
        }
    }
    void Settings(){
        Add(panel,Destination());MoreSettings();
        var layout=new ComboBox{ItemsSource=new[]{"Tipo di file e anno-mese","Solo tipo di file","Solo anno-mese","Tutti nella stessa cartella"},SelectedIndex=prefs.Layout};
        layout.SelectionChanged+=(s,e)=>{prefs.Layout=layout.SelectedIndex;Save();};
        var dup=Check("Salta i duplicati verificati, anche con nomi diversi via USB",prefs.Dedupe);
        var verify=Check("Verifica ogni file copiato con SHA-256",prefs.Verify);
        dup.Click+=(s,e)=>{prefs.Dedupe=dup.IsChecked==true;Save();};
        verify.Click+=(s,e)=>{prefs.Verify=verify.IsChecked==true;Save();};
        var card=Stack(T("Organizzazione delle copie",17,Ink,true),M(T("USB e Wi-Fi  ·  Si usa la data di modifica fornita dall’origine.",13,Soft),0,6,0,13),layout,M(dup,0,21),M(T("Vela non sovrascrive i file. Per le omonimie aggiunge un numero.",12.5,Soft),29,5),M(verify,0,18),M(T("Rilegge la copia sul disco e la confronta con i dati ricevuti.",12.5,Soft),29,5));
        Add(panel,M(Box(card),0,16));
        var opt=Stack(T("Backup diretto con libimobiledevice",16,Ink,true),M(T("Facoltativo. Se hai già una versione affidabile di idevicebackup2 per Windows, selezionala qui per abilitare il backup diretto. Per il percorso guidato basta Dispositivi Apple.",13,Soft),0,7,0,12));
        if(!String.IsNullOrWhiteSpace(prefs.BackupTool))Add(opt,M(T(prefs.BackupTool,12,Soft),0,0,0,10));
        var btn=B("Scegli programma",()=>{
            var dialog=new Microsoft.Win32.OpenFileDialog{Title="Seleziona idevicebackup2.exe",Filter="libimobiledevice|idevicebackup2.exe",CheckFileExists=true};
            if(dialog.ShowDialog()!=true)return;
            if(!Path.GetFileName(dialog.FileName).Equals("idevicebackup2.exe",StringComparison.OrdinalIgnoreCase)||new Uri(dialog.FileName).IsUnc){Alert("Seleziona idevicebackup2.exe su un disco locale.");return;}
            prefs.BackupTool=dialog.FileName;prefs.ToolHash=Store.Digest(dialog.FileName,CancellationToken.None);Save();Navigate(4);
        },"folder");
        Add(opt,Row(btn,M(B("Disattiva",()=>{prefs.BackupTool="";prefs.ToolHash="";if(prefs.AutoBackup){prefs.AutoBackup=prefs.Daily=prefs.OnConnect=false;prefs.AutoDevice="";}Save();Navigate(4);},"",false,true),8)));
        Add(panel,M(Box(opt),0,16));
        Add(panel,M(T("Vela 2.0 Pro beta 1   ·   Le preferenze si salvano automaticamente. I rapporti locali includono percorsi, esiti e impronte SHA-256.",12.5,Soft),1,15));
    }
    void Guide(){
        string[][] tips={
            new[]{"transfer","Come usare Trasferisci tutto","Da Panoramica scegli la destinazione e avvia la procedura. La prima fase importa ciò che Windows vede via USB. Prosegui con Backup iPhone per i dati delle app e File e iCloud per quelli sincronizzati altrove. Se una copia si interrompe, torna in Panoramica e usa Riprendi con lo stesso telefono e la stessa destinazione."},
            new[]{"phone","Foto e video tramite USB","Usa un cavo dati Lightning o USB-C adatto all’iPhone. Sbloccalo, autorizza il PC e avvia la scansione. Se manca il dispositivo, installa o aggiorna Dispositivi Apple e prova un’altra porta. Scarica sul telefono gli originali di Foto di iCloud prima di importarli."},
            new[]{"wifi","File, memo vocali, contatti e altri contenuti","Inquadra il QR HTTPS e confronta il codice in Safari con quello sul PC. Se il certificato non è verificabile usa USB oppure un certificato già riconosciuto dall’iPhone. Per inviare da un’altra app, condividi prima in File, poi seleziona Sfoglia i file. Puoi anche esportare una lista da Contatti in formato vCard."},
            new[]{"list","Rubrica e chat","Apri un VCF o un CSV prodotto da Vela per cercare un contatto o un messaggio. Per WhatsApp scegli una conversazione esportata come TXT o ZIP con gli allegati. Le copie esportate restano in chiaro nella destinazione."},
            new[]{"refresh","Copie automatiche","In Automazioni scegli il dispositivo, il tipo di copia e l’orario. Le regole funzionano con un solo telefono connesso e Vela aperta e sbloccata. Per i backup iOS automatici configura anche idevicebackup2."},
            new[]{"doc","Documenti delle app tramite USB","In Dispositivi Apple seleziona il telefono e apri File. Seleziona un’app compatibile, i documenti da trasferire e Salva. Le app decidono quali contenuti rendere accessibili."},
            new[]{"backup","App, messaggi, Salute e impostazioni","Per conservare i dati ripristinabili usa Backup iPhone e la codifica locale di Apple. Conserva la password. Un archivio cifrato rimane cifrato. Per iCloud usa gli strumenti di esportazione del servizio. Vela non modifica l’iPhone e non esegue ripristini."},
            new[]{"history","Come verificare o riprovare una copia","Apri Cronologia e leggi il rapporto. Una copia interrotta lascia i file completati. Ripeti la selezione con il controllo duplicati attivo. Per USB vengono confrontate anche le impronte già indicizzate nella stessa destinazione. Per i file provenienti da Internet controlla sempre l’origine prima di aprirli."}
        };
        foreach(var tip in tips){
            var g=Cols(0,-1);
            var icon=Tile(tip[0],Blue,"#EAF2FF");icon.VerticalAlignment=VerticalAlignment.Top;
            Add(g,M(icon,0,0,14));Add(g,Stack(T(tip[1],16,Ink,true),M(T(tip[2],13.5,Soft),0,6)),1);Add(panel,M(Box(g),0,0,0,13));
        }
        Add(panel,M(T("© 2026 ToolPerTutti contributors  ·  Vela 2.0 Pro beta 1. Software libero, modificabile e ridistribuibile secondo GNU GPL versione 3. Senza garanzia. Consulta LICENSE.txt nel pacchetto.",13,Soft),0,3,0,14));
        Add(panel,Row(B("Dispositivi Apple",OpenApple,"link",true),M(B("Guida Apple",()=>Process.Start("https://support.apple.com/it-it/108771"),"link"),9)));
    }
}
}
