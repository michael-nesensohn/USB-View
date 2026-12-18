# Changelog

Alle wichtigen Änderungen an diesem Projekt stehen in dieser Datei.
Das Format folgt [Keep a Changelog](https://keepachangelog.com/de/1.1.0/), die Versionierung [Semantic Versioning](https://semver.org/lang/de/).

## [Unreleased]

## [0.1.0] - 2026-12-18

Erste Version.

### Hinzugefügt
- .NET-Framework-4.7.2-Bibliothek `UsbViewNet` (AnyCPU, für LabVIEW 32 und 64 Bit) mit USB-Gerätebaum nach dem Vorbild von Microsofts USBView: Hostcontroller, Root-Hubs, verschachtelte Hubs, Ports.
- Auslesen von Device- und Configuration-Descriptor (Klasse, Version, Strings, Schnittstellen, Endpoints) und der Geschwindigkeit inkl. SuperSpeed und SuperSpeedPlus.
- Gerätename aus der Windows-Gerätebeschreibung, wenn das Gerät keine Strings liefert.
- API für LabVIEW als 2D-String-Tabelle: `GetDevicesTable`, `GetTreeTable`, `FindDevicesTable(vid, pid)`, dazu `GetTreeText` und `GetTableColumns`; für .NET-Aufrufer `GetTree`, `GetDevices`, `FindDevices`, `ParseConfigDescriptor`.
- Tabellenspalte `ComPort`: COM-Port des Geräts (auch bei Verbundgeräten).
- Tabellenspalte `Mode`: Erkennung von DFU-Bootloader (`DFU`) und Normalbetrieb mit DFU-Schnittstelle (`DFU-Runtime`).
- Tabellenspalten `MaxPowerMa` und `PowerSource`: angeforderter Strom und Stromquelle (Bus oder eigene Versorgung).
- Tabellenspalten `ProblemCode`, `Problem` und `Warning`: Fehlermeldungen aus dem Geräte-Manager, Port-Fehler (zu wenig Strom, Überstrom, Bandbreite …) und zu hoher Strombedarf.
- Konsolenprogramm `UsbViewNet.Cli` und xUnit-Tests (Parser, Tabellen).
- LabVIEW-Projekt mit Wrapper-VIs (`USB Get Devices`, `USB Get Tree`, `USB Find Devices`, `USB Get Tree Text`) inklusive Beschreibung und Icon, sowie das Beispiel `USB Tree Example.vi` mit Tree-Control, COM-Port-Anzeige und Detailfeld.

### Bekannte Einschränkungen
- Getestet nur mit LabVIEW 2026 (32 Bit); LabVIEW 64 Bit ist nicht getestet.
- Die Warnungen zu Port-Fehlern und Strombedarf sind nur auf Hardware ohne Fehler geprüft.
- Der Stromwert ist der angeforderte Höchststrom, nicht der tatsächliche Verbrauch.
- Nur Lesen und Anzeigen; Datenübertragung (WinUSB) und Hot-Plug sind nicht enthalten.

[Unreleased]: https://github.com/michael-nesensohn/USB-View/compare/v0.1.0...HEAD
[0.1.0]: https://github.com/michael-nesensohn/USB-View/releases/tag/v0.1.0
