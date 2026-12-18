## Nothing Hub für Windows – MVP

Inoffizielle Desktop-App zur Steuerung von Nothing-/CMF-Kopfhörern über die in Windows gekoppelte
Bluetooth-Verbindung. Kein Konto, keine Cloud, keine Telemetrie.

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

### Wichtig

Das NTAPP-Protokoll ist community-dokumentiert und nicht offiziell. Die Veröffentlichung wurde automatisiert
mit Protokollvektoren und im Demo-Modus getestet, **nicht an physischer Kopfhörer-Hardware**. Funktionen, die
ein Gerät nicht beantwortet, werden deaktiviert/ausgeblendet. Weitere Hinweise, Konfiguration und Lizenz:
siehe [README](https://github.com/SadBoy17590274/nothing-hub-windows#readme).

Nothing Hub ist ein unabhängiges Community-Projekt und nicht mit Nothing Technology Ltd. verbunden.
