# Vela 2.0 Pro per Windows x64

Apri Guida.html per le istruzioni d’uso. L’applicazione è indipendente da Apple ed è distribuita senza firma digitale. Il codice non scarica dipendenze né installa certificati sull’iPhone.

## Compilazione locale

Apri la cartella apps/vela in una copia scrivibile del progetto su Windows 10 o 11 a 64 bit con .NET Framework 4.8. In PowerShell, dopo aver esaminato lo script, esegui il comando seguente in questa cartella.

```powershell
.\Compila.ps1
```

Il compilatore C# di .NET Framework usa le librerie WPF e WinRT di Windows. Le risorse XAML, il ricevitore mobile e l’icona sono incorporati. VelaPro.exe è portatile. Una copia dello stesso file chiamata Installa-VelaPro.exe offre l’installazione con collegamenti per il singolo utente. Non occorre il secondo eseguibile se usi il comando Installa sul PC nelle impostazioni. Ogni compilazione locale produce una propria impronta.

## Collaudo

In una cartella di prova, con Node.js dotato di node:sqlite, esegui DatiProva.cjs una sola volta per generare MockBackupPro. I test possono essere selezionati singolarmente.

```powershell
node .\DatiProva.cjs
.\Compila.ps1 -Test
.\TestVela.exe ui local
.\TestVela.exe session
.\TestVela.exe test
.\TestVela.exe usb
```

* ui genera l’icona e le schermate dimostrative in modalità chiara e scura.
* local testa file sintetici, paginazione WinRT, trasferimenti, SHA-256, duplicati, agenda, chat, VCF, CSV, conversioni e backup artificiali. Controlla l’eventuale dicitura NON VERIFICATO per i codec di sistema.
* session esegue un test WPF senza mostrare finestre. Simula due trasferimenti e un cambio di tema.
* test esegue le prove locali più quelle su HTTPS 127.0.0.1 con il certificato della sessione e il controllo della password tramite DPAPI. Il controllo del certificato nel client di prova è circoscritto alla singola richiesta e verifica l’impronta prevista.
* usb interroga i metadati dei dispositivi Apple connessi. Non importa contenuti. La presenza di un campo non certifica che il suo valore sia specifico del modello.

I test vengono esclusi dalla compilazione normale. Le directory TestData e MockBackupPro restano nella cartella di prova. Il QR usa la versione 4-L per indirizzi ASCII fino a 78 byte.

## Organizzazione del progetto

* Program, Ui, Dashboard, Pages e Styles compongono l’interfaccia. Hero è un’illustrazione vettoriale.
* Core, Catalog, Portable, Gallery, Import e Files gestiscono dispositivi, scansione, importazioni e rapporti. Le informazioni WPD si leggono con accesso GENERIC_READ. La ripresa persistente è per file completati.
* Wifi, Qr e Telefono gestiscono l’invio in rete locale con HTTPS, token temporaneo e conferma sul PC. Il certificato temporaneo non è automaticamente attendibile su iOS.
* People, Backup e Convert leggono gli archivi locali e usano i codec disponibili. I backup cifrati non vengono decifrati. Gli schemi SQLite e le esportazioni delle app possono cambiare.
* Automation e Safety gestiscono il piano automatico attivo quando l’app è aperta, il blocco facoltativo con password, l’installazione per utente e gli aggiornamenti offline.
* Gli strumenti esterni ideviceinfo.exe e idevicebackup2.exe non sono inclusi. Chi sceglie di usarli deve selezionare eseguibili locali affidabili con le relative dipendenze. Il backup Apple guidato non richiede questi strumenti.

Impostazioni, coda e rapporti restano in %LOCALAPPDATA%\VelaPro. La cartella iniziale per i trasferimenti è %USERPROFILE%\Vela. L’installazione usa %LOCALAPPDATA%\Programs\VelaPro. Il blocco dell’interfaccia non cifra la cartella di arrivo. La versione 1 può restare installata separatamente.
