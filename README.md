# UsbViewNet – USB-Gerätebaum (wie USBView) als .NET-Bibliothek für LabVIEW

Liest den USB-Gerätebaum von Windows (Hostcontroller, Hubs, Ports, Descriptoren, COM-Port, DFU-Modus, Strom, Fehler) und stellt ihn LabVIEW als Tabelle bereit.

**Voraussetzungen:** Windows, **LabVIEW 2026 (LV26) oder neuer** (die VIs sind mit LabVIEW 2026 gespeichert und lassen sich in älteren Versionen nicht öffnen), .NET Framework 4.7.2 (ab Windows 10 enthalten). Zum Bauen: .NET SDK.

**Lizenz:** [MIT](LICENSE) – kopieren, ändern und überall verwenden erlaubt, ohne Gewähr und ohne Haftung. · **Autor:** Michael Nesensohn ([michael-nesensohn](https://github.com/michael-nesensohn)) · [Changelog](CHANGELOG.md)

- `src/UsbViewNet`       .NET-Framework-4.7.2-DLL, **AnyCPU** (eine DLL für LabVIEW 32 und 64 Bit)
- `src/UsbViewNet.Cli`   Konsole: gibt den Baum aus (Vergleich mit USBView)
- `src/UsbViewNet.Tests` xUnit-Tests (Descriptor-Parser, Tabellen)
- `src_LV`               LabVIEW-Projekt `UsbViewNet.lvproj`; die VIs liegen in `src_LV/src` (Bibliothek `USB-View.lvlib`), ein Ordner für beide Bitnesses
- `bin/Release/`         Build-Ausgabe (`UsbViewNet.dll`)

Build: `dotnet build UsbViewNet.sln -c Release` · Tests: `dotnet test src/UsbViewNet.Tests`

> **LabVIEW sperrt die DLL.** Vor dem Neubau LabVIEW komplett beenden (nicht nur das Projekt schließen).

## API (`UsbViewNet.UsbEnumerator`)

| Methode | Ergebnis |
|---|---|
| `GetDevicesTable()` | 2D-String-Array, angeschlossene Geräte und Hubs |
| `GetTreeTable()` | 2D-String-Array, gesamter Baum inkl. leerer Ports |
| `FindDevicesTable(vid, pid)` | wie oben, gefiltert (VID/PID **dezimal**, z. B. 1133 / 50013 für 046D:C35D) |
| `GetTreeText()` | Baum als eingerückter Text |
| `GetTableColumns()` | Spaltenüberschriften |
| `GetTree()`, `GetDevices()`, `FindDevices(vid,pid)` | `UsbNode[]` für .NET-Aufrufer |
| `ParseConfigDescriptor(byte[])` | geparster Configuration-Descriptor |

Tabelle: Zeile 0 = Überschriften, danach eine Zeile pro Knoten. Spalten:
`Id, ParentId, Depth, Kind, Name, Port, IsHub, Connected, ConnectionStatus, VID, PID, bcdUSB, ClassName, Speed, Manufacturer, Product, Serial, MaxPowerMa, DriverKey, Error, DeviceDescription, ComPort, Mode, PowerSource, ProblemCode, Problem, Warning`
(VID/PID/bcdUSB als Hex-Strings; neue Spalten werden nur hinten angehängt.)

- `Speed`: Low-Speed, Full-Speed, High-Speed, SuperSpeed, SuperSpeedPlus.
- `ComPort`: COM-Port des Geräts (z. B. `COM5`, bei mehreren `COM5, COM6`), leer wenn keiner vorhanden. Gelesen aus dem Registry-Wert `PortName` der Ports-Geräte, bei Verbundgeräten über das Elterngerät zugeordnet.
- `Mode`: `DFU` = Gerät im DFU-Bootloader (Schnittstelle Klasse 0xFE / Unterklasse 1 / Protokoll 2, z. B. STM32 `0483:DF11`, dann kein COM-Port); `DFU-Runtime` = Normalbetrieb mit DFU-Schnittstelle (Protokoll 1); sonst leer.
- `MaxPowerMa` / `PowerSource`: der **angeforderte** Höchststrom laut Configuration-Descriptor (bMaxPower) und die Stromquelle `Bus` (aus dem USB-Port) oder `Self` (eigene Versorgung). Der **tatsächliche** Strom ist per USB nicht auslesbar (dafür braucht es ein USB-Messgerät).
- `ProblemCode` / `Problem`: Problemcode des Geräte-Managers (`0` = in Ordnung, leer = unbekannt) mit Klartext, z. B. `28` = Treiber nicht installiert. Probleme von Kind-Geräten eines Verbundgeräts werden dem USB-Gerät zugerechnet.
- `Warning`: Sammelfeld, mehrere Meldungen durch Semikolon getrennt, leer = nichts auffällig. Enthält Port-Fehler (Enumeration fehlgeschlagen, zu wenig Strom, Überstrom, zu wenig Bandbreite, Hubs zu tief verschachtelt), Windows-Probleme und zu hohen Strombedarf (> 100 mA an einem Hub ohne eigenes Netzteil, > 500 mA bei USB 2, > 900 mA bei USB 3). Die Port-Fehler und die Strom-Warnungen sind nur auf gesunder Hardware getestet, nicht mit einem echten Fehlerfall.
- `Name`: Product-String, sonst die Windows-Gerätebeschreibung (`DeviceDescription`, Sprache des Systems).

## LabVIEW

Alle VIs liegen in `src_LV/src` (Bibliothek `USB-View.lvlib`, Projekt `src_LV/UsbViewNet.lvproj`) und haben den Aufbau
**.NET Constructor Node (`UsbViewNet.UsbEnumerator`) → Invoke Node → Close Reference**, error durchgereicht:

| VI | Invoke Node | Ein-/Ausgänge |
|---|---|---|
| `USB Get Devices.vi` | `GetDevicesTable` | Ausgang 2D-String-Array |
| `USB Get Tree.vi` | `GetTreeTable` | Ausgang 2D-String-Array |
| `USB Find Devices.vi` | `FindDevicesTable` | VID, PID (I32, dezimal) → 2D-String-Array |
| `USB Get Tree Text.vi` | `GetTreeText` | Ausgang String |
| `USB Tree Example.vi` | ruft `USB Get Tree.vi` | Beispiel: Tree-Control mit Detailfeld, COM-Port, Automatik-Aktualisierung |

Hinweise:
- Die VIs enthalten .NET-Nodes. Sie dürfen **nicht** per AIXML exportiert und wieder importiert werden
  (der Constructor-Node geht dabei verloren) – Änderungen am Diagramm nur direkt in LabVIEW.
- Einen neuen Node bekommt man nur von Hand: Constructor Node → Durchsuchen → `bin\Release\UsbViewNet.dll` → Klasse `UsbViewNet.UsbEnumerator`.
- Nach dem Neubau der DLL lädt LabVIEW die neue Version beim nächsten Öffnen. Bleiben Methoden unsichtbar, die Klasse im Node neu auswählen.
- **Mindestversion LabVIEW 2026 (LV26).** Getestet nur mit **LabVIEW 2026 32-Bit**. LabVIEW 64-Bit ist **nicht getestet**;
  die DLL selbst ist AnyCPU und läuft als 32- und als 64-Bit-Prozess (per Konsole geprüft).
- Die DLL-Pfade in den .NET-Nodes zeigen auf `bin\Release\UsbViewNet.dll`. Wer das Projekt woanders ablegt, baut die DLL
  zuerst (siehe oben) und wählt sie im Constructor Node bei Bedarf neu aus.

## Technik

Der Ablauf (Hostcontroller → Root-Hub → Ports → Hubs) und die IOCTLs folgen dem Microsoft-Beispiel
USBView (Windows-driver-samples, MIT-Lizenz). Windows-Strukturen werden als rohe Byte-Puffer mit festen
Offsets gelesen, deshalb ist der Code von der Bitness unabhängig. Geschwindigkeit USB 3 über
`IOCTL_USB_GET_NODE_CONNECTION_INFORMATION_EX_V2`.

## Offen

- Test mit LabVIEW 64-Bit
- Warnungen (Port-Fehler, Strombedarf) mit echtem Fehlerfall prüfen
- Datenübertragung (WinUSB: Control/Bulk/Interrupt) und Hot-Plug-Benachrichtigung (Phase 3)
