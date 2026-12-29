// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace Vela {
public sealed class LineItem {
    public string Name,Details,Raw;
    public override string ToString(){return Name+"   ·   "+Details.Replace("\r"," ").Replace("\n"," ");}
}
public sealed class ContentBook {
    public List<LineItem> Rows=new List<LineItem>();
    public string Source,FileType;
    public static IEnumerable<string[]> CsvRows(string text){
        var cell=new StringBuilder();var row=new List<string>();bool quoted=false;
        for(int i=0;i<text.Length;i++){
            char c=text[i];
            if(c=='"'){
                if(quoted&&i+1<text.Length&&text[i+1]=='"'){cell.Append('"');i++;}
                else quoted=!quoted;
            }else if(!quoted&&(c==';'||c=='\n')){
                row.Add(cell.ToString().TrimEnd('\r'));cell.Clear();
                if(c=='\n'){yield return row.ToArray();row.Clear();}
            }else cell.Append(c);
        }
        if(row.Count!=0||cell.Length!=0){row.Add(cell.ToString());yield return row.ToArray();}
    }
    public static ContentBook Read(string file){
        var info=new FileInfo(file);
        if(info.Length>100*1024*1024)throw new IOException("Per l’anteprima scegli un file di testo inferiore a 100 MB.");
        var doc=new ContentBook{Source=file,FileType=info.Extension.ToLowerInvariant()};
        string s=File.ReadAllText(file);
        if(doc.FileType==".vcf"){
            foreach(Match m in Regex.Matches(s,@"(?ims)^BEGIN:VCARD.*?^END:VCARD")){
                string name="Contatto";var fields=new List<string>();
                foreach(string l in Regex.Replace(m.Value,@"\r?\n[ \t]","").Split('\n')){
                    int k=l.IndexOf(':');if(k<=0)continue;
                    var key=l.Substring(0,k).Split(';')[0].Split('.').Last().ToUpperInvariant();
                    string value=l.Substring(k+1).Trim().Replace("\\,",",").Replace("\\;",";").Replace("\\n","\n");
                    if(key=="FN")name=value;else if(key=="TEL"||key=="EMAIL"||key=="ORG"||key=="ADR")fields.Add(value);
                }
                doc.Rows.Add(new LineItem{Name=name,Details=String.Join("\n",fields),Raw=m.Value});
            }
        }else if(doc.FileType==".csv"){
            bool first=true;
            foreach(var r in CsvRows(s)){
                if(first){first=false;continue;}
                if(r.Length==5)doc.Rows.Add(new LineItem{Name=r[2]+"  ·  "+r[1],Details=r[0]+"  ·  "+r[3]+"\n"+r[4]});
                else if(r.Length>=2)doc.Rows.Add(new LineItem{Name=r[0],Details=String.Join("\n",r.Skip(1))});
            }
        }else{
            var marker=new Regex(@"^[\s\u200e\u200f]*\[?(\d{1,4}[/.-]\d{1,2}[/.-]\d{1,4}[, ]+[\d:.]+(?:\s*[AP]M)?)\]?\s*(?:-\s*)?([^:\r\n]{1,100}):\s?(.*)$",RegexOptions.IgnoreCase);
            LineItem last=null;var buffer=new StringBuilder();
            foreach(string l in s.Replace("\r","").Split('\n')){
                Match m=marker.Match(l);
                if(m.Success||last==null){
                    if(last!=null)last.Details=buffer.ToString();
                    last=new LineItem{Name=m.Success?m.Groups[2].Value+"  ·  "+m.Groups[1].Value:"Testo"};
                    doc.Rows.Add(last);buffer.Clear();buffer.Append(m.Success?m.Groups[3].Value:l);
                }else buffer.AppendLine().Append(l);
            }
            if(last!=null)last.Details=buffer.ToString();
        }
        if(doc.Rows.Count==0)throw new IOException("Nessuna voce riconosciuta in questo formato.");
        return doc;
    }
    public static string Unpack(string zipPath,Prefs prefs,Batch job,CancellationToken ct,Action<string,double> progress){
        using(var archive=ZipFile.OpenRead(zipPath)){
            if(archive.Entries.Count>25000)throw new IOException("Archivio troppo grande. Seleziona un’esportazione alla volta.");
            var files=archive.Entries.Where(x=>!String.IsNullOrEmpty(x.Name)).ToList();
            var text=files.Where(x=>x.Name.EndsWith(".txt",StringComparison.OrdinalIgnoreCase)).OrderByDescending(x=>x.Name.Equals("_chat.txt",StringComparison.OrdinalIgnoreCase)).ThenByDescending(x=>x.Length).FirstOrDefault();
            if(text==null)throw new IOException("Nessuna chat TXT trovata nell’archivio.");
            long total=files.Sum(x=>x.Length);
            if(total>32L*1024*1024*1024)throw new IOException("Archivio oltre il limite di 32 GB.");
            var root=Store.Sub(job.R.Folder);var media=Store.Sub(root,"Allegati");Store.Space(root,total);
            string chat="";int i=0;var buffer=new byte[131072];
            foreach(var entry in files){
                ct.ThrowIfCancellationRequested();progress(entry.Name,(double)i++/files.Count);
                string name=entry==text?"Conversazione.txt":Store.SafeFile(entry.Name);
                using(var input=entry.Open())
                using(var sink=new Sink(prefs,job,entry==text?root:media,name,entry.LastWriteTime.LocalDateTime,entry.Length)){
                    int n;while((n=input.Read(buffer,0,buffer.Length))>0){ct.ThrowIfCancellationRequested();sink.Write(buffer,n);}
                    sink.Commit(ct);if(entry==text)chat=job.LastPath;
                }
            }
            return chat;
        }
    }
    public static void Export(List<LineItem> items,bool contacts,Prefs prefs,Batch job,CancellationToken ct){
        var root=Store.Sub(job.R.Folder);
        using(var sink=new Sink(prefs,job,root,contacts?"Selezione.vcf":"Selezione.txt",DateTime.Now,-1)){
            foreach(var r in items){
                ct.ThrowIfCancellationRequested();
                byte[] b=Encoding.UTF8.GetBytes((contacts?r.Raw:r.Name+"\r\n"+r.Details+"\r\n")+"\r\n");sink.Write(b,b.Length);
            }
            sink.Commit(ct);
        }
    }
}
public partial class Ui {
    ContentBook book;
    void People(){
        var row=new WrapPanel();
        Add(row,M(B("Apri rubrica o chat",OpenBook,"folder",true),0,0,10,5));
        Add(row,M(B("Importa WhatsApp",WhatsApp,"doc"),0,0,10,5));
        Add(row,M(B("Esporta da backup",()=>Navigate(2),"backup",false,true),0,0,0,5));
        if(book==null){
            Add(panel,Box(Stack(T("Apri una copia locale",18,Ink,true),M(T("Scegli una rubrica VCF, un CSV prodotto da Vela o una chat TXT. Importa anche gli ZIP di WhatsApp con gli allegati.",14,Soft),0,8,0,18),row)));
            Add(panel,M(Destination(),0,16));
            Add(panel,M(Hint("In WhatsApp esporta una conversazione e includi i media se li desideri. Salva il file ZIP o TXT, poi trasferiscilo sul PC. Il contenuto resta in chiaro nella destinazione. L’importazione non ripristina le chat su iPhone.","lock",true),0,16));
            Add(panel,M(Box(Stack(T("Dati dei backup Apple",16,Ink,true),M(T("Nella sezione Backup iPhone scegli Esporta dati su una copia non cifrata. Vela conserva i file nativi e, dove possibile, produce Contatti.vcf, Messaggi.csv, Calendario.csv e Anteprime note.csv. Aprili qui per effettuare ricerche.",13.5,Soft),0,7))),0,16));
            return;
        }
        var doc=book;
        var filter=new TextBox{FontSize=14,Padding=new Thickness(10,8,10,8),ToolTip="Cerca nome, recapito o testo"};
        var list=new ListBox{Height=302,FontSize=14,BorderBrush=Color(Line),Background=Color(White),Foreground=Color(Ink),Padding=new Thickness(5)};
        ScrollViewer.SetHorizontalScrollBarVisibility(list,ScrollBarVisibility.Disabled);
        VirtualizingStackPanel.SetIsVirtualizing(list,true);
        var name=T("",16,Ink,true);var detail=new TextBox{IsReadOnly=true,TextWrapping=TextWrapping.Wrap,BorderThickness=new Thickness(0),Background=Color(White),Foreground=Color(Soft),FontSize=14,Height=220,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        var counter=T("",13,Soft);
        List<LineItem> hits=doc.Rows;
        list.SelectionChanged+=(s,e)=>{var item=list.SelectedItem as LineItem;name.Text=item==null?"":item.Name;detail.Text=item==null?"":item.Details;};
        Action apply=()=>{
            var term=filter.Text.Trim();hits=term.Length==0?doc.Rows:doc.Rows.Where(r=>r.Name.IndexOf(term,StringComparison.OrdinalIgnoreCase)>=0||r.Details.IndexOf(term,StringComparison.OrdinalIgnoreCase)>=0).ToList();
            list.ItemsSource=hits;counter.Text=hits.Count.ToString("N0")+" risultati";list.SelectedIndex=hits.Count>0?0:-1;
        };
        filter.TextChanged+=(s,e)=>apply();apply();
        var bodyGrid=Cols(-1,-1);Add(bodyGrid,M(list,0,0,7));Add(bodyGrid,M(Box(Stack(name,M(detail,0,12))),7),1);
        var save=B("Esporta risultati",()=>{
            if(hits.Count==0)return;
            var rows=hits;
            RunJob("Esportazione locale","Rubrica e chat",Path.Combine(prefs.Folder,"Selezioni"),(job,ct)=>Task.Run(()=>ContentBook.Export(rows,doc.FileType==".vcf",prefs,job,ct),ct));
        },"copy",true);
        Add(panel,row);
        Add(panel,M(Split(T(Path.GetFileName(doc.Source),16,Ink,true),B("Chiudi documento",()=>{book=null;Navigate(9);},"close",false,true)),0,10));
        Add(panel,M(T("Cerca per nome, recapito o testo",13,Soft),0,4,0,6));Add(panel,filter);Add(panel,M(bodyGrid,0,12));
        Add(panel,M(Split(counter,Row(B("Cartella e allegati",()=>ShowPath(Path.GetDirectoryName(doc.Source)),"folder"),M(save,10))),0,14));
    }
    async void ReadDocument(string file){
        if(busy)return;
        Begin("Lettura del documento",false);
        try{book=await Task.Run(()=>ContentBook.Read(file));}
        catch(Exception e){Alert(e.Message);}
        finally{End();Navigate(9);}
    }
    void OpenBook(){
        var d=new Microsoft.Win32.OpenFileDialog{Title="Apri un documento",Filter="Contatti, messaggi, chat|*.vcf;*.csv;*.txt"};
        if(Directory.Exists(prefs.Folder))d.InitialDirectory=prefs.Folder;
        if(d.ShowDialog()==true)ReadDocument(d.FileName);
    }
    void WhatsApp(){
        var d=new Microsoft.Win32.OpenFileDialog{Title="Apri una chat esportata",Filter="WhatsApp|*.txt;*.zip"};
        if(Directory.Exists(prefs.Folder))d.InitialDirectory=prefs.Folder;
        if(d.ShowDialog()!=true)return;
        if(Path.GetExtension(d.FileName).ToLowerInvariant()==".txt"){ReadDocument(d.FileName);return;}
        string folder=Path.Combine(prefs.Folder,"WhatsApp",DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N").Substring(0,5));
        if(!Confirm("Copiare la conversazione e i suoi allegati in chiaro in questa cartella?\n"+folder))return;
        string chat="";
        RunJob("Importazione di WhatsApp","WhatsApp",folder,(job,ct)=>Task.Run(()=>{chat=ContentBook.Unpack(d.FileName,prefs,job,ct,(a,p)=>Tick(a,p));},ct),true,()=>ReadDocument(chat));
    }
}
}
