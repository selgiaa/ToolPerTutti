// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Windows;
using System.Threading;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Reflection;
[assembly:System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8")]
[assembly:AssemblyTitle("Vela 2.0 Pro")]
[assembly:AssemblyInformationalVersion("2.0.0-beta.1")]
[assembly:AssemblyCopyright("Copyright (C) 2026 ToolPerTutti contributors - GPL-3.0-only")]
[assembly:AssemblyDescription("Trasferimento locale da iPhone a Windows")]
[assembly:AssemblyProduct("Vela Pro")]
[assembly:AssemblyVersion("2.0.0.0")]
[assembly:DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
namespace Vela {
public static class Program {
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]static extern bool SetDllDirectory(string dir);
    [STAThread] public static void Main(){
        SetDllDirectory("");
        Thread.CurrentThread.CurrentCulture=CultureInfo.GetCultureInfo("it-IT");
        Thread.CurrentThread.CurrentUICulture=CultureInfo.GetCultureInfo("it-IT");
        if(System.IO.Path.GetFileName(Setup.Current).StartsWith("Installa-Vela",StringComparison.OrdinalIgnoreCase)){
            try{Setup.Ask();}catch(Exception ex){MessageBox.Show(ex.Message,"Vela Pro");}return;
        }
        bool first;
        using(var mutex=new Mutex(true,@"Local\VelaTransfer.v2",out first)){
            if(!first){MessageBox.Show("Vela è già in esecuzione. Controlla la barra delle applicazioni.","Vela");return;}
            try{
                var app=new Application();
                app.DispatcherUnhandledException+=(s,e)=>{MessageBox.Show("Operazione non riuscita.\n"+e.Exception.Message,"Vela");e.Handled=true;};
                Ui.LoadStyles();new Ui().Start();
            }catch(Exception e){MessageBox.Show("Avvio di Vela non riuscito.\n"+e.Message,"Vela");}
        }
    }
}
}
