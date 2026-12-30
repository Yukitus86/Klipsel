# Klipsel

Kurze Bildschirmclips für Bug-Reports: Tastenkombination drücken, Bereich aufziehen, Clip in den KI-Chat einfügen.
Eine einzelne EXE für Windows 11, ohne Installation, ohne Adminrechte, ohne Cloud.

**Download:** `Klipsel.exe` unter [Releases](../../releases/latest).

<img src="design/icons/1-sucher.svg" width="96" alt="Klipsel-Icon">

![Animation: Strg + Alt + R drücken, Bereich mit der Maus aufziehen, die Aufnahme läuft mit Countdown, dann den Clip kopieren](docs/screenshots/ablauf.gif)

## Benutzung

1. `Klipsel.exe` starten. Die App läuft danach im Infobereich.
2. **Strg + Alt + R** drücken (änderbar).
3. Auswählen:
   - **Ziehen:** freier Bereich
   - **Klick:** Fenster unter dem Mauszeiger, auf dem Desktop der ganze Bildschirm
   - **Karte in der Liste:** Fenster oder Bildschirm, auch verdeckte und minimierte Fenster (sie werden nach vorn geholt)
   - **Esc** oder Rechtsklick: abbrechen
4. Die Aufnahme startet sofort und endet nach der eingestellten Dauer. Vorher beenden: dieselbe Tastenkombination oder „Fertig“.
5. In der Vorschau:

| Aktion | Taste | Wirkung |
|---|---|---|
| Clip kopieren | Strg + C | Speichert und kopiert die MP4-Datei |
| Als Bild kopieren | Strg + B | 9 Einzelbilder mit Zeitstempel in einem Bild, für KIs ohne Videoeingabe |
| Speichern | Strg + S | Speichert in den eingestellten Ordner |
| Neu aufnehmen | Strg + R | Gleicher Bereich, gleiche Dauer |
| Pause, Bild für Bild | Leertaste, Pfeiltasten | |

Das Video lässt sich auch mit der Maus direkt in einen Chat ziehen.
Nicht gespeicherte Clips bleiben einen Tag unter „Letzte Aufnahmen“ im Tray-Menü.

## Screenshots

**Freien Bereich aufziehen**

![Ein Bereich wird mit der Maus aufgezogen, der Rest des Bildschirms ist abgedunkelt](docs/screenshots/bereich.png)

**Fenster oder Bildschirm aus der Liste wählen**

![Auswahl mit hervorgehobenem Fenster und Fensterliste am unteren Rand](docs/screenshots/fensterliste.png)

**Aufnahme mit Rahmen und Countdown** (beides ist im Video nicht zu sehen)

![Laufende Aufnahme mit rotem Rahmen und Countdown darunter](docs/screenshots/aufnahme.png)

**Vorschau und Einstellungen**

<img src="docs/screenshots/vorschau.png" width="500" alt="Vorschau mit Wiedergabe und den Knöpfen Clip kopieren, Als Bild kopieren und Speichern"> <img src="docs/screenshots/einstellungen.png" width="320" alt="Einstellungen mit Tastenkombination, Dauer, Bildrate, Qualität und Speicherort">

<sub>Die Bilder zeigen die echte Oberfläche mit Demo-Inhalt.</sub>

## Gut zu wissen

- Aufgenommen wird die Stelle auf dem Bildschirm. Wird ein Fenster während der Aufnahme verschoben, wandert der Bereich nicht mit.
- Bereiche unter 160 × 96 Pixeln werden vergrößert, über 4096 Pixeln Kantenlänge verkleinert (Grenzen von H.264).
- Rahmen, Countdown und Auswahl sind im Video nie zu sehen.
- Windows-N-Editionen brauchen das kostenlose „Media Feature Pack“.
- Die EXE ist nicht signiert. Beim ersten Start kann SmartScreen nachfragen oder ein Virenscanner einige Sekunden prüfen.

Einstellungen: `%APPDATA%\Klipsel\settings.ini`, Protokoll: `%LOCALAPPDATA%\Klipsel\klipsel.log`.

## Technik

| Aufgabe | Lösung |
|---|---|
| Single-EXE | .NET Framework 4.8 und WPF, beides Teil von Windows 11. .NET 8/9 hätte eine EXE von rund 60 bis 150 MB gebraucht, die Bibliotheken beim Start auspackt. |
| Aufnahme | Windows.Graphics.Capture je Bildschirm, zusammengesetzt auf der GPU. HDR-Bildschirme werden farbrichtig nach SDR umgerechnet. |
| Video | Media Foundation, H.264 über die Grafikkarte, sonst automatisch per Software |
| Ton | WASAPI, Systemaudio und Mikrofon gemischt als AAC |

```
src/Klipsel/Native    Windows-Schnittstellen
src/Klipsel/Capture   Aufnahme, Encoder, Ton, Einzelbilder
src/Klipsel/Core      Einstellungen, Hotkey, Fenster, Ablage, Log
src/Klipsel/UI        Auswahl, Rahmen, Vorschau, Einstellungen, Tray
tests/CoreTests            Tests; mit Ordner als Argument auch echte Aufnahmen
```

Bauen: `powershell -ExecutionPolicy Bypass -File build.ps1`

## Lizenz

Du darfst Klipsel kostenlos benutzen, privat und beruflich. Quellcode und Icons zu kopieren, zu verändern oder die App weiterzuverbreiten, ist ohne Erlaubnis nicht gestattet. Details stehen in der [LICENSE](LICENSE).
