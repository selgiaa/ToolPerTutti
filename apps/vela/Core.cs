// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using Windows.Devices.Portable;
using Windows.Devices.Enumeration;
using Windows.Storage;
using Windows.Storage.Streams;

namespace Vela {
public sealed class Prefs {
    public string Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"Vela");
    public int Layout = 0;
    public bool Dedupe = true, Verify = true;
    public string BackupTool = "",InfoTool="",AutoDevice="",AutoTime="20:00",LastRun="",AutoFolder="",ToolHash="",InfoHash="";
    public bool Separate=true,OnlyNew=true,Dark=false,Notify=true,OnConnect=false,Daily=false,AutoBackup=false;
    public Prefs At(string root){var p=(Prefs)MemberwiseClone();p.Folder=root;return p;}
}
public sealed class Record {
    public string Kind, When, Folder, Log, Status;
    public int Copied, Skipped, Failed;
    public long Bytes;
}
public static class Store {
    public static string Home = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"VelaPro");
    public static string Json(object o){ return new JavaScriptSerializer{MaxJsonLength=Int32.MaxValue}.Serialize(o); }
    public static T Get<T>(string name) where T:class,new(){
        try { return new JavaScriptSerializer{MaxJsonLength=Int32.MaxValue}.Deserialize<T>(File.ReadAllText(Path.Combine(Home,name))) ?? new T(); } catch {return new T();}
    }
    public static void Set(string name,object value){
        Directory.CreateDirectory(Home);
        string file=Path.Combine(Home,name),tmp=file+"."+Guid.NewGuid().ToString("N");
        File.WriteAllText(tmp,Json(value),new UTF8Encoding(false));
        if(File.Exists(file)) File.Replace(tmp,file,null); else File.Move(tmp,file);
    }
    public static string Resource(string name){
        using(var s=typeof(Store).Assembly.GetManifestResourceStream(name))
        using(var r=new StreamReader(s,Encoding.UTF8)) return r.ReadToEnd();
    }
    public static string Size(long bytes){
        if(bytes<0) return "Da calcolare";
        double n=bytes; int i=0;
        while(n>=1024 && i<4){i++; n/=1024;}
        return n.ToString(i==0?"0":n>=10?"0.#":"0.##")+" "+new[]{"B","KB","MB","GB","TB"}[i];
    }
    [System.Runtime.InteropServices.DllImport("kernel32.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode)]
    static extern bool GetDiskFreeSpaceEx(string path,out ulong avail,out ulong total,out ulong free);
    public static long Free(string folder){
        try{
            ulong a,t,f;string path=Path.GetFullPath(folder);
            while(!Directory.Exists(path)&&path!=null)path=Path.GetDirectoryName(path);
            if(path!=null&&GetDiskFreeSpaceEx(path.TrimEnd('\\')+"\\",out a,out t,out f))return (long)a;
            return new DriveInfo(Path.GetPathRoot(folder)).AvailableFreeSpace;
        }catch{return -1;}
    }
    public static void Space(string folder,long n){
        long f=Free(folder);
        if(f>=0 && f<n+8*1024*1024) throw new IOException("Spazio libero insufficiente. Scegli un altro disco.");
    }
    public static string Clean(string name){
        string s=Regex.Replace(name??"", @"[<>:""/\\|?*\x00-\x1f\u202a-\u202e\u2066-\u2069]", "_").Trim().TrimEnd(' ','.');
        if(s.Length==0) s="Senza nome";
        if(Regex.IsMatch(s,@"^(CON|PRN|AUX|NUL|COM[1-9¹²³]|LPT[1-9¹²³]|CONIN\$|CONOUT\$) *(?:\.|$)",RegexOptions.IgnoreCase)) s="_"+s;
        if(s.Length>122) s=s.Substring(0,95)+"_"+s.Substring(s.Length-24);
        return s;
    }
    public static string SafeFile(string name){
        string s=Clean(name);
        if(Regex.IsMatch(s,@"\.(exe|com|bat|cmd|js|jse|vbs|vbe|wsf|wsh|ps1|reg|scr|lnk|url|hta|dll|msi|cpl|scf|pif|appref-ms|chm|inf|settingcontent-ms|library-ms|search-ms|website|gadget|msc|msp|sct|diagcab|msix|appx)$|^desktop\.ini$|^autorun\.inf$",RegexOptions.IgnoreCase)) s+=".inattivo";
        return s;
    }
    public static void NoLink(string path){
        if((File.GetAttributes(path)&System.IO.FileAttributes.ReparsePoint)!=0) throw new IOException("Percorso con collegamento non consentito. Scegli una cartella locale.");
    }
    public static string Sub(string root,params string[] parts){
        string d=Path.GetFullPath(root);
        Directory.CreateDirectory(d); NoLink(d);
        foreach(string part in parts) {
            d=Path.Combine(d,Clean(part));
            Directory.CreateDirectory(d); NoLink(d);
        }
        return d;
    }
    public static string Group(string name){
        string e=Path.GetExtension(name).ToLowerInvariant();
        if(new[]{".jpg",".jpeg",".png",".heic",".heif",".hif",".avif",".tif",".tiff",".dng",".gif",".bmp",".webp",".raw",".jxl"}.Contains(e)) return "Foto";
        if(new[]{".mov",".mp4",".m4v",".mpg",".mpeg",".avi",".mkv",".webm",".3gp"}.Contains(e)) return "Video";
        if(e==".aae" || e==".xmp") return "Modifiche";
        if(new[]{".mp3",".wav",".aac",".m4a",".flac",".ogg",".aiff",".opus",".caf"}.Contains(e))return "Audio";
        if(e==".vcf")return "Contatti";
        if(e==".ics")return "Calendari";
        if(new[]{".pdf",".doc",".docx",".xls",".xlsx",".ppt",".pptx",".txt",".csv",".pages",".numbers",".key",".zip",".rtf",".epub"}.Contains(e))return "Documenti";
        return "Altri file";
    }
    public static string Dir(Prefs config,string name,DateTime date){
        var parts=new List<string>();
        if(config.Layout==0 || config.Layout==1)parts.Add(Group(name));
        if(config.Layout==0 || config.Layout==2)parts.Add(date.Year>1970?date.ToString("yyyy-MM"):"Data sconosciuta");
        return Sub(config.Folder,parts.ToArray());
    }
    public static string Digest(string file,CancellationToken cancel){
        using(var s=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read,262144,FileOptions.SequentialScan))
        using(var sha=SHA256.Create()){
            byte[] b=new byte[262144]; int n;
            while((n=s.Read(b,0,b.Length))>0){cancel.ThrowIfCancellationRequested();sha.TransformBlock(b,0,n,null,0);}
            sha.TransformFinalBlock(b,0,0);return BitConverter.ToString(sha.Hash).Replace("-","");
        }
    }
}
public sealed class Batch {
    public Record R;
    public string Stage;
    public ManualResetEventSlim Pause;
    public CancellationToken Stop;
    public string LastPath,LastSha;
    public Catalog Index;
    public void Gate(){if(Pause!=null)Pause.Wait(Stop);}
    public DateTime Started=DateTime.Now;
    object gate=new object();
    public Batch(string kind,string folder){
        var dir=Store.Sub(Store.Home,"Rapporti");
        R=new Record{Kind=kind,When=Started.ToString("dd/MM/yyyy HH:mm"),Folder=folder,Status="In corso",
            Log=Path.Combine(dir,Started.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N").Substring(0,6)+".txt")};
        File.WriteAllText(R.Log,"Vela   |   "+kind+"   |   "+R.When+Environment.NewLine+"Esito\tByte\tSHA-256\tPercorso o dettaglio"+Environment.NewLine,Encoding.UTF8);
    }
    public void Add(string result,long bytes,string sha,string path){
        lock(gate){
            if(Stage!=null&&path.StartsWith(Stage+"\\",StringComparison.OrdinalIgnoreCase))path=R.Folder+path.Substring(Stage.Length);
            File.AppendAllText(R.Log,result+"\t"+bytes+"\t"+sha+"\t"+Regex.Replace(path,@"[\r\n\t]"," ")+"\r\n",Encoding.UTF8);
            if(result!="Errore"){LastPath=path;LastSha=sha;}
            if(result=="Copiato"){R.Copied++;R.Bytes+=bytes;}
            else if(result=="Presente")R.Skipped++;
            else R.Failed++;
        }
    }
    public void Error(string msg){Add("Errore",0,"",msg);}
    public string Summary(){if(R.Kind=="Verifica")return R.Skipped+" file integri   ·   "+R.Failed+" errori";return R.Copied+(R.Copied==1?" copiato":" copiati")+"   ·   "+R.Skipped+(R.Skipped==1?" già presente":" già presenti")+"   ·   "+R.Failed+(R.Failed==1?" errore":" errori")+"   ·   "+Store.Size(R.Bytes);}
    public void Finish(bool stopped){
        R.Status=stopped?"Interrotto":R.Failed>0?"Con errori":R.Copied+R.Skipped==0?"Nessun file":"Completato";
        var h=Store.Get<List<Record>>("cronologia.json");
        h.Insert(0,R);Store.Set("cronologia.json",h.Take(200).ToList());
    }
}
// File temporaneo nella cartella di arrivo. La rinomina non sovrascrive i file presenti.
public sealed class Sink:IDisposable {
    readonly Prefs prefs; readonly Batch job; readonly string tmp,dir,name; readonly DateTime stamp;
    readonly long expected; FileStream output; SHA256 hash;
    public long Length {get;private set;}
    public Sink(Prefs config,Batch batch,string folder,string file,DateTime date,long size,bool exact=false){
        prefs=config;job=batch;dir=folder;stamp=date;expected=size;
        name=exact?file:Store.SafeFile(file);
        if(Path.GetFileName(name)!=name || name==".." || name=="." || name.Contains(":"))throw new IOException("Nome non valido.");
        Store.Space(dir,Math.Max(size,0));
        tmp=Path.Combine(dir,".vela-"+Guid.NewGuid().ToString("N")+".part");
        hash=SHA256.Create();
        output=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None,262144,FileOptions.SequentialScan);
    }
    public void Write(byte[] data,int len){
        job.Gate();if(expected>=0 && Length+len>expected)throw new IOException("La dimensione di origine è cambiata.");
        output.Write(data,0,len); hash.TransformBlock(data,0,len,null,0);Length+=len;
    }
    public string Commit(CancellationToken token){
        token.ThrowIfCancellationRequested();
        if((expected>=0 && expected!=Length) || (expected<0 && Length==0))throw new IOException("Copia incompleta. Riprova con il dispositivo sbloccato.");
        output.Flush(); output.Close(); hash.TransformFinalBlock(new byte[0],0,0);
        string sha=BitConverter.ToString(hash.Hash).Replace("-","");
        if(prefs.Verify && sha!=Store.Digest(tmp,token))throw new IOException("Controllo SHA-256 fallito.");
        if(stamp.Year>1970 && stamp.Year<9999)try{File.SetLastWriteTimeUtc(tmp,stamp.ToUniversalTime());}catch{}
        if(job.Index!=null && prefs.Dedupe){
            string other=job.Index.Same(sha,Length,token);
            if(other!=null){job.Add("Presente",Length,sha,other);return "Già presente";}
        }
        string baseName=Path.GetFileNameWithoutExtension(name),ext=Path.GetExtension(name);
        for(int i=0;i<100000;i++){
            token.ThrowIfCancellationRequested();
            string p=Path.Combine(dir,i==0?name:baseName+" ("+i+")"+ext);
            if(Directory.Exists(p))continue;
            if(File.Exists(p)){
                if(prefs.Dedupe && new FileInfo(p).Length==Length){
                    Store.NoLink(p);
                    if(Store.Digest(p,token)==sha){job.Add("Presente",Length,sha,p);return "Già presente";}
                }
                continue;
            }
            File.Move(tmp,p);job.Add("Copiato",Length,sha,p);return "Copiato";
        }
        throw new IOException("Troppi nomi uguali.");
    }
    public void Dispose(){
        if(output!=null)output.Dispose();if(hash!=null)hash.Dispose();
        try{if(File.Exists(tmp))File.Delete(tmp);}catch{}
    }
}
public sealed class Media {
    public string Name {get;set;} public string Group {get;set;} public string Origin {get;set;}
    public bool Selected {get;set;} public long Size=-1;
    public string SizeText{get{return Size<0?"—":Store.Size(Size);}}
    public string DateText{get{return Stamp.Year>1970?Stamp.ToString("dd/MM/yyyy"):"—";}}
    public DateTime Stamp; public StorageFile File;
}
public sealed class Phone {
    public string Id,Name,Model="",IOS="",Battery="";public long Free=-1,Total=-1;
    public string Key{get{return Catalog.Key(Id).Substring(0,12);}}
    public string Label{get{return (String.IsNullOrEmpty(Model)||Model=="iPhone"?Name:Model)+"  ·  "+Key.Substring(0,4);}}
    public override string ToString(){return Label;}
}
public static class Usb {
    // Bridge WinRT per il compilatore Framework incluso in Windows.
    public static Task<T> WaitFor<T>(this Windows.Foundation.IAsyncOperation<T> operation,CancellationToken ct){
        var tcs=new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        CancellationTokenRegistration reg=ct.Register(()=>{try{operation.Cancel();}catch{} tcs.TrySetCanceled();});
        operation.Completed=(op,state)=>{
            reg.Dispose();
            try{if(state==Windows.Foundation.AsyncStatus.Canceled)tcs.TrySetCanceled();else tcs.TrySetResult(op.GetResults());}
            catch(Exception e){tcs.TrySetException(e);}
        };
        return tcs.Task;
    }
    public static async Task<List<Phone>> Find(CancellationToken ct){
        DeviceInformationCollection devices=null;
        try{devices=await DeviceInformation.FindAllAsync(StorageDevice.GetDeviceSelector(),new[]{"System.Devices.ModelName","System.Devices.BatteryLife","System.Devices.FirmwareVersion","System.FreeSpace","System.Capacity"}).WaitFor(ct);}catch(OperationCanceledException){throw;}catch{}
        if(devices==null)devices=await DeviceInformation.FindAllAsync(StorageDevice.GetDeviceSelector()).WaitFor(ct);
        return devices.Where(d=>Regex.IsMatch(d.Id+" "+d.Name,"vid_05ac|iphone|ven_apple",RegexOptions.IgnoreCase))
            .Select(d=>DeviceDetails.Make(d)).ToList();
    }
    public static async Task<List<Media>> Scan(Phone device,CancellationToken ct,Action<int,string> tick,List<string> issues){
        var root=StorageDevice.FromId(device.Id);
        if(root==null)throw new IOException("Sblocca l’iPhone e autorizza questo PC, poi ricollega il cavo.");
        var list=new List<Media>();
        await Walk(root,"",0,list,ct,tick,issues);
        return list;
    }
    internal static async Task Walk(StorageFolder folder,string rel,int depth,List<Media> list,CancellationToken ct,Action<int,string> tick,List<string> issues){
        if(depth>18){issues.Add("Cartella troppo profonda: "+rel);return;}
        ct.ThrowIfCancellationRequested();tick(list.Count,folder.Name);
        var children=new List<StorageFolder>();
        uint pos=0;
        while(true){
            ct.ThrowIfCancellationRequested();
            var items=await folder.GetItemsAsync(pos,128).WaitFor(ct);
            if(items.Count==0)break;
            pos+=(uint)items.Count;
            foreach(var item in items){
                ct.ThrowIfCancellationRequested();
                if(item is StorageFolder)children.Add((StorageFolder)item);
                else if(item is StorageFile){
                    var f=(StorageFile)item; string group=Store.Group(f.Name);
                    var m=new Media{File=f,Name=f.Name,Origin=rel,Selected=true,Group=group=="Foto"||group=="Video"||group=="Modifiche"?group:"Altri file"};
                    try{var meta=await f.GetBasicPropertiesAsync().WaitFor(ct);m.Size=meta.Size==0?-1:(long)meta.Size;m.Stamp=meta.DateModified.LocalDateTime;}
                    catch(OperationCanceledException){throw;}catch{}
                    list.Add(m); if(list.Count%20==0)tick(list.Count,folder.Name);
                }
            }
            if(items.Count<128)break;
        }
        foreach(var child in children){
            string path=(rel.Length==0?"":rel+"/")+child.Name;
            try{await Walk(child,path,depth+1,list,ct,tick,issues);}
            catch(OperationCanceledException){throw;}catch(Exception e){issues.Add(path+" • "+e.Message);}
        }
    }
    public static async Task Copy(Media m,Prefs prefs,Batch job,CancellationToken ct,Action<long> tick){
        string dir=Store.Dir(prefs,m.Name,m.Stamp);
        IInputStream input;
        try{input=await m.File.OpenSequentialReadAsync().WaitFor(ct);}
        catch(OperationCanceledException){throw;}
        catch{ct.ThrowIfCancellationRequested();input=null;}
        if(input==null)input=await m.File.OpenAsync(FileAccessMode.Read).WaitFor(ct);
        using(var stream=input)
        using(var reader=new DataReader(stream)){
            long size=m.Size;
            try{var seekable=stream as IRandomAccessStream;if(seekable!=null&&seekable.Size>0)size=(long)seekable.Size;}catch{}
            using(var sink=new Sink(prefs,job,dir,m.Name,m.Stamp,size)){
                const uint block=512*1024;
                byte[] bytes=new byte[block];
                while(true){
                    ct.ThrowIfCancellationRequested();
                    uint n=await reader.LoadAsync(block).WaitFor(ct);
                    if(n==0)break;
                    var buffer=n==block?bytes:new byte[n];
                    reader.ReadBytes(buffer);sink.Write(buffer,(int)n);tick(sink.Length);
                }
                sink.Commit(ct);
            }
        }
    }
}
}
