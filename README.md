# Pomodoro Timer

Ein schlanker, **portabler** Pomodoro-Timer für Windows 10/11 – ein einziges
EXE, kein Install, keine Admin-Rechte, keine Netzwerkverbindung.

- **Fokus / Kurze Pause / Lange Pause** (Standard 25 / 5 / 15 Min.)
- Zykluslogik: lange Pause nach 4 Fokusphasen (anpassbar, 1–12)
- **System-Tray**: läuft im Hintergrund weiter, Tooltip mit Restzeit,
  Kontextmenü (Öffnen, Start/Pause, Mini-Modus, Einstellungen, Beenden)
- **Desktop-Benachrichtigungen** (WinRT-Toast, Fallback: Tray-Balloon → Taskbar-Blitz),
  optional **Sound-Signale** (unterschiedlich für Fokus-/Pausen-Ende) – beides abschaltbar
- **Mini-Modus**: kleines Fenster mit Zeit + Start/Pause, optional immer vorn
- **Tagesstatistik** (lokal, ohne Cloud): heute abgeschlossene Fokusphasen + Fokuszeit
- **Design**: Hell/Dunkel/System, Farben und Typografie nach dem
  *ADVANCED UNIBYTE 2026*-Styleguide (siehe `docs/styleguide.json`)

---

## Systemvoraussetzungen

| | |
|---|---|
| Betriebssystem | Windows 10 (2004, Build 19041) oder neuer, Windows 11 |
| .NET | **Keine** Installation nötig – die EXE ist self-contained |
| Installation/Admin | Nicht erforderlich (läuft komplett im Benutzerprofil) |
| Netzwerk | Wird nicht benötigt (Offline-Betrieb) |
| Größe | ca. 150–190 MB (EXE enthält die .NET-Laufzeitumgebung) |

## Starten

Die Datei `release\win-x64\PomodoroTimer.exe` auf einen beliebigen Ort kopieren
(z. B. USB-Stick, Desktop) und starten. Alles, was die App speichert, liegt im
Benutzerprofil:

```
%LOCALAPPDATA%\PomodoroTimer\settings.json   (Einstellungen)
%LOCALAPPDATA%\PomodoroTimer\stats.json      (Tagesstatistik + Zyklusfortschritt)
%TEMP%\PomodoroTimer\*.wav                   (generierte Signal-Töne, kurzlebig)
```

## Build aus dem Quellcode

Voraussetzung: **.NET SDK 10** (`dotnet` auf dem Pfad).

```powershell
.\build.ps1            # Unit-Tests + Release-Publish
.\build.ps1 -SkipTests # nur Publish
```

Ergebnis: `release\win-x64\PomodoroTimer.exe` (self-contained, Single File,
win-x64). Alternativ per Befehl:

```powershell
dotnet test tests\Pomodoro.Core.Tests
dotnet publish src\Pomodoro.App -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:EnableCompressionInSingleFile=true -o release\win-x64
```

Projektstruktur:

```
Pomodoro.slnx
├── src\Pomodoro.Core          UI-freie Kernlogik (Timer-Engine, Modelle, Persistenz)
├── src\Pomodoro.App           WPF-App (Views, ViewModels, Services, Tray)
├── tests\Pomodoro.Core.Tests  Unit-Tests (xUnit) – 39 Tests
└── tools\IconGen              einmaliges Tool: erzeugt src\Pomodoro.App\Assets\app.ico
```

---

## Timer-Semantik (wichtig)

Der Timer arbeitet **deadline-basiert**, nicht durch Sekundenzählung: Beim Start
werden zwei Zielzeitpunkte festgelegt – eine **monotone Uhr**
(QueryPerformanceCounter) und eine **echte Uhrzeit** (UTC). Die angezeigte
Restzeit ist das Minimum aus beiden. Konsequenzen:

| Situation | Verhalten |
|---|---|
| Fenster minimiert, hoher CPU-Last | Kein Einfluss – die Deadline läuft exakt weiter |
| **Windows-Sleep/Ruhezustand** | Die monote Uhr friert ein, die echte Uhr läuft weiter. Verstrichene **Realzeit zählt**: eine Phase kann während des Sleeps ablaufen und wird nach dem Aufwachen sofort abgewickelt |
| **Systemzeit wird zurückgestellt** | Ignoriert – die monote Uhr bleibt maßgebend, der Timer bleibt stabil |
| **Systemzeit wird nach vorn geschoben** | Die Phase endet entsprechend früher (**Realzeit-Semantik**, bewusst so dokumentiert) |

Weitere Regeln:

- **Überspringen / Zurücksetzen** gibt **keinen Statistik-Credit** – nur
  natürlich abgeschlossene Fokusphasen zählen in die Tagesstatistik.
- Der **Zyklus-Zähler** wird nur bei natürlichem Fokus-Ende erhöht und
  zurückgesetzt, wenn die lange Pause endet (irgendwie) oder manuell in den
  Fokus gewechselt wird, während die lange Pause aussteht. Der Fortschritt
  übersteht Neustarts (persistiert in `stats.json`).
- **Einstellungen** (Dauern) wirken für die *nächste* Phase; eine laufende
  Phase behält ihre Startdauer.

## Einstellungen

Alle Einstellungen (Zeiten, Zykluslänge, Auto-Start, Sound, Benachrichtigungen,
Tray-Start, Topmost, Schließ-Verhalten, Design Hell/Dunkel/System) liegen im
Dialog **Einstellungen** und werden sofort nach dem Speichern wirksam und
persistiert.

## Design

- **Farben** exakt aus dem Styleguide: Fokus = AU-Türkis `#009BB8`,
  Pausen = AU-Pink `#E50051`, Text Dunkel `#003243` / Hell `#FFFFFF`,
  Flächen Hell `#FFFFFF`/`#F2F7F9`, Dunkel `#003243` (Details in
  `src\Pomodoro.App\Resources\Theme.*.xaml`).
- **Typografie**: *AU Facit* (Light für die Timerziffern, Semibold für Labels),
  wo installiert; automatischer Fallback auf Segoe UI. **Die Schrift wird nicht
  mitgeliefert** (lizenschutzbedingt).
- **Kein Logo-Branding**: bewusst neutral; das App-Icon ist ein eigenständiges
  Funktions-Glyph (Timer), gezeichnet in den Markenfarben.
- Raster: 8-px-Abstände, 12-px-Rundungen (dokumentierte Ergänzungen zum Styleguide).

## Bekannte Einschränkungen

- Die Schrift *AU Facit* wird nicht eingebettet (Lizenz) – ohne Installation
  greift der Segoe-UI-Fallback.
- Self-contained Single-File-EXE ist bewusst groß (Laufzeitumgebung inklusive);
  dafür läuft sie ohne jede Installation auf jeder kompatiblen Maschine.
- WinRT-Toasts sind ab Windows 10 2004 verfügbar; ältere Systeme erhalten den
  Tray-Balloon- bzw. Taskbar-Fallback.
- Die App hält während des Betriebs ein Tray-Icon; „Beenden“ im Tray-Menü
  beendet den Prozess.

## Testen

```powershell
dotnet test tests\Pomodoro.Core.Tests
```

39 Tests decken u. a. ab: Zähllogik (monoton/wall), Pause/Resume, Sleep-
Simulation, Uhr-Return/-Forward, Zykluslauf inkl. langer Pause, Skip-Ohne-
Credit, manueller Phasenwechsel, Settings-Clamping, Tag-Rollover der Statistik,
atomare JSON-Persistenz (inkl. korrupter Datei) und Single-Instance-Verhalten.
# pomo
