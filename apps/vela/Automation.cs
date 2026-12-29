// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Threading;
using System.Threading.Tasks;
using System.Linq;
using System.Globalization;
using System.Text.RegularExpressions;
namespace Vela {
public partial class Ui {
    bool ToolReady(){
        try{return File.Exists(prefs.BackupTool)&&Path.GetFileName(prefs.BackupTool).Equals("idevicebackup2.exe",StringComparison.OrdinalIgnoreCase)&&prefs.ToolHash==Store.Digest(prefs.BackupTool,CancellationToken.None);}catch{return false;}
    }
    static string DeviceId(Phone device){
        if(device==null)return "";
        var m=Regex.Match(device.Id,@"(?i)(?:#|\\)([0-9a-f]{8}-[0-9a-f]{16}|[0-9a-f]{40})(?:#|\\|$)");
        return m.Success?m.Groups[1].Value:"";
    }
    void Plans(){
        bool linked=phone!=null;
        Add(panel,Box(Stack(T(linked?phone.Label:"Collega un iPhone per attivare un piano",18,Ink,true),M(T("Le automazioni funzionano quando Vela è aperta e sbloccata. Lascia il PC acceso e l’iPhone collegato e autorizzato. Il piano si applica al dispositivo selezionato e alla destinazione salvata.",13.5,Soft),0,8))));
        bool current=linked&&prefs.AutoDevice==phone.Key;
        var connect=Check("All’apertura di Vela o al collegamento USB",current&&prefs.OnConnect);
        var daily=Check("Ogni giorno dalle",current&&prefs.Daily);
        var time=new TextBox{Text=prefs.AutoTime,MaxLength=5,Width=86,FontSize=15,Padding=new Thickness(10,6,10,6),ToolTip="Ora locale, formato 24 ore"};
        var type=new ComboBox{ItemsSource=new[]{"Solo file multimediali nuovi o modificati","Backup incrementale iOS tramite idevicebackup2"},SelectedIndex=current&&prefs.AutoBackup?1:0};
        var details=T("",13,Soft);
        Action update=()=>details.Text=type.SelectedIndex==0?"Vela salta le copie completate che risultano ancora valide. Le eliminazioni sull’iPhone non vengono propagate al PC.":"Richiede idevicebackup2 configurato e un iPhone identificabile. Il backup aggiorna una cartella dedicata e può essere non cifrato se la codifica locale del telefono è disattivata. Conserva anche copie archiviate.";
        type.SelectionChanged+=(s,e)=>update();update();
        var save=B("Salva piano",()=>{
            DateTime parsed;
            if(!DateTime.TryParseExact(time.Text.Trim(),"HH:mm",CultureInfo.InvariantCulture,DateTimeStyles.None,out parsed)){Alert("Inserisci un orario valido come 20:30.");return;}
            if(connect.IsChecked!=true&&daily.IsChecked!=true){Alert("Scegli quando avviare la copia.");return;}
            if(phone==null)return;
            bool direct=type.SelectedIndex==1;
            if(direct&&(!ToolReady()||DeviceId(phone)=="")){Alert("Serve idevicebackup2 in Impostazioni e l’identificativo USB del dispositivo deve essere disponibile. Puoi usare la copia dei file multimediali.");return;}
            string target=Catalog.Target(prefs,phone);
            if(!Confirm("Autorizzare le copie automatiche di "+phone.Label+" in "+target+"?"+(direct?" L’archivio può contenere dati non cifrati.":"")+" Il nuovo piano sostituisce quello precedente."))return;
            prefs.OnConnect=connect.IsChecked==true;prefs.Daily=daily.IsChecked==true;prefs.AutoBackup=direct;
            prefs.AutoTime=time.Text.Trim();prefs.AutoDevice=phone.Key;prefs.AutoFolder=target;
            prefs.LastRun=DateTime.Today.ToString("yyyyMMdd");lastConnected=phone.Key;Save();Navigate(10);
        },"check",true);save.IsEnabled=linked;
        var off=B("Disattiva",()=>{prefs.OnConnect=prefs.Daily=prefs.AutoBackup=false;prefs.AutoDevice="";Save();Navigate(10);});off.IsEnabled=prefs.OnConnect||prefs.Daily;
        Add(panel,M(Box(Stack(T("Attivazione",17,Ink,true),M(connect,0,15),M(Row(daily,M(time,10)),0,10),M(T("Tipo di copia",15,Ink,true),0,19,0,8),type,M(details,0,9),M(Row(save,M(off,10)),0,20))),0,16));
        if(prefs.OnConnect||prefs.Daily)Add(panel,M(Hint("Piano salvato   ·   "+prefs.AutoDevice+"   ·   "+(prefs.OnConnect?"Al collegamento   ":"")+(prefs.Daily?"Ogni giorno dalle "+prefs.AutoTime:"")+"\n"+prefs.AutoFolder,"history"),0,15));
        Add(panel,M(Destination(),0,15));
        Add(panel,M(T("Il primo avvio automatico è previsto al prossimo collegamento o dal giorno successivo. Cambiando destinazione, salva di nuovo il piano.",13,Soft),0,13));
    }
    public static bool Due(Prefs cfg,string id,string previous,DateTime now){
        if(id==""||id!=cfg.AutoDevice)return false;
        return (cfg.OnConnect&&previous!=id)||(cfg.Daily&&cfg.LastRun!=now.ToString("yyyyMMdd")&&String.CompareOrdinal(now.ToString("HH:mm",CultureInfo.InvariantCulture),cfg.AutoTime)>=0);
    }
    void Schedule(){
        if(busy||wifi!=null||preview||finding||modal||guided||!window.IsEnabled||!window.IsVisible||prefs.AutoDevice=="")return;
        if(!phones.Any(p=>p.Key==prefs.AutoDevice)){lastConnected="";return;}
        if(phone==null||phone.Key!=prefs.AutoDevice||phones.Count!=1||!String.Equals(prefs.AutoFolder,Catalog.Target(prefs,phone),StringComparison.OrdinalIgnoreCase))return;
        bool due=Due(prefs,phone.Key,lastConnected,DateTime.Now);
        lastConnected=phone.Key;
        if(!due)return;
        prefs.LastRun=DateTime.Now.ToString("yyyyMMdd");Save();Navigate(7);
        if(prefs.AutoBackup)ScheduledBackup(phone);else FullTransfer(false,true,false,true);
    }
    void ScheduledBackup(Phone device){
        string id=DeviceId(device);
        if(!ToolReady()||device.Key!=prefs.AutoDevice||phones.Count!=1||id==""){NotifyResult("Backup sospeso. Verifica programma e iPhone in Automazioni.");return;}
        string folder=Path.Combine(prefs.AutoFolder,"Backup automatico");extra=folder;
        RunJob("Backup incrementale iOS","Backup automatico",folder,(job,ct)=>Task.Run(()=>Backup.Direct(prefs.BackupTool,false,job,(a,p)=>Tick(a,p),id)),false);
    }
}
}
