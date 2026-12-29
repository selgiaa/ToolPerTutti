// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Web.Script.Serialization;
using System.Diagnostics;
using Windows.Devices.Enumeration;
using Windows.Devices.Portable;
namespace Vela {
public sealed class Entry {
    public string Source,Relative,Sha;
    public long Size,Stamp;
}
public sealed class Pending {
    public string Device,Destination;
    public List<string> Files=new List<string>();
}
public sealed class Catalog {
    readonly Dictionary<string,Entry> bySource=new Dictionary<string,Entry>();
    readonly Dictionary<string,Entry> byHash=new Dictionary<string,Entry>();
    readonly string folder,log;
    public static string Key(string value){
        using(var s=SHA256.Create())return BitConverter.ToString(s.ComputeHash(Encoding.UTF8.GetBytes(value))).Replace("-","");
    }
    public static string Source(Media m){
        return Key(m.Origin+"/"+m.Name+"\n"+m.Size+"\n"+m.Stamp.ToUniversalTime().Ticks);
    }
    public static string Queue(Phone phone){return "coda-"+phone.Key+".json";}
    public static string Target(Prefs prefs,Phone phone){
        return !prefs.Separate?prefs.Folder:Path.Combine(prefs.Folder,"iPhone-"+phone.Key);
    }
    public Catalog(string root){
        folder=Path.GetFullPath(root).TrimEnd('\\')+"\\";
        log=Path.Combine(Store.Sub(Store.Home,"Indici"),Key(folder.ToUpperInvariant())+".jsonl");
        if(File.Exists(log)){
            var j=new JavaScriptSerializer();
            foreach(string l in File.ReadLines(log))try{
                Entry e=j.Deserialize<Entry>(l);
                if(e!=null&&e.Relative!=null&&e.Sha!=null&&Valid(e))Remember(e);
            }catch{}
        }
    }
    bool Valid(Entry e){
        return !Path.IsPathRooted(e.Relative)&&!e.Relative.Contains(":")&&Path.GetFullPath(Path.Combine(folder,e.Relative)).StartsWith(folder,StringComparison.OrdinalIgnoreCase);
    }
    void Remember(Entry e){if(!String.IsNullOrEmpty(e.Source))bySource[e.Source]=e;byHash[e.Sha]=e;}
    public void Add(string source,string path,string sha){
        var info=new FileInfo(path);
        if(!info.FullName.StartsWith(folder,StringComparison.OrdinalIgnoreCase))return;
        var e=new Entry{Source=source,Relative=info.FullName.Substring(folder.Length),Sha=sha,Size=info.Length,Stamp=info.LastWriteTimeUtc.Ticks};
        Remember(e);
        File.AppendAllText(log,Store.Json(e)+"\n",Encoding.UTF8);
    }
    string Test(Entry e,CancellationToken ct,bool verify){
        if(!Valid(e))return null;
        var file=new FileInfo(Path.Combine(folder,e.Relative));
        if(!file.Exists||file.Length!=e.Size||file.LastWriteTimeUtc.Ticks!=e.Stamp)return null;
        Store.NoLink(file.FullName);
        if(verify&&Store.Digest(file.FullName,ct)!=e.Sha)return null;
        return file.FullName;
    }
    public string Same(string hash,long size,CancellationToken ct){
        Entry e;
        return byHash.TryGetValue(hash,out e)&&e.Size==size?Test(e,ct,true):null;
    }
    public bool Existing(Media m,Batch batch,bool verify,CancellationToken ct){
        if(m.Size<0||m.Stamp.Year<=1970)return false;
        Entry e;
        if(!bySource.TryGetValue(Source(m),out e))return false;
        string path=Test(e,ct,verify);if(path==null)return false;
        if(batch!=null)batch.Add("Presente",e.Size,e.Sha,path);
        return true;
    }
    public static void CheckReport(Record r,Batch check,CancellationToken ct,Action<string,double> progress){
        if(!File.Exists(r.Log))throw new IOException("Rapporto non disponibile.");
        int n=0;
        string basePath=Path.GetFullPath(r.Folder).TrimEnd('\\')+"\\";
        foreach(string row in File.ReadLines(r.Log).Skip(2)){
            ct.ThrowIfCancellationRequested();
            string[] cells=row.Split('\t');
            if(cells.Length!=4||cells[0]=="Errore"||!Regex.IsMatch(cells[2],"^[0-9A-F]{64}$"))continue;
            string file=Path.GetFullPath(cells[3]);
            if(!file.StartsWith(basePath,StringComparison.OrdinalIgnoreCase))throw new IOException("Percorso esterno alla destinazione nel rapporto.");
            progress(Path.GetFileName(file),(double)n/Math.Max(r.Copied+r.Skipped,1));n++;
            try{
                Store.NoLink(file);
                if(!File.Exists(file)||new FileInfo(file).Length.ToString()!=cells[1]||Store.Digest(file,ct)!=cells[2])check.Error(file+" · assente o modificato");
                else check.Add("Presente",new FileInfo(file).Length,cells[2],file);
            }catch(OperationCanceledException){throw;}catch(Exception ex){check.Error(file+" · "+ex.Message);}
        }
        if(n==0||n<r.Copied+r.Skipped)throw new IOException("Il rapporto non include tutte le impronte necessarie per la verifica.");
    }
}
public static class DeviceDetails {
    public static readonly Dictionary<string,string> Models=new Dictionary<string,string>{
        {"iPhone14,2","iPhone 13 Pro"},{"iPhone14,3","iPhone 13 Pro Max"},{"iPhone14,4","iPhone 13 mini"},{"iPhone14,5","iPhone 13"},
        {"iPhone14,7","iPhone 14"},{"iPhone14,8","iPhone 14 Plus"},{"iPhone15,2","iPhone 14 Pro"},{"iPhone15,3","iPhone 14 Pro Max"},
        {"iPhone15,4","iPhone 15"},{"iPhone15,5","iPhone 15 Plus"},{"iPhone16,1","iPhone 15 Pro"},{"iPhone16,2","iPhone 15 Pro Max"},
        {"iPhone17,1","iPhone 16 Pro"},{"iPhone17,2","iPhone 16 Pro Max"},{"iPhone17,3","iPhone 16"},{"iPhone17,4","iPhone 16 Plus"},{"iPhone17,5","iPhone 16e"},
        {"iPhone18,1","iPhone 17 Pro"},{"iPhone18,2","iPhone 17 Pro Max"},{"iPhone18,3","iPhone 17"},{"iPhone18,4","iPhone Air"},{"iPhone18,5","iPhone 17e"},
        {"iPhone19,2","iPhone 18 Pro"},{"iPhone19,3","iPhone 18 Pro Max"},{"iPhone19,7","iPhone 18 Pro Max"},{"iPhone19,4","iPhone Duo"}
    };
    public static string Pretty(string model){return !String.IsNullOrEmpty(model)&&Models.ContainsKey(model)?Models[model]:model;}
    public static Phone Make(DeviceInformation d){
        var p=new Phone{Id=d.Id,Name=String.IsNullOrWhiteSpace(d.Name)?"iPhone":d.Name};
        try{
            Func<string,string> get=key=>d.Properties.ContainsKey(key)?Convert.ToString(d.Properties[key]):"";
            p.Model=get("System.Devices.ModelName")??"";
            SetBattery(p,get("System.Devices.BatteryLife"));
            SetVersion(p,get("System.Devices.FirmwareVersion"));
            SetSize(p,get("System.FreeSpace"),get("System.Capacity"));
        }catch{}
        return p;
    }
    static void SetBattery(Phone p,string value){int n;if(int.TryParse(value,out n)&&n>=0&&n<=100)p.Battery=n+"%";}
    static void SetVersion(Phone p,string value){if(!String.IsNullOrEmpty(value)&&Regex.IsMatch(value,@"^\d{1,2}\.\d+(\.\d+)?$"))p.IOS=value;}
    static void SetSize(Phone p,string free,string capacity){
        long n;
        if(long.TryParse(free,out n)&&n>=0)p.Free=n;
        if(long.TryParse(capacity,out n)&&n>0)p.Total=n;
    }
    static string ReadInfo(string path,string args){
        using(var proc=Process.Start(new ProcessStartInfo(path,args){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,WorkingDirectory=Path.GetDirectoryName(path)})){
            var output=proc.StandardOutput.ReadToEndAsync();proc.BeginErrorReadLine();
            if(!proc.WaitForExit(5500)){try{proc.Kill();}catch{}return "";}
            if(proc.ExitCode!=0)return "";
            return output.Result.Trim();
        }
    }
    public static async Task Read(Phone p,Prefs config,bool single,CancellationToken ct){
        Portable.Read(p);
        try{
            var root=StorageDevice.FromId(p.Id);
            var drives=await root.GetFoldersAsync().WaitFor(ct);
            if(drives.Count>0){
                var values=await drives[0].Properties.RetrievePropertiesAsync(new[]{"System.FreeSpace","System.Capacity"}).WaitFor(ct);
                SetSize(p,values.ContainsKey("System.FreeSpace")?Convert.ToString(values["System.FreeSpace"]):"",values.ContainsKey("System.Capacity")?Convert.ToString(values["System.Capacity"]):"");
            }
        }catch{}
        if(single&&File.Exists(config.InfoTool)&&Path.GetFileName(config.InfoTool).Equals("ideviceinfo.exe",StringComparison.OrdinalIgnoreCase)&&config.InfoHash==Store.Digest(config.InfoTool,ct)){
            Func<string,string> get=args=>{ct.ThrowIfCancellationRequested();return ReadInfo(config.InfoTool,args);};
            string model=get("-k MarketingName");
            if(model.Length<5||!model.StartsWith("iPhone",StringComparison.OrdinalIgnoreCase))model=get("-k ProductType");
            if(model.StartsWith("iPhone",StringComparison.OrdinalIgnoreCase)&&model.Length<60)p.Model=Pretty(model);
            SetVersion(p,get("-k ProductVersion"));
            SetBattery(p,get("-q com.apple.mobile.battery -k BatteryCurrentCapacity"));
            SetSize(p,get("-q com.apple.disk_usage -k TotalDataAvailable"),get("-q com.apple.disk_usage -k TotalDiskCapacity"));
        }
    }
}
}
