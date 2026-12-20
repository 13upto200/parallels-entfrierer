# Invisible session background blocks the local desktop

**Product:** Parallels Client for Windows 19.4.3 (build 25221), published applications in seamless mode, Windows 11. The version of the RAS server is not known to the reporter.

## Symptom

While published applications are open, the local desktop, the taskbar and local applications stop reacting to mouse clicks. The pointer shows a busy circle. The published applications keep working. Minimising all of them does not help. The user sees it on several devices, and colleagues report the same.

Opening Task Manager helps for a moment.

## Cause on the examined machine

A window of `TSClient.exe` covers the whole screen and takes all clicks:

| Property | Value |
| --- | --- |
| Class | `RAIL_WINDOW` |
| Title | `{GUID}_MemshellMSBkg (remote)` |
| Rectangle | 0, 0, 1920 x 1080 (the full screen) |
| Styles | `WS_EX_LAYERED`, `WS_EX_TOOLWINDOW`, no frame, not `WS_EX_TOPMOST`, no `WS_EX_TRANSPARENT` |

The window is fully transparent, so a screenshot looks normal. `WindowFromPoint` returned it for the desktop, the search box, the taskbar and a local window, while every other window of the session was minimised.

It became the foreground window within the same click that took the foreground away from a published application.

## Steps seen before the problem

1. Open several published applications in seamless mode.
2. Switch between them and local windows, then minimise the published windows.
3. Click on the local desktop or taskbar.

It does not happen every time.

## Workaround

Setting `WS_EX_TRANSPARENT` on this one window makes the desktop and the taskbar usable at once. The session and its windows stay open. This repository contains a small tray program that does so.

## Expected

The session background should never take input or the foreground on the client, or it should not be sent to the client at all.

Possibly related: [KB 130154](https://kb.parallels.com/en/130154).
