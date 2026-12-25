---
name: parallels-entfrierer
description: Hilft, wenn bei offenen Parallels-RAS-Fenstern Desktop und Taskleiste keine Klicks mehr annehmen. Erkennt die unsichtbare Hintergrundfläche der Sitzung und macht sie klickdurchlässig.
---

# Parallels-Entfrierer

[English version](SKILL.en.md)

1. `.\ParallelsEntfrierer.ps1 -Status -Json`: `Running` zeigt, ob das Tray läuft. Start über `Parallels-Entfrierer-Tray.vbs`.
2. `.\ParallelsEntfrierer.ps1 -Diagnose -Json` misst ohne Eingriff. `Before.Windows[].Backdrop` mit `Transparent=false` ist die Blockade. `BarSamples` nennt das Programm, das über der Taskleiste liegt.
3. `.\ParallelsEntfrierer.ps1 -Once` löst sie sofort, das laufende Tray innerhalb einer Sekunde.
4. Ob Klicks wieder ankommen, bestätigt der Nutzer. Keinen Prozess beenden, keine Sitzung trennen, Protokolle nicht veröffentlichen.

`-Autostart An|Aus` schaltet den Start mit Windows. Rückgabecode 1 bedeutet Fehler, 0 kann auch „keine Änderung“ heißen. Protokoll: `%LOCALAPPDATA%\ParallelsEntfrierer\diagnose.jsonl`. Tests: `.\tests\Run.ps1`.
