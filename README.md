# Nothing Hub für Windows

[![Windows CI](https://github.com/SadBoy17590274/nothing-hub-windows/actions/workflows/ci.yml/badge.svg)](https://github.com/SadBoy17590274/nothing-hub-windows/actions/workflows/ci.yml)
[![Latest release](https://img.shields.io/github/v/release/SadBoy17590274/nothing-hub-windows?display_name=tag)](https://github.com/SadBoy17590274/nothing-hub-windows/releases/latest)
[![License: GPL-3.0-or-later](https://img.shields.io/badge/license-GPL--3.0--or--later-blue.svg)](LICENSE)

Inoffizielle Windows-Desktop-App zur Steuerung von **Nothing-** und **CMF-Kopfhörern** über die bereits in
Windows gekoppelte Bluetooth-Verbindung. Dunkles, reduziertes WPF-Interface, System-Tray, anpassbare
Konfigurationsdatei – ohne Konto, Cloud oder Telemetrie.

<p align="center">
  <img src="docs/screenshots/overview.png" width="840" alt="Nothing Hub – Übersicht (Demo-Modus)">
</p>

> Die Screenshots zeigen den **Demo-Modus** mit simulierten Daten. Der echte Modus nutzt den
> Bluetooth-RFCOMM-Dienst des Kopfhörers.

## Download & Installation

**Empfohlen – Installer:** Öffne die [neuesten Releases](https://github.com/SadBoy17590274/nothing-hub-windows/releases/latest),
lade `NothingHub-Setup-1.1.0-win-x64.exe` herunter und starte sie. Die Installation erfolgt pro Benutzer
(kein Administrator nötig) und legt eine Verknüpfung im Startmenü an; eine Desktop-Verknüpfung ist optional.

**Alternativ – portabel:** Lade `NothingHub-Portable-1.1.0-win-x64.zip` herunter, entpacke den kompletten
Ordner und starte `NothingHub.exe`.

> **Von v1.0.0 kommend:** Bitte einmalig die neue v1.1.0 herunterladen und installieren. Ab v1.1.0 übernimmt
> der integrierte Auto-Updater alle weiteren Versionen.

> Die Dateien sind nicht signiert. Windows SmartScreen kann deshalb einmal nachfragen:
> **Weitere Informationen → Trotzdem ausführen**. Der Quellcode und der Cloud-Build sind öffentlich.

**Vor dem ersten Start:** Kopfhörer in Windows koppeln und verbinden
(*Einstellungen → Bluetooth & Geräte*). Nothing Hub koppelt nicht selbst und fordert keine PIN an. Es sucht
gekoppelte Geräte mit dem Nothing-Steuerdienst (NTAPP, `aeac4a03-dff5-498f-843a-34487cf133eb`), verbindet
sich per RFCOMM und fragt die Funktionen ab. Schließen oder Minimieren legt die App in den Infobereich
(System-Tray). Endgültig beenden über das Tray-Symbol → **Beenden**.

## Funktionen

| Bereich | Umsetzung |
|---|---|
| **Bluetooth & Status** | Findet gekoppelte Nothing-/CMF-Geräte mit NTAPP-Dienst, hält eine RFCOMM-Verbindung, verbindet automatisch neu und zeigt Verbindungsstatus, Modell, Firmware und Akku in % (L/R/Case bzw. ein Akku bei Over-Ears), inkl. Ladehinweis. |
| **Geräuschunterdrückung** | Aus, Transparenz, Adaptiv, Niedrig, Mittel, Hoch – abhängig von der nicht-leeren Antwort des Geräts. |
| **Räumliches Audio** | Modellabhängig: z. B. Konzert/Theater/Aus beim Nothing Headphone (a) (B186), Head Tracking/Fixiert bei B170, laut Modell-Tabelle. |
| **Bass Enhance** | Ein/Aus und Stufen (B186: drei Stufen; viele andere Modelle: fünf). |
| **Equalizer** | Modell-Presets (z. B. Balanced, More Bass, Voice, Custom) plus dreibrassiger Custom-EQ (±6 dB) mit Pregain gegen Übersteuerung. |
| **Zusätzliche Optionen** | Doppelverbindung ein/aus, Liste bekannter Geräte, niedrige Latenz, Geräteinformationen, Bluetooth-Einstellungen öffnen. |
| **Automatische Updates** | Prüft beim Start die neuesten GitHub-Releases, zeigt verfügbare Versionen als Banner und auf der Gerät-Seite an, lädt den Installer mit Fortschritt, prüft die SHA-256-Prüfsumme und installiert still im Hintergrund. |
| **Tray & Design** | Eigene dunkle Oberfläche, Minimieren/Schließen in den Infobereich, Tray-Menü, Demo-Modus. |

Weitere Screenshots: [Klang & EQ](docs/screenshots/sound.png) · [Gerät & Info](docs/screenshots/device.png) ·
[Update verfügbar](docs/screenshots/update-available.png) · [Getrennter Zustand](docs/screenshots/disconnected.png) ·
[Deaktivierte Klangregler](docs/screenshots/disconnected-controls.png)

## Automatische Updates

Ab v1.1.0 prüft Nothing Hub beim Start automatisch die neueste Veröffentlichung auf GitHub
(`releases/latest`). Ist eine neuere Version verfügbar, erscheint oberhalb der Seite ein Hinweisbanner mit
**Update herunterladen**; auf der Gerät-Seite stehen zusätzlich der aktuelle Stand, ein manueller
**Nach Updates suchen**-Button und der Downloadfortschritt. Nach erfolgreichem Download wechselt die
Schaltfläche zu **Installieren & neu starten**.

So läuft das Update ab:

1. Die App lädt ausschließlich das Windows-Installer-Asset (`NothingHub-Setup-<Version>-win-x64.exe`) aus
   dem Release in einen Update-Ordner (bevorzugt `%LOCALAPPDATA%\NothingHub\updates`).
2. Sie lädt `SHA256SUMS.txt` aus demselben Release und vergleicht die SHA-256-Prüfsumme. Bei Abweichung
   wird die Datei gelöscht und nichts installiert.
3. Ein kleiner, fensterloser Helfer (Kopie der aktuellen EXE im Update-Ordner, damit die Zieldatei nicht
   gesperrt ist) beendet die App, startet den Installer still mit `/VERYSILENT` im bisherigen
   Installationsordner und wartet auf dessen Abschluss.
4. Der Helfer startet Nothing Hub anschließend automatisch neu. Die Konfiguration unter
   `%APPDATA%\NothingHub\config.json` bleibt unberührt; eine portable Konfiguration im Installationsordner
   wird vor dem Update gesichert und danach wiederhergestellt. Die in Windows gekoppelten Geräte werden
   ohnehin nicht verändert.

Die Update-Prüfung lässt sich in der Konfiguration steuern:

```json
"updates": {
  "enabled": true,
  "checkOnStartup": true,
  "checkDelaySeconds": 4,
  "apiUrl": "https://api.github.com/repos/SadBoy17590274/nothing-hub-windows/releases/latest",
  "releasesPage": "https://github.com/SadBoy17590274/nothing-hub-windows/releases/latest"
}
```

Für das Update wird kein GitHub-Konto benötigt. Die öffentliche GitHub-API kann anonyme Anfragen
ratenlimitieren; in diesem Fall zeigt die Update-Karte den Fehler an und ein späterer manueller Versuch
funktioniert wieder. Der Installer ist – wie die App – nicht code-signiert; die Integrität wird über die
SHA-256-Prüfsumme aus demselben GitHub-Release abgesichert. Update-Protokolle landen im Update-Ordner
(`install.log`, `update.log`).

## Konfiguration

Beim ersten Start legt die App `%APPDATA%\NothingHub\config.json` an. Der tatsächlich verwendete Pfad steht
unter **Gerät & Info → Konfiguration**; der Button *Konfigurationsordner öffnen* führt dorthin. Ist AppData
nicht beschreibbar, wird `%LOCALAPPDATA%\NothingHub\config.json` oder `config\app-config.json` neben der Exe
verwendet (portabel).

In der JSON-Datei lassen sich u. a. anpassen:

- `theme`: Farben (`background`, `surface`, `accent`, `textPrimary`, …)
- `texts`: Titel, Labels, Buttons, Status- und Tray-Texte
- `ancModes`: Reihenfolge und Beschriftung der ANC-Buttons
- `spatialModes.labels` / `bassLevels` / `eq.bandLabels`: Beschriftungen
- `behavior`: Fenstergröße, Poll-/Reconnect-Intervall, Timeout, Tray-Verhalten, Start minimiert, EQ-Standardwerte
- `app`, `links`: Anzeigename, GitHub-/Bluetooth-Links
- `updates`: automatische Update-Prüfung, Verzögerung, API- und Release-URL
- `texts.update`: Beschriftungen und Statusmeldungen der Update-Oberfläche

Nach Änderungen die App bitte neu starten. Fehlerhafte JSON-Dateien werden nicht überschrieben: Die App
startet mit den eingebetteten Standardwerten und zeigt einen Hinweis auf der Gerät-Seite.

## Kompatibilität und Grenzen

- **Inoffiziell:** Das NTAPP-Protokoll ist nicht von Nothing veröffentlicht. Die Codecs und Kommandos folgen
  der genannten Community-Dokumentation; die Testvektoren werden per `--self-test` geprüft.
- **Keine physische Hardwareprüfung in dieser Build-Umgebung:** Die App wurde hier mit simulierten Daten
  (Demo-Modus) und gegen die aufgezeichneten Protokollvektoren getestet, nicht an einem realen Headphone (a).
  Modell-/Firmware-Varianten können einzelne Kommandos anders beantworten. Nicht unterstützte Abfragen werden
  erkannt und die zugehörigen Bedienelemente deaktiviert bzw. ausgeblendet.
- **Nur Steuerung, kein Pairing:** Die Kopfhörer müssen in Windows gekoppelt sein und eingeschaltet sein.
  Nothing Hub greift nicht auf die Windows-Audiogeräteverwaltung ein.
- **Kein offizielles Nothing X:** Keine Firmware-Updates, Gesten-Programmierung, Ohrpassung, räumliche
  Audio-Modi jenseits der oben genannten Protokollantworten. Für die Bluetooth-Steuerung werden keine Daten
  an das Internet gesendet; nur die Update-Prüfung kontaktiert die GitHub-Release-API.
- **Updater:** Die automatische Installation setzt voraus, dass der Release einen
  `NothingHub-Setup-*.exe` und `SHA256SUMS.txt` enthält (der mitgelieferte Release-Workflow tut das). Die
  Update-Installation erfolgt still im aktuellen Installationsordner; bei manuell umbenannten oder
  verschobenen EXE-Dateien bitte den Installer einmal manuell ausführen.
- Voraussetzung: Windows 10 (64 Bit, Build 17763+) oder Windows 11 mit Bluetooth. Die Releases sind
  selbstenthalten und benötigen keine separate .NET-Installation.

## Demo & Diagnose

```powershell
NothingHub.exe --demo                 # Oberfläche mit simuliertem Nothing Headphone (a)
NothingHub.exe --self-test            # 36 Protokoll-, Katalog- und Updater-Helfertests, Exitcode 0 bei Erfolg
NothingHub.exe --minimized            # direkt in den Infobereich starten
NothingHub.exe --render-preview docs  # Demo-Screenshots (overview/sound/device.png) erzeugen
NothingHub.exe --render-preview docs --with-update   # Update-Banner/-Karte im Demo-Modus rendern
NothingHub.exe --render-preview docs --offline       # getrennten Zustand (NT LINK) rendern
NothingHub.exe --update-selftest C:\Temp\probe       # echten GitHub-Check + Download + Prüfsumme testen, ohne zu installieren
```

## Entwicklung & Release-Pipeline

Voraussetzungen: Windows 10/11 x64, [.NET 10 SDK](https://dotnet.microsoft.com/download), Git; für den
Installer [Inno Setup 6](https://jrsoftware.org/isinfo.php).

```powershell
dotnet restore src/NothingHub/NothingHub.csproj
dotnet build src/NothingHub/NothingHub.csproj -c Release --no-restore
& .\src\NothingHub\bin\Release\net10.0-windows10.0.19041.0\NothingHub.exe --self-test

# Selbstenthaltene Single-File-EXE
dotnet publish src/NothingHub/NothingHub.csproj -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true `
  -p:DebugType=none -p:DebugSymbols=false -o artifacts\publish

# Installer (Beispiel 1.1.0)
& 'C:\Program Files (x86)\Inno Setup 6\ISCC.exe' /DMyAppVersion=1.1.0 installer\NothingHub.iss
```

- [`.github/workflows/ci.yml`](.github/workflows/ci.yml): Restore, Build und `--self-test` bei jedem Push auf
  `main` und für Pull Requests.
- [`.github/workflows/release.yml`](.github/workflows/release.yml): bei Tags `v*` (z. B. `git tag v1.0.0 &&
  git push origin v1.0.0`) oder manuellem Start. Baut selbstenthaltene EXE, portables ZIP und Inno-Installer,
  erzeugt SHA-256-Prüfsummen und veröffentlicht alles als GitHub Release. Der Build läuft komplett auf
  `windows-latest`, es wird kein lokaler Rechner benötigt.

**Aufbau:** `AppConfig` (JSON + Theme-Ressourcen) · `Protocol` (Framing, CRC, Payload-Codecs) ·
`NothingLink` (WinRT-RFCOMM, Reconnect, Feature-Erkennung) · `DemoLink` (In-Memory-Backend) ·
`UpdateService` (GitHub-API, Download, SHA-256) · `UpdateApplier` (fensterloser Installationshelfer) ·
`MainViewModel` · WPF-Views und `TrayService`. `src/NothingHub/Resources/models.json` enthält die
Modell-/EQ-Tabelle; die Modellzuordnung ist in `DeviceCatalog` ergänzt.

## Danksagung & Lizenz

Protokollwissen und Modelltabelle: [nothing-x-desktop-unofficial](https://github.com/raffycaccia/nothing-x-desktop-unofficial),
[ear-web](https://github.com/radiance-project/ear-web), [nada](https://github.com/arslanovngc/nada).
Details und Lizenztexte: [NOTICE.md](NOTICE.md).

Dieses Projekt steht unter **GPL-3.0-or-later** – siehe [LICENSE](LICENSE). Nichts davon ist offiziell mit
Nothing Technology Ltd. verbunden oder von ihr unterstützt.
