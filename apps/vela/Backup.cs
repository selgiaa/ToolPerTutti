// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Xml;
using System.Text;
using System.Text.RegularExpressions;
using System.Linq;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using System.Diagnostics;

namespace Vela {
// Lettura delle sole chiavi scalari di primo livello dei plist.
static class Plist {
    public static string Read(string path,string key){
        try{
            if(new FileInfo(path).Length>32*1024*1024)return "";
            byte[] b=File.ReadAllBytes(path);
            if(Encoding.ASCII.GetString(b,0,8)!="bplist00"){
                using(var rd=XmlReader.Create(new MemoryStream(b),new XmlReaderSettings{DtdProcessing=DtdProcessing.Ignore,XmlResolver=null,IgnoreWhitespace=true})){
                    while(rd.Read())if(rd.NodeType==XmlNodeType.Element && rd.Name=="key"&&rd.Depth==2){
                        string k=rd.ReadElementContentAsString();
                        if(k==key){rd.MoveToContent();return rd.Name=="true"||rd.Name=="false"?rd.Name:rd.ReadElementContentAsString();}
                    }
                }
                return "";
            }
            int tr=b.Length-32,os=b[tr+6],rs=b[tr+7];
            int pos=Num(b,tr+24,8),top=Num(b,tr+16,8);
            Func<int,int> at=i=>Num(b,checked(pos+i*os),os);
            int start=at(top);
            if(b[start]>>4!=13)return "";
            int count=Count(b,ref start);if(count>8192)return "";
            for(int i=0;i<count;i++){
                string k=Value(b,at(Num(b,start+i*rs,rs)));
                if(k==key)return Value(b,at(Num(b,start+(count+i)*rs,rs)));
            }
        }catch{}
        return "";
    }
    static int Num(byte[] b,int at,int len){
        if(len<=0||len>8)throw new FormatException();
        int n=0;for(int i=0;i<len;i++)n=checked(n*256+b[at+i]);return n;
    }
    static int Count(byte[] b,ref int at){
        int n=b[at++]&15;if(n<15)return n;
        int len=1<<(b[at++]&15);n=Num(b,at,len);at+=len;return n;
    }
    static string Value(byte[] b,int at){
        int tag=b[at];if(tag==8||tag==9)return tag==9?"true":"false";
        int n=Count(b,ref at);if(n>4096)return "";
        if(tag>>4==5)return Encoding.ASCII.GetString(b,at,n);
        if(tag>>4==6)return Encoding.BigEndianUnicode.GetString(b,at,n*2);
        return "";
    }
}
sealed class Db:IDisposable {
    const string Lib="winsqlite3.dll";
    [DllImport(Lib)] static extern int sqlite3_open_v2(byte[] path,out IntPtr db,int flags,IntPtr vfs);
    [DllImport(Lib)] static extern int sqlite3_close(IntPtr db);
    [DllImport(Lib)] static extern int sqlite3_prepare_v2(IntPtr db,byte[] sql,int n,out IntPtr stmt,IntPtr tail);
    [DllImport(Lib)] static extern int sqlite3_step(IntPtr stmt);
    [DllImport(Lib)] static extern int sqlite3_column_count(IntPtr stmt);
    [DllImport(Lib)] static extern IntPtr sqlite3_column_text16(IntPtr stmt,int col);
    [DllImport(Lib)] static extern int sqlite3_finalize(IntPtr stmt);
    IntPtr db;
    public Db(string path){
        Store.NoLink(path);
        string url=new Uri(Path.GetFullPath(path)).AbsoluteUri+"?mode=ro&immutable=1";
        if(sqlite3_open_v2(Encoding.UTF8.GetBytes(url+"\0"),out db,1|64,IntPtr.Zero)!=0){Dispose();throw new IOException("Impossibile leggere l’archivio SQLite.");}
    }
    public IEnumerable<string[]> Query(string sql){
        IntPtr s;
        if(sqlite3_prepare_v2(db,Encoding.UTF8.GetBytes(sql+"\0"),-1,out s,IntPtr.Zero)!=0)throw new IOException("Struttura del database iOS non riconosciuta.");
        try{
            int rc,n=sqlite3_column_count(s);
            while((rc=sqlite3_step(s))==100){
                string[] cols=new string[n];
                for(int i=0;i<n;i++)cols[i]=Marshal.PtrToStringUni(sqlite3_column_text16(s,i))??"";
                yield return cols;
            }
            if(rc!=101)throw new IOException("Database incompleto o non leggibile.");
        }finally{sqlite3_finalize(s);}
    }
    public void Dispose(){if(db!=IntPtr.Zero){sqlite3_close(db);db=IntPtr.Zero;}}
}
public class Backup {
    public string Folder,Name,Version,State;
    public bool Plain,Finished;
    public DateTime Date;
    public string Title{get{return Name+(Version==""?"":"   ·   iOS "+Version)+"   ·   "+Date.ToString("dd/MM/yyyy HH:mm")+"   ·   "+State;}}
    public static Backup Inspect(string root){
        string manifest=Path.Combine(root,"Manifest.db"),meta=Path.Combine(root,"Info.plist"),status=Path.Combine(root,"Status.plist"),props=Path.Combine(root,"Manifest.plist");
        if(!File.Exists(manifest)||!File.Exists(meta)||!File.Exists(status)||!File.Exists(props))return null;
        Store.NoLink(root);
        foreach(var file in new[]{manifest,meta,status,props})Store.NoLink(file);
        string crypt=Plist.Read(props,"IsEncrypted"),name=Plist.Read(meta,"Device Name");
        var head=new byte[16];using(var f=File.OpenRead(manifest))f.Read(head,0,head.Length);
        bool plain=crypt!="true"&&Encoding.ASCII.GetString(head)=="SQLite format 3\0";
        bool done=Plist.Read(status,"SnapshotState")=="finished";
        return new Backup{Folder=root,Name=String.IsNullOrEmpty(name)?"iPhone":name,Version=Plist.Read(meta,"Product Version"),
            Date=File.GetLastWriteTime(status),Plain=plain,Finished=done,State=!done?"Stato da verificare":plain?"Non cifrato":crypt=="true"?"Cifrato":"Indice non leggibile"};
    }
    public static List<Backup> Find(string extra){
        var roots=new List<string>{
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),@"Apple\MobileSync\Backup"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),@"Apple Computer\MobileSync\Backup")
        };
        if(!String.IsNullOrEmpty(extra))roots.Insert(0,extra);
        var list=new List<Backup>();
        foreach(string root in roots.Distinct(StringComparer.OrdinalIgnoreCase)){
            if(!Directory.Exists(root))continue;
            try{
                var folders=File.Exists(Path.Combine(root,"Manifest.db"))?new[]{root}:Directory.GetDirectories(root);
                foreach(var dir in folders)try{var b=Inspect(dir);if(b!=null&&!list.Any(t=>t.Folder.Equals(dir,StringComparison.OrdinalIgnoreCase)))list.Add(b);}catch{}
            }catch{}
        }
        return list.OrderByDescending(b=>b.Date).ToList();
    }
    static IEnumerable<string> Walk(string dir,CancellationToken ct,List<string> dirs=null){
        Store.NoLink(dir);
        if(dirs!=null)dirs.Add(dir);
        foreach(string f in Directory.EnumerateFiles(dir)){ct.ThrowIfCancellationRequested();Store.NoLink(f);yield return f;}
        foreach(string d in Directory.EnumerateDirectories(dir))foreach(var f in Walk(d,ct,dirs))yield return f;
    }
    static void CopyFile(string src,string dir,string name,Prefs prefs,Batch job,CancellationToken ct,bool exact){
        var info=new FileInfo(src);Store.NoLink(src);
        using(var f=new FileStream(src,FileMode.Open,FileAccess.Read,FileShare.Read,131072,FileOptions.SequentialScan))
        using(var sink=new Sink(prefs,job,dir,name,info.LastWriteTime,f.Length,exact)){
            byte[] b=new byte[131072];int n;
            while((n=f.Read(b,0,b.Length))>0){ct.ThrowIfCancellationRequested();sink.Write(b,n);}
            sink.Commit(ct);
        }
    }
    public void Archive(Prefs prefs,Batch job,CancellationToken ct,Action<string,double> progress){
        if(!Finished)throw new IOException("Il backup non risulta concluso.");
        string dest=job.R.Folder;
        if((dest+"\\").StartsWith(Folder.TrimEnd('\\')+"\\",StringComparison.OrdinalIgnoreCase))throw new IOException("Scegli una destinazione esterna al backup.");
        if(Directory.Exists(dest))throw new IOException("La cartella di arrivo esiste già.");
        string temp=dest+".incompleto";
        if(Directory.Exists(temp))throw new IOException("Riprova tra qualche secondo.");
        progress("Calcolo dello spazio necessario…",-1);
        var directories=new List<string>();
        var files=Walk(Folder,ct,directories).Select(p=>new FileInfo(p)).ToList();
        long bytes=files.Sum(f=>f.Length),done=0;Store.Space(prefs.Folder,bytes);
        job.Stage=temp;
        foreach(string path in directories){ct.ThrowIfCancellationRequested();string copy=temp+path.Substring(Folder.TrimEnd('\\').Length);Directory.CreateDirectory(copy);Store.NoLink(copy);}
        foreach(var f in files){
            ct.ThrowIfCancellationRequested();
            string rel=f.FullName.Substring(Folder.TrimEnd('\\').Length+1);
            string child=Path.Combine(temp,rel),dir=Path.GetDirectoryName(child);
            Directory.CreateDirectory(dir);Store.NoLink(dir);
            progress(Store.Size(done)+" di "+Store.Size(bytes)+"   ·   "+(job.R.Copied+1)+" / "+files.Count,(double)done/Math.Max(bytes,1));
            CopyFile(f.FullName,dir,f.Name,prefs,job,ct,true);done+=f.Length;
        }
        var check=Inspect(Folder);
        if(check==null || !check.Finished || check.Date!=Date)throw new IOException("Backup modificato durante la copia. Attendi che Apple abbia finito e riprova.");
        ct.ThrowIfCancellationRequested();Directory.Move(temp,dest);
    }
    static string Classify(string domain,string rel){
        string p=rel.ToLowerInvariant();
        if(p.Contains("library/sms/attachments/"))return "Allegati messaggi";
        if(p.Contains("library/sms/"))return "Messaggi";
        if(p.Contains("library/addressbook/"))return "Contatti";
        if(p.Contains("library/calendar/")||domain.Contains("reminders"))return "Calendari e promemoria";
        if(domain.Contains("com.apple.notes")||p.Contains("library/notes/"))return "Note";
        if(domain.Contains("voicememos")||p.Contains("recordings/"))return "Memo vocali";
        if(p.Contains("dcim/"))return "Foto e video";
        if(p.StartsWith("documents/"))return "Documenti app";
        if(p.Contains("library/safari/"))return "Safari";
        if(p.Contains("library/callhistory"))return "Chiamate";
        return "Altri dati";
    }
    public static readonly string[] Groups={"Contatti","Messaggi","Allegati messaggi","Documenti app","Note","Calendari e promemoria","Foto e video","Memo vocali","Safari","Chiamate","Altri dati"};
    public void Export(List<string> groups,Prefs prefs,Batch job,CancellationToken ct,Action<string,double> progress){
        if(!Plain||!Finished)throw new IOException("Serve un backup locale concluso e non cifrato.");
        if((job.R.Folder+"\\").StartsWith(Folder.TrimEnd('\\')+"\\",StringComparison.OrdinalIgnoreCase))throw new IOException("Scegli una destinazione esterna al backup.");
        string dest=Store.Sub(job.R.Folder);
        using(var db=new Db(Path.Combine(Folder,"Manifest.db"))){
            int count=int.Parse(db.Query("SELECT count(*) FROM Files WHERE flags=1").First()[0]),i=0;
            foreach(string[] row in db.Query("SELECT fileID,domain,relativePath FROM Files WHERE flags=1")){
                ct.ThrowIfCancellationRequested();
                string id=row[0],domain=row[1],rel=row[2],group=Classify(domain,rel);
                if(++i%100==0)progress("Indice  ·  "+i+" / "+count+"   ·   "+job.R.Copied+" copiati",(double)i/Math.Max(count,1));
                if(!groups.Contains(group)||String.IsNullOrEmpty(rel))continue;
                try{
                    if(!Regex.IsMatch(id,@"\A[0-9a-fA-F]{40}\z"))throw new IOException("Identificativo non valido.");
                    string shard=Path.Combine(Folder,id.Substring(0,2));Store.NoLink(shard);
                    string original=Path.Combine(shard,id);
                    var path=rel.Split(new[]{'/'},StringSplitOptions.RemoveEmptyEntries);
                    if(path.Length==0||path.Length>50)throw new IOException("Percorso non supportato.");
                    string dir=Store.Sub(dest,new[]{group,domain}.Concat(path.Take(path.Length-1)).ToArray());
                    CopyFile(original,dir,path.Last(),prefs,job,ct,false);
                    if(domain=="HomeDomain"&&rel=="Library/AddressBook/AddressBook.sqlitedb")Readable(original,dest,true,prefs,job,ct);
                    if(domain=="HomeDomain"&&rel=="Library/SMS/sms.db")Readable(original,dest,false,prefs,job,ct);
                    if(group=="Note"&&path.Last()=="NoteStore.sqlite")TextData(original,true,dest,prefs,job,ct);
                    if(group=="Calendari e promemoria"&&path.Last()=="Calendar.sqlitedb")TextData(original,false,dest,prefs,job,ct);
                }catch(OperationCanceledException){throw;}catch(Exception e){job.Error(group+" · "+rel+" · "+e.Message);}
            }
        }
        if(job.R.Copied+job.R.Skipped+job.R.Failed==0)throw new IOException("Nessun dato delle categorie selezionate in questo backup.");
    }
    static void TextData(string source,bool notes,string root,Prefs prefs,Batch job,CancellationToken ct){
        using(var db=new Db(source))
        using(var sink=new Sink(prefs,job,root,notes?"Anteprime note.csv":"Calendario.csv",DateTime.Now,-1)){
            Action<string> write=value=>{byte[] b=Encoding.UTF8.GetBytes(value+"\r\n");sink.Write(b,b.Length);};
            string sql="SELECT summary,datetime(978307200+start_date,'unixepoch'),datetime(978307200+end_date,'unixepoch') FROM CalendarItem WHERE start_date IS NOT NULL ORDER BY start_date";
            if(notes){
                var columns=db.Query("PRAGMA table_info(ZICCLOUDSYNCINGOBJECT)").Select(r=>r[1]).ToList();
                if(!columns.Contains("ZSNIPPET"))throw new IOException("Lo schema non contiene anteprime leggibili.");
                string title=columns.Contains("ZTITLE1")?"ZTITLE1":columns.Contains("ZTITLE")?"ZTITLE":"'Nota'";
                sql="SELECT "+title+",ZSNIPPET FROM ZICCLOUDSYNCINGOBJECT WHERE ZSNIPPET IS NOT NULL";
                if(columns.Contains("ZISPASSWORDPROTECTED"))sql+=" AND COALESCE(ZISPASSWORDPROTECTED,0)=0";
            }
            write(notes?"\uFEFFTitolo;Anteprima":"\uFEFFEvento;Inizio UTC;Fine UTC");
            foreach(var r in db.Query(sql)){ct.ThrowIfCancellationRequested();write(String.Join(";",r.Select(Csv)));}
            sink.Commit(ct);
        }
    }
    static string Csv(string v){
        if(Regex.IsMatch(v,@"^\s*[=+@-]"))v="'"+v;
        return "\""+v.Replace("\"","\"\"")+"\"";
    }
    static string Vc(string v){return v.Replace("\\","\\\\").Replace(",","\\,").Replace(";","\\;").Replace("\r","").Replace("\n","\\n");}
    static void Readable(string file,string dest,bool contacts,Prefs prefs,Batch job,CancellationToken ct){
        string name=contacts?"Contatti.vcf":"Messaggi.csv";
        using(var db=new Db(file))
        using(var sink=new Sink(prefs,job,dest,name,DateTime.Now,-1)){
            Action<string> write=t=>{var b=Encoding.UTF8.GetBytes(t);sink.Write(b,b.Length);};
            if(contacts){
                string last="";
                foreach(var r in db.Query("SELECT p.ROWID,p.First,p.Last,p.Organization,m.property,m.value FROM ABPerson p LEFT JOIN ABMultiValue m ON m.record_id=p.ROWID AND m.property IN (3,4) ORDER BY p.ROWID")){
                    ct.ThrowIfCancellationRequested();
                    if(r[0]!=last){
                        if(last!="")write("END:VCARD\r\n");
                        last=r[0];string label=(r[1]+" "+r[2]).Trim();if(label=="")label=r[3]==""?r[5]:r[3];
                        write("BEGIN:VCARD\r\nVERSION:3.0\r\nN:"+Vc(r[2])+";"+Vc(r[1])+";;;\r\nFN:"+Vc(label)+"\r\n");
                        if(r[3]!="")write("ORG:"+Vc(r[3])+"\r\n");
                    }
                    if(r[5]!="")write((r[4]=="3"?"TEL:":"EMAIL:")+Vc(r[5])+"\r\n");
                }
                if(last=="")return;
                write("END:VCARD\r\n");
            }else{
                write("\uFEFFData UTC;Direzione;Recapito;Servizio;Testo disponibile\r\n");
                foreach(var r in db.Query("SELECT datetime(978307200+CASE WHEN abs(m.date)>100000000000 THEN m.date/1000000000 ELSE m.date END,'unixepoch'),CASE WHEN m.is_from_me=1 THEN 'Inviato' ELSE 'Ricevuto' END,h.id,m.service,m.text FROM message m LEFT JOIN handle h ON h.ROWID=m.handle_id ORDER BY m.date")){
                    ct.ThrowIfCancellationRequested();write(String.Join(";",r.Select(Csv))+"\r\n");
                }
            }
            sink.Commit(ct);
        }
    }
    // Opzione per chi usa già libimobiledevice. Nessuna password viene richiesta da Vela.
    public static void Direct(string exe,bool wireless,Batch job,Action<string,double> progress,string target=""){
        if(!File.Exists(exe)||!Path.GetFileName(exe).Equals("idevicebackup2.exe",StringComparison.OrdinalIgnoreCase))throw new IOException("Seleziona idevicebackup2.exe nelle impostazioni.");
        string dir=job.R.Folder;Directory.CreateDirectory(dir);
        if(target!=""&&!Regex.IsMatch(target,@"\A(?:[0-9a-fA-F]{8}-[0-9a-fA-F]{16}|[0-9a-fA-F]{40})\z"))throw new IOException("Dispositivo non riconosciuto.");
        string args=(wireless?"-n ":"")+(target==""?"backup --full ":"-u "+target+" backup ")+"\""+dir+"\"";
        using(var proc=new Process()){
            proc.StartInfo=new ProcessStartInfo(exe,args){UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,WorkingDirectory=Path.GetDirectoryName(exe)};
            string last="";
            DataReceivedEventHandler read=(s,e)=>{
                if(String.IsNullOrWhiteSpace(e.Data))return;
                string msg=e.Data.Length>160?e.Data.Substring(0,160):e.Data;last=msg;
                var m=Regex.Match(msg,@"(\d{1,3})(?:[.,]\d+)?\s*%");
                progress(msg,m.Success?Math.Min(int.Parse(m.Groups[1].Value)/100d,1d):-1);
            };
            proc.OutputDataReceived+=read;proc.ErrorDataReceived+=read;
            proc.Start();proc.StandardInput.Close();proc.BeginOutputReadLine();proc.BeginErrorReadLine();proc.WaitForExit();
            if(proc.ExitCode!=0)throw new IOException("Backup non completato. Verifica abbinamento e driver Apple.\n"+last);
        }
        var found=Directory.GetDirectories(dir).Select(d=>Inspect(d)).FirstOrDefault(t=>t!=null&&t.Finished);
        if(found==null)throw new IOException("Non è stato possibile confermare lo stato finale del backup.");
        int count=0;
        foreach(var f in Walk(found.Folder,CancellationToken.None)){
            if(count++%40==0)progress("Indicizzazione SHA-256 • "+count+" file",-1);
            job.Add("Copiato",new FileInfo(f).Length,Store.Digest(f,CancellationToken.None),f);
        }
    }
}
}
