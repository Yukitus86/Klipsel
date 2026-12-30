<div align="center">

<img src="design/icons/1-sucher.svg" alt="Klipsel-Logo" width="160">

# Klipsel

**Zeigen statt erklären: kurze Bildschirmclips für KI-Chats und Bug-Reports**

[![Neueste Version](https://badgen.net/github/tag/Yukitus86/Klipsel?label=release&color=blue)](../../releases/latest)
[![Downloads](https://badgen.net/github/assets-dl/Yukitus86/Klipsel/total)](../../releases)
![Windows 11 x64](https://img.shields.io/badge/Windows%2011-x64-0078D6)
[![Lizenz: kostenlos nutzbar](https://img.shields.io/badge/Lizenz-kostenlos%20nutzbar-green)](LICENSE)

[**Download**](https://github.com/Yukitus86/Klipsel/releases/latest) ·
[Installation](#installation) ·
[Benutzung](#benutzung) ·
[Einstellungen](#einstellungen) ·
[Fehlerbehebung](#fehlerbehebung) ·
[Fehler melden](https://github.com/Yukitus86/Klipsel/issues/new)

<img src="docs/screenshots/ablauf.gif" alt="Strg + Alt + R drücken, Bereich mit der Maus aufziehen, die Aufnahme läuft mit Countdown, dann den Clip kopieren" width="720">

</div>

---

Manche Fehler lassen sich schlecht beschreiben: Flackern, Ruckeln, ein Menü, das kurz falsch aussieht. **Klipsel** nimmt
genau diese Stelle ein paar Sekunden lang auf. Tastenkombination drücken, Bereich aufziehen, Clip in den Chat einfügen.

## Funktionen

| | |
|---|---|
| 🎯 **Bereich, Fenster oder Bildschirm** | Mit der Maus aufziehen, ein Fenster anklicken oder aus der Liste wählen |
| ⏱️ **Stoppt von selbst** | 3, 5, 10, 15 oder 30 Sekunden, mit Countdown. Vorher beenden geht jederzeit |
| 📋 **Direkt in den Chat** | „Clip kopieren“ drücken und die MP4-Datei mit Strg + V einfügen |
| 🖼️ **Auch für KIs ohne Video** | „Als Bild kopieren“ legt 9 Einzelbilder mit Zeitstempel in ein Bild |
| 🔊 **Ton nach Wunsch** | Systemaudio und Mikrofon, einzeln zuschaltbar |
| 🌈 **Richtige Farben bei HDR** | HDR-Bildschirme werden farbrichtig umgerechnet |
| 📦 **Eine einzelne EXE** | Keine Installation, keine Adminrechte, keine Cloud. Clips bleiben auf deinem PC |

## Installation

1. **`Klipsel.exe` herunterladen**, aus dem [neuesten Release](https://github.com/Yukitus86/Klipsel/releases/latest).
2. **In einen Ordner deiner Wahl legen** und starten. Beim ersten Mal öffnen sich die Einstellungen.
3. **Fertig.** Klipsel läuft unten rechts im Infobereich weiter.

> [!NOTE]
> Die EXE ist nicht signiert. Beim ersten Start kann SmartScreen nachfragen, und ein Virenscanner prüft sie eventuell
> einige Sekunden lang.

**Aktualisieren:** Klipsel über das Tray-Menü beenden, die alte EXE ersetzen, neu starten. Einstellungen und Clips bleiben.

**Entfernen:** In den Einstellungen „Mit Windows starten“ ausschalten, Klipsel beenden und die EXE löschen. Wer auch die
Daten loswerden will, löscht `%APPDATA%\Klipsel` und `%LOCALAPPDATA%\Klipsel`. Gespeicherte Clips liegen in
`%USERPROFILE%\Videos\Klipsel`.

## Benutzung

### 1. Auswählen

**Strg + Alt + R** drücken oder auf das Tray-Symbol klicken. Dann:

| Aktion | Ergebnis |
|---|---|
| Ziehen | Freier Bereich |
| Klick | Fenster unter dem Mauszeiger, auf dem Desktop der ganze Bildschirm |
| Karte in der Liste | Dieses Fenster oder dieser Bildschirm. Verdeckte Fenster werden nach vorn geholt |
| Esc oder Rechtsklick | Abbrechen |

<p align="center">
  <img src="docs/screenshots/bereich.png" alt="Ein Bereich wird aufgezogen, der Rest des Bildschirms ist abgedunkelt" width="49%">
  <img src="docs/screenshots/fensterliste.png" alt="Hervorgehobenes Fenster und die Liste mit Bildschirmen und Fenstern" width="49%">
</p>

### 2. Aufnehmen

Die Aufnahme startet sofort und endet nach der eingestellten Dauer. Früher beenden: dieselbe Tastenkombination oder
„Fertig“. Rahmen und Countdown sind im Video nicht zu sehen.

<p align="center">
  <img src="docs/screenshots/aufnahme.png" alt="Laufende Aufnahme mit rotem Rahmen und Countdown" width="560">
</p>

### 3. Einfügen

<p align="center">
  <img src="docs/screenshots/vorschau.png" alt="Vorschau mit den Knöpfen Clip kopieren, Als Bild kopieren und Speichern" width="560">
</p>

| Aktion | Taste | Wirkung |
|---|:---:|---|
| **Clip kopieren** | Strg + C | Speichert und kopiert die MP4-Datei |
| **Als Bild kopieren** | Strg + B | 9 Einzelbilder mit Zeitstempel in einem Bild |
| **Speichern** | Strg + S | Speichert in den eingestellten Ordner |
| **Neu aufnehmen** | Strg + R | Gleicher Bereich, gleiche Dauer |
| **Löschen** | Entf | Verschiebt den Clip in den Papierkorb und schließt die Vorschau |
| **Pause, Bild für Bild** | Leertaste, Pfeiltasten | |

> [!TIP]
> Das Video lässt sich auch mit der Maus aus der Vorschau in einen Chat ziehen. Nicht gespeicherte Clips bleiben einen
> Tag lang im Tray-Menü.

## Einstellungen

Rechtsklick auf das Tray-Symbol, dann **Einstellungen**.

<img src="docs/screenshots/einstellungen.png" alt="Einstellungsfenster von Klipsel" width="340" align="right">

| Einstellung | Standard |
|---|:---:|
| Tastenkombination | Strg + Alt + R |
| Dauer (3 bis 30 s) | 5 s |
| Bildrate (15 bis 60 FPS) | 30 |
| Qualität | Ausgewogen |
| Auflösung (Original, 1080p, 720p) | Original |
| Mauszeiger | an |
| Systemaudio | aus |
| Mikrofon | aus |
| Speicherort | `Videos\Klipsel` |
| Alte Aufnahmen löschen | aus |
| Mit Windows starten | aus |

<br clear="right">

## Kompatibilität

| | |
|---|---|
| System | Windows 11 x64 |
| Zusätzlich nötig | Nichts. Windows-N-Editionen brauchen das kostenlose „Media Feature Pack“ |
| Video | MP4 mit H.264, Ton als AAC. Über die Grafikkarte, sonst automatisch per Software |
| Größe | 160 × 96 bis 4096 Pixel Kantenlänge. Kleinere Bereiche werden erweitert, größere verkleinert |
| Noch nicht getestet | Mehrere Monitore, Skalierung über 100 %, Spiele im Vollbild |

## Fehlerbehebung

<details>
<summary><b>Die Tastenkombination reagiert nicht</b></summary>

Wahrscheinlich benutzt sie schon ein anderes Programm. Stell in den Einstellungen eine andere ein. Ein Klick auf das
Tray-Symbol startet die Aufnahme ebenfalls.

</details>

<details>
<summary><b>Das Fenster wandert aus dem Bild</b></summary>

Klipsel nimmt die Stelle auf dem Bildschirm auf. Wird das Fenster während der Aufnahme verschoben, bleibt der Bereich, wo
er ist.

</details>

<details>
<summary><b>Die KI nimmt das Video nicht an</b></summary>

Nicht jeder Chat akzeptiert Videos. Nimm dann **Als Bild kopieren** (Strg + B).

</details>

<details>
<summary><b>Die Aufnahme schlägt fehl</b></summary>

Öffne in den Einstellungen **Protokoll öffnen** und
[melde den Fehler](https://github.com/Yukitus86/Klipsel/issues/new) mit den letzten Zeilen daraus. Schau vorher, ob
etwas Privates darin steht. Die Datei liegt unter `%LOCALAPPDATA%\Klipsel\klipsel.log`.

</details>

## FAQ

**Werden meine Aufnahmen hochgeladen?**
Nein. Klipsel hat keine Netzwerkfunktion. Ein Clip verlässt deinen PC erst, wenn du ihn selbst irgendwo einfügst.

**Kostet Klipsel etwas?**
Nein, auch nicht im Beruf.

**Warum ist die EXE so klein?**
Sie nutzt .NET Framework 4.8 und die Video-Bausteine, die in Windows 11 schon enthalten sind.

## Technik

| Aufgabe | Lösung |
|---|---|
| Oberfläche | .NET Framework 4.8 und WPF |
| Aufnahme | Windows.Graphics.Capture je Bildschirm, zusammengesetzt auf der GPU |
| Video | Media Foundation, H.264 |
| Ton | WASAPI, Systemaudio und Mikrofon gemischt |

<details>
<summary>Projektaufbau und Bauen</summary>

```text
src/Klipsel/Native     Windows-Schnittstellen
src/Klipsel/Capture    Aufnahme, Encoder, Ton, Einzelbilder
src/Klipsel/Core       Einstellungen, Hotkey, Fenster, Ablage, Log
src/Klipsel/UI         Auswahl, Rahmen, Vorschau, Einstellungen, Tray
tests/CoreTests        Tests, mit Ordner als Argument auch echte Aufnahmen
```

Gebaut wird mit einem aktuellen .NET SDK und dem Windows 11 SDK:

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1
```

Die EXE liegt danach in `dist\`.

</details>

## Lizenz

Du darfst Klipsel kostenlos benutzen, privat und beruflich. Quellcode und Icons kopieren, verändern oder die App
weiterverbreiten ist ohne Erlaubnis nicht gestattet. Details stehen in der [LICENSE](LICENSE).

<sub>Die Bilder zeigen die Oberfläche von Klipsel mit erfundenem Demo-Inhalt.</sub>
