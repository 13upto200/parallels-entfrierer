# Parallels-Entfrierer

**English** | [Deutsch](README_de.md)

[![License: MIT](https://img.shields.io/github/license/13upto200/parallels-entfrierer)](LICENSE)
[![Last Commit](https://img.shields.io/github/last-commit/13upto200/parallels-entfrierer)](https://github.com/13upto200/parallels-entfrierer/commits/main)
[![GitHub Issues](https://img.shields.io/github/issues/13upto200/parallels-entfrierer)](https://github.com/13upto200/parallels-entfrierer/issues)

When working with Parallels Client (RAS) on Windows, the local desktop and taskbar can suddenly stop accepting mouse clicks while the mouse cursor shows a busy circle. The Parallels windows keep working. This small Windows utility prevents that.

*Detailed technical bug report for Parallels Support: [BUGREPORT.md](BUGREPORT.md)*

## Cause

The server sends the session background as its own window to the client. It is fully transparent and covers the entire screen. When it moves to the front, it sits over the desktop and taskbar and swallows every click, even when all Parallels windows are minimized. A screenshot looks normal.

| Property | Value |
| --- | --- |
| Process | `TSClient.exe` |
| Window class | `RAIL_WINDOW` |
| Window title | `{GUID}_MemshellMSBkg (remote)` |
| Size | Full screen, frameless, not topmost |

Measured on 2026-12-20 during a real freeze with Parallels Client for Windows 19.4.3 (build 25221) on Windows 11: before intervention, a click hit this window at four out of four test points; afterwards, at none. Desktop and taskbar responded again immediately.

## How it works

```mermaid
sequenceDiagram
    participant User as User Click
    participant Win as Desktop / Taskbar
    participant RAS as TSClient.exe RAIL_WINDOW
    participant Tool as Parallels-Entfrierer

    RAS->>Win: Transparent full-screen backdrop comes to front
    User->>RAS: Click is intercepted
    Tool->>RAS: Checks every 1 s (path, class, title regex, layered flag)
    Tool->>RAS: Sets WS_EX_TRANSPARENT
    User->>Win: Click passes through to desktop and taskbar
```

The utility checks once per second whether this window is present and makes it click-through (`WS_EX_TRANSPARENT`). It does not change anything else on its own:

- It does not close, move, or minimize any window, and does not log off any session.
- It makes no network connections (verified in source under `src/` and `ParallelsEntfrierer.ps1`) and requires no administrator rights.
- It does not change any Parallels setting. It only writes to the registry when you enable autostart (one entry under `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`).
- It verifies that the window belongs to `TSClient.exe` inside the Parallels installation folder. Window titles are only matched in memory and never stored.

The core logic is `ReleaseBackdrop` in [src/Desktop.cs](src/Desktop.cs).

## Usage

1. Download the folder and place it in a permanent location.
2. Double-click `Parallels-Entfrierer-Tray.vbs`. An info icon appears in the system tray next to the clock.
3. Optionally right-click the icon and enable **Mit Windows starten** (Start with Windows).

Only built-in Windows components are required: Windows PowerShell 5.1, .NET Framework, and Windows Script Host. Where scripts are restricted by policy, IT must allow execution.

**If input still freezes:** release all mouse buttons and press **Ctrl + Alt + F9** (on some laptops, add Fn). The tool then also releases a stuck mouse capture and returns focus to the taskbar. Those two fallback steps are precautionary and have not yet been verified on a real freeze.

**Uninstall:** disable autostart in the tray menu, choose **Entfrierer beenden** (Exit), and delete the folder. Local logs are stored in `%LOCALAPPDATA%\ParallelsEntfrierer`.

## For IT

This tool is a local workaround on the affected workstation. The root cause can only be fixed in Parallels.

- **Check version:** observed on Client 19.4.3. Whether a newer release resolves it is unknown. In the [RAS 21 release notes](https://kb.parallels.com/en/131037), no entry describing this exact case was found as of 2026-12-20.
- **Related article:** [KB 130154](https://kb.parallels.com/en/130154) describes invisible windows in RemoteApp mode and the `EnableRemoteAppFixes` flag under `MemShell` on the session host. Whether it helps here has not been tested.
- **Report upstream:** [BUGREPORT.md](BUGREPORT.md) provides a ready-to-send English report for Parallels Support.
- **Measure locally:** `.\ParallelsEntfrierer.ps1 -Diagnose` makes no changes and reports which program sits over the taskbar.

## Testing and CLI

```powershell
.\tests\Run.ps1
.\ParallelsEntfrierer.ps1 -Status
.\ParallelsEntfrierer.ps1 -Diagnose -Json
.\ParallelsEntfrierer.ps1 -Once
.\ParallelsEntfrierer.ps1 -Autostart An
.\ParallelsEntfrierer.ps1 -Autostart Aus
```

Tests run against synthetic windows on an isolated Windows desktop and do not touch the user's input desktop. For agent-assisted diagnostics, see [SKILL.en.md](SKILL.en.md) ([Deutsch](SKILL.md)) and [llms.txt](llms.txt).

## Notes

- **License:** [MIT](LICENSE)
- **Contact:** `kontakt@lukas-geiger-ai.de` (replies as soon as possible) or [GitHub Issues](https://github.com/13upto200/parallels-entfrierer/issues)
- **Affiliation:** This project is not affiliated with Parallels. Parallels is a trademark of Parallels International GmbH.
- **Attribution:** Idea & acceptance: Geiger · Code and text: LLM-assisted
