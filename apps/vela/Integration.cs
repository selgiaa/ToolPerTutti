// SPDX-License-Identifier: GPL-3.0-only
#if TEST
using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;
namespace Vela {
public partial class Ui {
    public bool Simulated;
    async Task WaitIdle(){
        for(int i=0;i<500;i++){
            if(!busy)return;
            await Task.Delay(50);
        }
        throw new TimeoutException("Attività non terminata");
    }
    async Task Simulate(){
        try{
            prefs.Folder=Store.Sub(Store.Home,"Copia");
            FakeConnected();
            Guided(false);
            Navigate(0);
            string origin=Store.Sub(Store.Home,"Origine");
            var bytes=new byte[1048579];new Random(73).NextBytes(bytes);
            File.WriteAllBytes(Path.Combine(origin,"prova.MOV"),bytes);
            File.WriteAllBytes(Path.Combine(origin,"prova-2.MOV"),bytes);
            var folder=await Windows.Storage.StorageFolder.GetFolderFromPathAsync(origin).WaitFor(CancellationToken.None);
            await Task.Run(()=>Usb.Walk(folder,"",0,library,CancellationToken.None,(n,name)=>{},issues));
            scanned=library.Count==2;UpdateSelection();Navigate(0);
            if(!scanned)throw new IOException("Scansione non riuscita");
            StartCopy(library);await WaitIdle();
            var history=Store.Get<List<Record>>("cronologia.json");
            if(history.Count!=1||history[0].Copied!=1||history[0].Skipped!=1||history[0].Failed!=0)throw new IOException("Prima copia non riuscita");
            Navigate(7);StartCopy(library);await WaitIdle();
            history=Store.Get<List<Record>>("cronologia.json");
            if(history.Count!=2||history[0].Copied!=0||history[0].Skipped!=2||history[0].Failed!=0)throw new IOException("Seconda copia non incrementale");
            ToggleDark();Navigate(4);Navigate(7);await Task.Delay(180);
            Simulated=true;
        }catch(Exception e){Console.WriteLine(e);}
        finally{busy=false;window.Close();}
    }
}
}
#endif
