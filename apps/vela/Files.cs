// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Threading;
using System.Threading.Tasks;
namespace Vela {
public partial class Ui {
    void ExtraFiles(){
        var buttons=new WrapPanel();
        Add(buttons,M(B("Scegli file sul PC",LocalSelection,"folder",true),0,0,9,6));
        Add(buttons,M(B("Foto di iCloud",()=>Process.Start("https://www.icloud.com/photos/"),"link"),0,0,9,6));
        Add(buttons,M(B("iCloud Drive",()=>Process.Start("https://www.icloud.com/iclouddrive/"),"link"),0,0,0,6));
        var intro=Stack(T("Importa da iCloud per Windows",18,Ink,true),
            M(T("In Esplora file, scarica gli originali con “Mantieni sempre in questo dispositivo”. Selezionali qui per creare una copia indipendente fuori da iCloud. Puoi anche scegliere file già scaricati dal sito Apple.",13.5,Soft),0,8,0,16),buttons);
        Add(panel,Box(intro));Add(panel,M(Destination(),0,14));
        Add(panel,M(T("Altri trasferimenti",18,Ink,true),0,20,0,12));
        string[][] rows={
            new[]{"doc","Documenti delle app via USB","In Dispositivi Apple apri iPhone, poi File. Scegli un’app compatibile, seleziona i documenti e premi Salva. Puoi usare la cartella indicata sopra.","Apri Apple"},
            new[]{"wifi","Contatti, audio, video, PDF e archivi","Esporta la lista da Contatti o usa Condividi nell’app d’origine. Salva in File, apri la sessione Wi-Fi e seleziona i documenti in Safari.","Ricevi file"},
            new[]{"backup","Messaggi, note, calendari e dati delle app","Archivia il backup locale o, per un backup non cifrato, esporta i file disponibili in base alla categoria. I database delle app possono richiedere software specifico.","Backup"}
        };
        for(int i=0;i<rows.Length;i++){
            int index=i;
            var r=rows[i];var g=Cols(0,-1,0);var icon=Tile(r[0],Blue,"#EAF1FF",38);
            Add(g,M(icon,0,0,13));Add(g,M(Stack(T(r[1],15,Ink,true),M(T(r[2],13,Soft),0,5)),0,0,14),1);
            Add(g,B(r[3],()=>{if(index==0)OpenApple();else Navigate(index);},index==0?"link":"arrow",false,true),2);
            Add(panel,M(Box(g,White,17),0,0,0,12));
        }
    }
    void LocalSelection(){
        var d=new Microsoft.Win32.OpenFileDialog{Multiselect=true,Title="Seleziona gli originali disponibili in Esplora file",Filter="Tutti i file|*.*",CheckFileExists=true};
        if(d.ShowDialog()!=true)return;
        var files=d.FileNames;
        if(!Confirm("Copiare "+files.Length+" file in questa destinazione?\n\n"+prefs.Folder+"\n\nI file selezionati devono essere disponibili sul PC. Verifica di aver scelto una destinazione esterna alla cartella sincronizzata."))return;
        RunJob("Importazione di file locali","File locali",prefs.Folder,(job,ct)=>Task.Run(()=>{
            job.Index=new Catalog(prefs.Folder);
            Store.Space(prefs.Folder,files.Sum(f=>new FileInfo(f).Length));
            for(int i=0;i<files.Length;i++){
                string file=files[i];ct.ThrowIfCancellationRequested();
                try{
                    var meta=new FileInfo(file);
                    var dir=Store.Dir(prefs,meta.Name,meta.LastWriteTime);
                    if(String.Equals(meta.DirectoryName,dir,StringComparison.OrdinalIgnoreCase))throw new IOException("Origine e destinazione coincidono.");
                    using(var input=File.OpenRead(file))
                    using(var sink=new Sink(prefs,job,dir,meta.Name,meta.LastWriteTime,input.Length)){
                        var buf=new byte[262144];int n;
                        while((n=input.Read(buf,0,buf.Length))>0){
                            ct.ThrowIfCancellationRequested();sink.Write(buf,n);
                            Tick(meta.Name,(i+(double)sink.Length/Math.Max(1,input.Length))/files.Length,(i+1)+" / "+files.Length);
                        }
                        sink.Commit(ct);job.Index.Add("",job.LastPath,job.LastSha);
                    }
                }catch(OperationCanceledException){throw;}catch(Exception e){job.Error(file+"  ·  "+e.Message);}
            }
        },ct));
    }
}
}
