## Nothing Hub für Windows – v1.1.0

Inoffizielle Desktop-App zur Steuerung von Nothing-/CMF-Kopfhörern über die in Windows gekoppelte
Bluetooth-Verbindung. Kein Konto, keine Cloud, keine Telemetrie.

### Neu in v1.1.0

- **Auto-Updater:** Prüft beim Start die neueste GitHub-Veröffentlichung. Ein Banner und die neue
  Update-Karte auf der Gerät-Seite zeigen verfügbare Versionen, Downloadfortschritt und den Installationsstatus.
- **Sichere Updates:** Der Installer wird über GitHub geladen, gegen `SHA256SUMS.txt` geprüft und still im
  bisherigen Installationsordner installiert. Danach startet Nothing Hub automatisch neu. Einstellungen
  (`config.json`) und gekoppelte Geräte bleiben erhalten; eine portable Konfiguration wird gesichert.
- **UI-Fix bei getrennter Verbindung:** Der graue Systembalken über deaktivierten Options-Listen ist entfernt.
  ANC-, EQ- und Bass-Buttons, Toggles, Slider und Aktionsbuttons werden im getrennten Zustand einzeln und
  neutral grau dargestellt – ohne rotes Selected-/Fehler-Overlay.
- **Saubere Scrollbars** im dunklen Design, wenn Update-Banner oder kleine Fenster Scrollen nötig machen.

### Downloads

- **Installer (empfohlen):** `NothingHub-Setup-<Version>-win-x64.exe` – pro Benutzer, ohne Adminrechte.
- **Portabel:** `NothingHub-Portable-<Version>-win-x64.zip` – vollständig entpacken und `NothingHub.exe` starten.
- `SHA256SUMS.txt` – Prüfsummen für beide Dateien.

### Installation

1. Kopfhörer zuerst in Windows koppeln/verbinden (*Einstellungen → Bluetooth & Geräte*).
2. Installer ausführen oder das portable ZIP vollständig entpacken.
3. Die Builds sind nicht signiert: Windows SmartScreen ggf. über **Weitere Informationen → Trotzdem ausführen**.
4. Schließen/Minimieren legt Nothing Hub in den Infobereich; beenden über Tray-Symbol → **Beenden**.

### Enthalten

- Akku-/Verbindungsstatus, automatischer Reconnect, Modell- und Firmware-Info
- ANC (Aus, Transparenz, Adaptiv, Niedrig, Mittel, Hoch) und räumliches Audio (modellabhängig)
- Bass Enhance, EQ-Presets und dreibrassiger Custom-EQ (±6 dB)
- Doppelverbindung, Geräteliste, niedrige Latenz
- System-Tray, dunkles WPF-Design, Demo-Modus, externe JSON-Konfiguration
- Automatische Update-Prüfung, Download mit Fortschritt und SHA-256-Prüfung, stille Installation mit Neustart

### Upgrade von v1.0.0

v1.0.0 kennt den Updater noch nicht. Deshalb bitte **einmalig** diese v1.1.0 manuell herunterladen und
installieren. Ab v1.1.0 werden spätere Versionen direkt aus der App geladen und installiert.

### Wichtig

Das NTAPP-Protokoll ist community-dokumentiert und nicht offiziell. Die Veröffentlichung wurde automatisiert
mit Protokollvektoren, Updater-Codepfaden (Mock-Release, Download, Prüfsummenfehler, Helfer) und im
Demo-Modus getestet, **nicht an physischer Kopfhörer-Hardware**. Funktionen, die ein Gerät nicht beantwortet,
werden deaktiviert/ausgeblendet. Der Installer ist nicht code-signiert; die Update-Integrität wird über die
SHA-256-Prüfsumme aus demselben GitHub-Release geprüft. Weitere Hinweise, Konfiguration und Lizenz:
siehe [README](https://github.com/SadBoy17590274/nothing-hub-windows#readme).

Nothing Hub ist ein unabhängiges Community-Projekt und nicht mit Nothing Technology Ltd. verbunden.
