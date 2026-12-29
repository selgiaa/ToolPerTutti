// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Net;
using System.Net.Security;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Globalization;
namespace Vela {
public sealed class Adapter {
    public IPAddress Address,Mask; public string Label;
    public override string ToString(){return Label+"   ·   "+Address;}
    static bool Private(IPAddress ip){
        var b=ip.GetAddressBytes();
        return b.Length==4&&(b[0]==10 || (b[0]==172&&b[1]>=16&&b[1]<=31) || (b[0]==192&&b[1]==168));
    }
    public bool SameNetwork(IPAddress ip){
        if(IPAddress.IsLoopback(Address))return IPAddress.IsLoopback(ip);
        if(!Private(ip))return false;
        var a=Address.GetAddressBytes();var b=ip.GetAddressBytes();var m=Mask.GetAddressBytes();
        for(int i=0;i<4;i++)if((a[i]&m[i])!=(b[i]&m[i]))return false;
        return true;
    }
    public static List<Adapter> All(){
        var values=new List<Adapter>();
        foreach(var n in NetworkInterface.GetAllNetworkInterfaces().OrderBy(n=>n.NetworkInterfaceType==NetworkInterfaceType.Wireless80211?0:1)){
            if(n.OperationalStatus!=OperationalStatus.Up || n.NetworkInterfaceType==NetworkInterfaceType.Tunnel || n.NetworkInterfaceType==NetworkInterfaceType.Loopback)continue;
            foreach(var u in n.GetIPProperties().UnicastAddresses)if(Private(u.Address)&&u.IPv4Mask!=null)
                values.Add(new Adapter{Address=u.Address,Mask=u.IPv4Mask,Label=n.Name});
        }
        return values;
    }
}
public sealed class Wifi:IDisposable {
    readonly Prefs prefs;
    public readonly Batch Job;
    readonly Adapter adapter;
    readonly TcpListener listener;
    readonly SemaphoreSlim slots=new SemaphoreSlim(5);
    readonly CancellationTokenSource cancel=new CancellationTokenSource();
    readonly object gate=new object();
    readonly string token,host,page;
    readonly X509Certificate2 certificate;
    public string Fingerprint { get {using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(certificate.RawData));} }
    static X509Certificate2 Generate(IPAddress addr){
        using(var key=new ECDsaCng(256)){
            var req=new CertificateRequest("CN=Vela Pro "+addr,key,HashAlgorithmName.SHA256);
            var san=new SubjectAlternativeNameBuilder();san.AddIpAddress(addr);
            req.CertificateExtensions.Add(san.Build());
            req.CertificateExtensions.Add(new X509BasicConstraintsExtension(false,false,0,true));
            req.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature,true));
            req.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension(new OidCollection{new Oid("1.3.6.1.5.5.7.3.1")},false));
            using(var c=req.CreateSelfSigned(DateTimeOffset.UtcNow.AddMinutes(-5),DateTimeOffset.UtcNow.AddDays(1))){
                string secret=Guid.NewGuid().ToString("N");var blob=c.Export(X509ContentType.Pfx,secret);
                try{return new X509Certificate2(blob,secret,X509KeyStorageFlags.UserKeySet);}finally{Array.Clear(blob,0,blob.Length);}
            }
        }
    }
    volatile string peer="",pending="";
    string fileName="",transfer="",lastId="",lastResult="";
    Sink sink;long size;long touch=DateTime.UtcNow.Ticks;DateTime fileStarted;
    public string Url{get{return "https://"+host+"/#"+token;}}
    public string Request{get{return pending;}}
    public string Peer{get{return peer;}}
    public bool Expired{get{return DateTime.UtcNow.Ticks-Interlocked.Read(ref touch)>TimeSpan.FromMinutes(15).Ticks;}}
    public Action<string,double> Changed;
    public Wifi(Adapter nic,Prefs config,X509Certificate2 cert=null){
        certificate=cert??Generate(nic.Address);
        prefs=config;adapter=nic;page=Store.Resource("Telefono.html");
        byte[] key=new byte[16]; using(var rng=RandomNumberGenerator.Create())rng.GetBytes(key);
        token=BitConverter.ToString(key).Replace("-","").ToLowerInvariant();
        Store.Sub(config.Folder);
        Job=new Batch("Wi-Fi TLS",config.Folder);Job.Index=new Catalog(config.Folder);
        listener=new TcpListener(nic.Address,0);listener.Start(6);
        host=listener.LocalEndpoint.ToString();
        Task.Run((Action)Accept);
    }
    void Accept(){
        while(!cancel.IsCancellationRequested){
            try{
                var tcp=listener.AcceptTcpClient();
                if(!adapter.SameNetwork(((IPEndPoint)tcp.Client.RemoteEndPoint).Address)||!slots.Wait(0)){tcp.Close();continue;}
                Task.Run(()=>{try{using(tcp)Serve(tcp);}catch(Exception e){
#if TEST
                    Console.WriteLine(e);
#else
                    System.Diagnostics.Debug.WriteLine(e.Message);
#endif
                }finally{slots.Release();}});
            } catch{if(!cancel.IsCancellationRequested)Thread.Sleep(250);}
        }
    }
    public void Approve(){lock(gate){if(pending=="")return;peer=pending;pending="";touch=DateTime.UtcNow.Ticks;}}
    void Notify(string msg,double ratio){var f=Changed; if(f!=null)f(msg,ratio);}
    static void Reply(Stream s,int code,string text,bool html=false){
        byte[] content=Encoding.UTF8.GetBytes(text);
        string h="HTTP/1.1 "+code+(code==200?" OK":" Error")+"\r\nConnection: close\r\nContent-Type: "+(html?"text/html":"text/plain")+"; charset=utf-8\r\nContent-Length: "+content.Length+"\r\nCache-Control: no-store\r\nReferrer-Policy: no-referrer\r\nX-Content-Type-Options: nosniff\r\nContent-Security-Policy: default-src 'none'; script-src 'unsafe-inline'; style-src 'unsafe-inline'; connect-src 'self'; frame-ancestors 'none'; base-uri 'none'; form-action 'none'\r\n\r\n";
        byte[] header=Encoding.ASCII.GetBytes(h);
        s.Write(header,0,header.Length);s.Write(content,0,content.Length);
    }
    void Serve(TcpClient tcp){
        string ip=((IPEndPoint)tcp.Client.RemoteEndPoint).Address.ToString();
        tcp.SendTimeout=15000;tcp.ReceiveTimeout=30000;
        using(var s=new SslStream(tcp.GetStream(),false)){
            s.AuthenticateAsServer(certificate,false,SslProtocols.None,false);
            if((int)s.SslProtocol<(int)SslProtocols.Tls12)return;
            var raw=new byte[12288];int n=0,end=-1;
            var start=DateTime.UtcNow;
            while(end<0 && n<raw.Length){
                int got=s.Read(raw,n,raw.Length-n);if(got==0 || DateTime.UtcNow-start>TimeSpan.FromSeconds(30))return;
                int begin=Math.Max(0,n-3);n+=got;
                for(int i=begin;i<=n-4;i++) if(raw[i]==13 && raw[i+1]==10 && raw[i+2]==13 && raw[i+3]==10){end=i+4;break;}
            }
            if(end<0)return;
            var lines=Encoding.ASCII.GetString(raw,0,end-4).Split(new[]{"\r\n"},StringSplitOptions.None);
            var h=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
            for(int i=1;i<lines.Length;i++){
                int k=lines[i].IndexOf(':');if(k<=0)return;h.Add(lines[i].Substring(0,k),lines[i].Substring(k+1).Trim());
            }
            Func<string,string> get=k=>h.ContainsKey(k)?h[k]:"";
            var req=lines[0].Split(' ');
            if(req.Length!=3||get("host")!=host||h.ContainsKey("transfer-encoding"))return;
            if(req[0]=="GET"&&req[1]=="/"){Reply(s,200,page,true);return;}
            if(req[0]!="POST" || get("x-vela")!=token || (get("origin")!="" && get("origin")!="https://"+host)){
                Reply(s,403,"Collegamento non valido. Inquadra di nuovo il QR.");return;
            }
            if(req[1]=="/pair"){
                string msg;
                lock(gate){
                    if(peer=="" && pending=="")pending=ip;
                    msg=ip==peer?"ok":ip==pending?"wait":"busy";
                }
                Reply(s,200,msg);return;
            }
            if(Peer!=ip){Reply(s,403,"Autorizza l’iPhone sul PC.");return;}
            int len;
            if(!int.TryParse(get("content-length"),out len) || len<0 || len>4*1024*1024 || len<n-end){Reply(s,400,"Dimensione non valida.");return;}
            var body=new byte[len];Array.Copy(raw,end,body,0,n-end);
            for(int p=n-end;p<len;){
                if(cancel.IsCancellationRequested||DateTime.UtcNow-start>TimeSpan.FromMinutes(3))return;
                int count=s.Read(body,p,len-p);if(count==0)return;p+=count;
            }
            string id=get("x-id"),message;int result=200;
            if(!Regex.IsMatch(id,@"^[A-Za-z0-9_-]{6,72}$"))return;
            lock(gate){
                if(cancel.IsCancellationRequested)return;
                touch=DateTime.UtcNow.Ticks;
                try{
                    if(req[1]=="/stop"){
                        if(transfer==id)Discard("Invio interrotto dal telefono");message="ok";
                    }else if(req[1]=="/send"){
                        long off=long.Parse(get("x-pos"),CultureInfo.InvariantCulture);
                        long total=long.Parse(get("x-size"),CultureInfo.InvariantCulture);
                        if(total<0||total>1099511627776L||off<0||off+len>total||(len==0&&total>0))throw new IOException("Dimensione non valida.");
                        if(id==lastId)message=lastResult;
                        else{
                            if(off==0&&id!=transfer){
                                if(sink!=null)Discard("Invio precedente interrotto");
                                string name=Uri.UnescapeDataString(get("x-name"));
                                if(name.Length==0||name.Length>512)throw new IOException("Nome non valido.");
                                fileName=Store.SafeFile(name);
                                long ms;DateTime stamp=DateTime.MinValue;
                                if(long.TryParse(get("x-date"),out ms)&&ms>0&&ms<4102444800000L)stamp=DateTimeOffset.FromUnixTimeMilliseconds(ms).LocalDateTime;
                                size=total;transfer=id;fileStarted=DateTime.UtcNow;
                                sink=new Sink(prefs,Job,Store.Dir(prefs,fileName,stamp),fileName,stamp,size);
                            }
                            if(sink==null||transfer!=id||size!=total||sink.Length<off)throw new IOException("Riprova l’invio del file.");
                            if(off==sink.Length)sink.Write(body,len);
                            if(sink.Length==total){
                                message=sink.Commit(cancel.Token);sink.Dispose();sink=null;lastId=id;lastResult=message;transfer="";
                                Job.Index.Add("",Job.LastPath,Job.LastSha);
                                Notify(message+"  ·  "+fileName,1);
                            }else{
                                message="next";
                                long rate=(long)(sink.Length/Math.Max(0.1,(DateTime.UtcNow-fileStarted).TotalSeconds));
                                long seconds=(size-sink.Length)/Math.Max(1,rate);
                                Notify(fileName+"  ·  "+Store.Size(sink.Length)+" / "+Store.Size(size)+"  ·  "+Store.Size(rate)+"/s  ·  "+seconds+" s",sink.Length/(double)size);
                            }
                        }
                    }else{message="Richiesta non valida";result=400;}
                }catch(Exception e){
                    Discard(e.Message); result=400;message="Ricezione non riuscita. Controlla il PC e riprova.";Notify(message,0);
                }
            }
            Reply(s,result,message);
        }
    }
    public void Discard(string reason){
        if(sink!=null){sink.Dispose();sink=null;}transfer="";Job.Error(fileName+"  ·  "+reason);
    }
    public void Dispose(){
        cancel.Cancel(); listener.Stop();certificate.Dispose();
        lock(gate){if(sink!=null)Discard("Sessione terminata prima della fine del file.");}
    }
}
}
