# Nothing Hub – Hinweise zu Herkunft und Lizenzen

Nothing Hub ist ein unabhängiges Community-Projekt und steht in keiner Verbindung zu Nothing Technology Ltd.
„Nothing“, „CMF“, „Nothing X“ und zugehörige Zeichen sind Marken ihrer jeweiligen Inhaber. Es werden keine
offiziellen Nothing-Assets, Schriften oder App-Teile mitgeliefert. Das App-Icon wurde eigens mit
`tools/generate_icon.py` erzeugt.

## Protokoll und Modellinformationen

Die Steuerung nutzt das von der Community dokumentierte NTAPP-RFCOMM-Protokoll. Ohne diese Vorarbeiten wäre
die App nicht möglich gewesen:

- **raffycaccia/nothing-x-desktop-unofficial** (GPL-3.0-or-later):
  https://github.com/raffycaccia/nothing-x-desktop-unofficial – Protokollnotizen, Kommando- und Modellzuordnung.
  Die eingebettete Datei `src/NothingHub/Resources/models.json` stammt aus diesem Projekt und wurde aus
  **radiance-project/ear-web** abgeleitet.
- **radiance-project/ear-web** (AGPL-3.0):
  https://github.com/radiance-project/ear-web – Modell-/EQ-Tabelle, Kommando-IDs und Verhalten der offiziellen
  App (u. a. räumliche Modi, Doppelverbindungsliste, Custom-EQ-Aufbau).
- **arslanovngc/nada** (MIT):
  https://github.com/arslanovngc/nada – verifizierte Frame-/Payload-Erkenntnisse (u. a. 16-Bit-Länge,
  Custom-EQ-Payload, Dual-Device-Flags) und Testvektoren in `VERIFIED.md`.

Der Quellcode dieses Projekts steht unter **GPL-3.0-or-later** (siehe `LICENSE`). Die aus ear-web stammende
Modelltabelle bleibt zusätzlich unter AGPL-3.0 verfügbar. Die Lizenztexte der Referenzprojekte liegen unter
`licenses/`.

## Laufzeit

Die App bindet ausschließlich .NET-/Windows-Bordmittel ein (WPF, WinRT-Bluetooth-APIs, Windows Forms
NotifyIcon). Es werden keine Laufzeitbibliotheken Dritter als NuGet-Pakete hinzugefügt. Selbst enthaltende
Builds enthalten die .NET-Laufzeit unter der MIT-Lizenz.

## Hardware-Hinweis

Die Protokoll-Codecs werden mit öffentlich dokumentierten, aufgezeichneten Frames getestet. Eine Prüfung mit
physischer Nothing-Headphone-(a)-Hardware war in der Build-Umgebung nicht möglich. Funktionen werden nur
angezeigt bzw. freigeschaltet, wenn das Gerät die jeweilige Abfrage nicht leer beantwortet; ein nicht
unterstütztes Kommando wird ausgeblendet oder deaktiviert.
