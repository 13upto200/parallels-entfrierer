---
name: parallels-entfrierer
description: Helps when the local Windows desktop and taskbar stop accepting mouse clicks while Parallels Client (RAS) windows are open. Detects the invisible session backdrop window and makes it click-through.
---

# Parallels-Entfrierer

[Deutsche Fassung](SKILL.md)

1. `.\ParallelsEntfrierer.ps1 -Status -Json`: `Running` shows whether the tray process is active. Start via `Parallels-Entfrierer-Tray.vbs`.
2. `.\ParallelsEntfrierer.ps1 -Diagnose -Json` measures without modifying anything. `Before.Windows[].Backdrop` with `Transparent=false` indicates the blocking backdrop. `BarSamples` reports which program sits over the taskbar.
3. `.\ParallelsEntfrierer.ps1 -Once` releases it immediately; the running tray releases it within one second.
4. The user confirms whether clicks arrive again. Do not terminate processes, do not disconnect sessions, and do not publish local logs.

`-Autostart An|Aus` toggles Windows startup for the current user (`An` = on, `Aus` = off). Exit code 1 means error; exit code 0 can also mean "no change". Local log: `%LOCALAPPDATA%\ParallelsEntfrierer\diagnose.jsonl`. Tests: `.\tests\Run.ps1`.
