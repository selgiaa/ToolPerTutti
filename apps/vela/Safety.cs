// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Diagnostics;
using System.Reflection;
using System.Security.Cryptography;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Threading;
using System.Threading.Tasks;
namespace Vela {
public static class Auth {
    const string Name="accesso.json";
    public static bool Enabled{get{return File.Exists(Path.Combine(Store.Home,Name));}}
    public static string Seal(string password){
        byte[] salt=new byte[24];using(var rng=RandomNumberGenerator.Create())rng.GetBytes(salt);
        using(var derive=new Rfc2898DeriveBytes(password,salt,600000,HashAlgorithmName.SHA256)){
            var b=salt.Concat(derive.GetBytes(32)).ToArray();
            return Convert.ToBase64String(ProtectedData.Protect(b,null,DataProtectionScope.CurrentUser));
        }
    }
    public static bool Matches(string password,string encoded){
        if(password==""||encoded=="")return false;
        var b=ProtectedData.Unprotect(Convert.FromBase64String(encoded),null,DataProtectionScope.CurrentUser);
        if(b.Length!=56)return false;
        using(var derive=new Rfc2898DeriveBytes(password,b.Take(24).ToArray(),600000,HashAlgorithmName.SHA256)){
            int diff=0;var k=derive.GetBytes(32);
            for(int i=0;i<32;i++)diff|=k[i]^b[i+24];return diff==0;
        }
    }
    public sealed class Stored {public string Verifier="";}
    public static bool Startup(){
        if(!Enabled)return true;
        var app=Application.Current;app.ShutdownMode=ShutdownMode.OnExplicitShutdown;
        bool ok=Prompt(false,null);app.ShutdownMode=ShutdownMode.OnLastWindowClose;return ok;
    }
    public static bool Prompt(bool setup,Window parent){
        var w=new Window{Title="Vela Pro",WindowStartupLocation=parent==null?WindowStartupLocation.CenterScreen:WindowStartupLocation.CenterOwner,Width=400,SizeToContent=SizeToContent.Height,ResizeMode=ResizeMode.NoResize,Background=Brushes.White};
        if(parent!=null)w.Owner=parent;
        var p=new StackPanel{Margin=new Thickness(30)};w.Content=p;
        p.Children.Add(Ui.Logo(47));p.Children.Add(new TextBlock{Text=setup?"Crea password":"Sblocca Vela Pro",FontSize=21,HorizontalAlignment=HorizontalAlignment.Center,FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,20,0,14)});
        var status=new TextBlock{Text=setup?"Inserisci almeno 10 caratteri e ripeti la password. Protegge l’accesso all’app, i file restano sul disco nel formato di origine.":"Inserisci la password di Vela.",TextWrapping=TextWrapping.Wrap,FontSize=14};
        p.Children.Add(status);
        var first=new PasswordBox{FontSize=16,Padding=new Thickness(8),Margin=new Thickness(0,12,0,0),MaxLength=256};
        var repeat=new PasswordBox{FontSize=16,Padding=new Thickness(8),Margin=new Thickness(0,10,0,0),MaxLength=256};
        p.Children.Add(first);if(setup)p.Children.Add(repeat);
        var go=new Button{Content=setup?"Salva password":"Sblocca",IsDefault=true,Margin=new Thickness(0,18,0,0)};
        p.Children.Add(go);w.ContentRendered+=(s,e)=>first.Focus();
        go.Click+=async(s,e)=>{
            string password=first.Password;
            if(setup&&(password.Length<10||password!=repeat.Password)){status.Text="Usa almeno 10 caratteri e controlla che i campi coincidano.";return;}
            go.IsEnabled=false;status.Text="Verifica in corso…";
            try{
                if(setup){
                    string sealedValue=await Task.Run(()=>Seal(password));if(!w.IsVisible)return;
                    Store.Set(Name,new Stored{Verifier=sealedValue});
                }else if(!await Task.Run(()=>Matches(password,Store.Get<Stored>(Name).Verifier))){
                    await Task.Delay(1000);first.Clear();status.Text="Password non valida. Riprova.";first.Focus();return;
                }
                if(w.IsVisible)w.DialogResult=true;
            }catch(Exception x){status.Text="Accesso non disponibile. "+x.Message;}
            finally{go.IsEnabled=true;}
        };
        return w.ShowDialog()==true;
    }
    public static void Remove(){if(Enabled)File.Delete(Path.Combine(Store.Home,Name));}
}
public static class Setup {
    public static string Current{get{return Assembly.GetExecutingAssembly().Location;}}
    public static void Install(string file,string expected){
        var version=FileVersionInfo.GetVersionInfo(file);
        if(version.ProductName!="Vela Pro")throw new IOException("Non è un pacchetto di Vela Pro.");
        string name=version.FileMajorPart+"."+version.FileMinorPart+"."+version.FileBuildPart+"."+version.FilePrivatePart;
        if(!String.Equals(file,Current,StringComparison.OrdinalIgnoreCase)&&new Version(name)<=Assembly.GetExecutingAssembly().GetName().Version)
            throw new IOException("Seleziona una versione successiva di Vela Pro.");
        string dir=Store.Sub(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs"),"VelaPro",name);
        string dest=Path.Combine(dir,"VelaPro.exe");
        if(!File.Exists(dest)){
            string stage=Path.Combine(dir,Guid.NewGuid().ToString("N")+".tmp");
            try{
                File.Copy(file,stage,false);
                if(Store.Digest(stage,CancellationToken.None)!=expected)throw new IOException("L’impronta indicata non corrisponde al pacchetto.");
                File.Move(stage,dest);
            }finally{if(File.Exists(stage))File.Delete(stage);}
        }
        Store.NoLink(dest);
        if(Store.Digest(dest,CancellationToken.None)!=expected)throw new IOException("In questa cartella esiste già una versione differente. Nessun file sovrascritto.");
        dynamic ws=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        foreach(var f in new[]{Environment.SpecialFolder.DesktopDirectory,Environment.SpecialFolder.Programs}){
            string folder=Environment.GetFolderPath(f);if(String.IsNullOrEmpty(folder))continue;
            string path=Path.Combine(folder,"Vela Pro.lnk");
            dynamic lnk=ws.CreateShortcut(path);
            if(File.Exists(path)&&!((string)lnk.TargetPath).StartsWith(Path.GetDirectoryName(dir)+"\\",StringComparison.OrdinalIgnoreCase))throw new IOException("Esiste un altro collegamento con lo stesso nome.");
            lnk.TargetPath=dest;lnk.WorkingDirectory=dir;lnk.Description="Vela 2.0 Pro";lnk.IconLocation=dest+",0";lnk.Save();
        }
    }
    public static void Ask(){
        if(MessageBox.Show("Installare Vela Pro per questo utente? L’app verrà copiata in Programmi locali con collegamenti sul desktop e nel menu Start.","Vela Pro",MessageBoxButton.YesNo)==MessageBoxResult.Yes){
            Install(Current,Store.Digest(Current,CancellationToken.None));
            MessageBox.Show("Installazione completata. Avvia Vela Pro dal desktop o dal menu Start.","Vela Pro");
        }
    }
}
public partial class Ui {
    void Lock(){
        if(!Auth.Enabled||busy||wifi!=null||modal)return;
        modal=true;timer.Stop();window.Hide();
        try{if(Auth.Prompt(false,null)){window.Show();timer.Start();}else window.Close();}
        finally{modal=false;}
    }
    void Password(){
        modal=true;
        try{
            if(Auth.Enabled){if(Auth.Prompt(false,window)&&Confirm("Disattivare il blocco all’avvio?"))Auth.Remove();}
            else Auth.Prompt(true,window);
        }finally{modal=false;Navigate(4);}
    }
    void UpdateApp(){
        var dialog=new Microsoft.Win32.OpenFileDialog{Title="Seleziona il nuovo VelaPro.exe",Filter="Vela Pro|*.exe",CheckFileExists=true};
        if(dialog.ShowDialog()!=true)return;
        string file=dialog.FileName;
        if(new Uri(file).IsUnc)throw new IOException("Seleziona un pacchetto su un disco locale.");
        var pin=new TextBox{FontSize=14,Padding=new Thickness(8),MaxLength=128};
        var w=new Window{Title="Aggiornamento locale",Owner=window,WindowStartupLocation=WindowStartupLocation.CenterOwner,Width=490,SizeToContent=SizeToContent.Height,Background=Color(Paper)};
        var ok=B("Verifica e installa",()=>{
            string hash=pin.Text.Trim().Replace("-","").ToUpperInvariant();
            if(hash.Length!=64||hash!=Store.Digest(file,CancellationToken.None)){Alert("L’impronta non corrisponde.");return;}
            Setup.Install(file,hash);w.Close();Alert("Aggiornamento installato. Chiudi Vela e riaprila dal nuovo collegamento sul desktop.");
        },"check",true);
        w.Content=M(Stack(T("Aggiornamento offline",19,Ink,true),M(T("Inserisci lo SHA-256 ottenuto da una fonte affidabile per la nuova versione. Il controllo verifica la corrispondenza del file e non certifica l’identità dell’autore.",14,Soft),0,10),M(pin,0,15),M(ok,0,14)),22,22,22,22);
        modal=true;try{w.ShowDialog();}finally{modal=false;}
    }
    void MoreSettings(){
        var only=Check("Importa solo file nuovi o modificati via USB",prefs.OnlyNew);
        var separate=Check("Cartella USB separata per ogni iPhone",prefs.Separate);
        var notify=Check("Mostra notifiche al termine",prefs.Notify);
        only.Click+=(s,e)=>{prefs.OnlyNew=only.IsChecked==true;Save();};
        separate.Click+=(s,e)=>{prefs.Separate=separate.IsChecked==true;Save();};
        notify.Click+=(s,e)=>{prefs.Notify=notify.IsChecked==true;Save();};
        var display=Stack(Split(T("Preferenze e accesso",17,Ink,true),B(dark?"Tema chiaro":"Tema scuro",ToggleDark,"gear")),M(only,0,12),M(separate,0,12),M(notify,0,12),M(Row(B(Auth.Enabled?"Rimuovi password":"Imposta password",Password,"lock"),M(B("Automazioni",()=>Navigate(10),"refresh"),9)),0,17));
        Add(panel,M(Box(display),0,16));
        var device=Stack(T("Dettagli aggiuntivi del telefono",16,Ink,true),M(T("Se disponibile, scegli una copia affidabile di ideviceinfo.exe. Quando colleghi un solo iPhone, Vela può leggerne modello, iOS, batteria e memoria. I campi dipendono dal dispositivo e dai driver.",13,Soft),0,6,0,10));
        if(prefs.InfoTool!="")Add(device,M(T(prefs.InfoTool,12,Soft),0,0,0,10));
        Add(device,Row(B("Seleziona ideviceinfo",()=>{
            var d=new Microsoft.Win32.OpenFileDialog{Filter="libimobiledevice|ideviceinfo.exe",CheckFileExists=true};
            if(d.ShowDialog()!=true)return;
            if(new Uri(d.FileName).IsUnc||!Path.GetFileName(d.FileName).Equals("ideviceinfo.exe",StringComparison.OrdinalIgnoreCase))throw new IOException("Scegli ideviceinfo.exe locale.");
            prefs.InfoTool=d.FileName;prefs.InfoHash=Store.Digest(d.FileName,CancellationToken.None);lastInfo="";Save();Navigate(4);
        },"folder"),M(B("Disattiva",()=>{prefs.InfoTool="";prefs.InfoHash="";Save();Navigate(4);},"",false,true),9)));
        Add(panel,M(Box(device),0,16));
        Add(panel,M(Box(Stack(T("Vela 2.0 Pro per Windows",16,Ink,true),M(T("Installa i collegamenti per il tuo utente o verifica un nuovo pacchetto locale tramite l’impronta fornita con la versione.",13,Soft),0,6,0,12),Row(B("Installa sul PC",Setup.Ask,"copy"),M(B("Aggiorna da file",UpdateApp,"refresh"),9)))),0,16));
    }
}
}
