<p align="center"><img src="ToolPerTutti.png" width="82" alt=""></p>
<h1 align="center">ToolPerTutti</h1>
<p align="center">Programmi gratuiti e open source per le cose che fai ogni giorno.</p>

## Vela · Da iPhone a Windows

Scegli foto e video, copiali sul PC e verifica il risultato. Vela lascia gli originali sull’iPhone e può riconoscere file identici anche se hanno nomi diversi.

**[Scarica Vela 2.0 Pro per Windows x64](https://github.com/selgiaa/ToolPerTutti/releases/download/vela-v2.0.0-beta.1/VelaPro-2.0.0-beta.1-Windows-x64.zip)** · [Note e impronta SHA-256](https://github.com/selgiaa/ToolPerTutti/releases/tag/vela-v2.0.0-beta.1) · [Codice sorgente](apps/vela)

> **Beta 1 per Windows 10 e 11 a 64 bit** · Richiede .NET Framework 4.8. Anche le funzioni Pro sono gratuite. L’eseguibile è senza firma digitale. Il trasferimento completo da un iPhone fisico è ancora da collaudare. Inizia con pochi file di prova e conserva sempre gli originali.

![Panoramica di Vela con dati di esempio](Vela.png)

*Schermata dimostrativa con dati simulati.*

### La prima copia

1. Dal PC estrai lo ZIP e apri **VelaPro.exe**. Trovi la guida completa in **Guida.html**.
2. Collega l’iPhone con un cavo dati, sbloccalo e autorizza il PC se richiesto. Se Windows non lo rileva, verifica i driver con [Dispositivi Apple](https://apps.microsoft.com/detail/9np83lwlpz9k).
3. Scegli **Importa via USB → Scansiona iPhone**. Seleziona pochi file e controlla la cartella di destinazione.
4. Premi **Copia sul PC**. Apri qualche file e usa **Cronologia → Verifica** per controllare i dati registrati nel rapporto.

### Cosa puoi trasferire

| Metodo | Cosa puoi fare | Limite da conoscere |
| --- | --- | --- |
| USB | Copia foto, video e file che iOS rende visibili a Windows | Gli originali presenti solo in iCloud possono mancare |
| Wi-Fi | Invia da Safari i file che scegli sulla stessa rete privata | Il certificato locale può essere rifiutato. Se non riesci a verificarlo, usa USB |
| Backup | Avvia la procedura Apple e archivia backup locali | Per ripristinare il telefono usa gli strumenti Apple. Vela non decifra i backup |
| Esportazioni | Leggi dati compatibili dei backup in chiaro e importa chat WhatsApp già esportate | Disponibilità e formati dipendono da iOS e dalle app |
| Conversioni | Crea copie JPEG o MP4 sul PC | Alcuni formati richiedono codec di Windows |

Vela è un progetto indipendente. L’obiettivo è supportare iPhone 13 e successivi. La compatibilità con ciascun modello e versione di iOS è ancora da verificare. Per app, impostazioni e dati protetti consulta la [guida Apple al backup](https://support.apple.com/it-it/108967).

### Privacy e verifiche

I trasferimenti avvengono sul PC o sulla rete locale. Il blocco dell’interfaccia non cifra i file esportati. I rapporti possono contenere percorsi e nomi dei file. Evita di pubblicarli. Non disattivare le protezioni di Windows. Puoi controllare il codice e [compilare Vela](apps/vela/LEGGIMI.md).

### Quale problema vuoi risolvere?

[Proponi un’app o segnala un problema](https://github.com/selgiaa/ToolPerTutti/issues/new). Descrivi cosa volevi fare, i passaggi e il risultato. Per Vela aggiungi versione di Windows, modello di iPhone, versione iOS e metodo di trasferimento. Ometti nomi, seriali, indirizzi di rete, schermate personali, backup e codici QR.

[Come contribuire](CONTRIBUTING.md) · [GNU GPL versione 3](LICENSE) · © 2026 ToolPerTutti contributors. Software libero distribuito senza garanzia.
