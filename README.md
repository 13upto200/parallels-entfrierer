# Parallels-Entfrierer

Beim Arbeiten mit Parallels Client (RAS) lassen sich Desktop und Taskleiste plötzlich nicht mehr anklicken, der Mauszeiger zeigt einen Ladekreis. Die Parallels-Fenster funktionieren weiter. Dieses kleine Windows-Programm verhindert das.

*English summary and bug report for Parallels: [BUGREPORT.md](BUGREPORT.md)*

## Ursache

Der Server schickt auch den Hintergrund der Sitzung als eigenes Fenster an den Client. Es ist durchsichtig und so groß wie der Bildschirm. Kommt es nach vorn, liegt es über Desktop und Taskleiste und fängt jeden Klick ab, auch wenn alle Parallels-Fenster minimiert sind. Auf einem Bildschirmfoto sieht alles normal aus.

| Merkmal | Wert |
| --- | --- |
| Prozess | `TSClient.exe` |
| Fensterklasse | `RAIL_WINDOW` |
| Fenstertitel | `{GUID}_MemshellMSBkg (remote)` |
| Größe | ganzer Bildschirm, ohne Rahmen, nicht „immer im Vordergrund“ |

Gemessen am 20.12.2026 an einem echten Hänger mit Parallels Client für Windows 19.4.3 (Build 25221) unter Windows 11: Vor dem Eingriff traf ein Klick an vier von vier Punkten dieses Fenster, danach an keinem. Desktop und Taskleiste reagierten sofort wieder.

## Was das Programm tut

Es sieht jede Sekunde nach, ob dieses Fenster da ist, und macht es klickdurchlässig (`WS_EX_TRANSPARENT`). Mehr ändert es von selbst nicht:

- Es schließt, verschiebt und minimiert kein Fenster und meldet keine Sitzung ab.
- Es baut keine Netzwerkverbindung auf und braucht keine Administratorrechte.
- Es ändert keine Parallels-Einstellung. In die Registrierung schreibt es nur, wenn du den Autostart einschaltest (ein Eintrag unter `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`).
- Es prüft, dass das Fenster zu `TSClient.exe` aus dem Programmordner von Parallels gehört. Den Titel vergleicht es nur und speichert ihn nicht.

Die entscheidende Stelle ist `ReleaseBackdrop` in [src/Desktop.cs](src/Desktop.cs).

## Benutzen

1. Ordner herunterladen und an einem festen Ort ablegen.
2. `Parallels-Entfrierer-Tray.vbs` doppelklicken. Neben der Uhr erscheint ein Info-Symbol.
3. Auf Wunsch per Rechtsklick **Mit Windows starten** einschalten.

Nötig ist nur, was Windows mitbringt: Windows PowerShell 5.1, .NET Framework und Windows Script Host. Wo Skripte gesperrt sind, muss die IT den Start erlauben.

**Wenn es trotzdem hängt:** Maustasten loslassen und **Strg + Alt + F9** drücken, auf manchen Laptops zusätzlich Fn. Das Programm löst dann auch eine festhängende Mausbindung und gibt den Fokus an die Taskleiste. Diese beiden Schritte sind Vorsorge und noch an keinem echten Hänger belegt.

**Entfernen:** Autostart im Menü ausschalten, **Entfrierer beenden** wählen, Ordner löschen. Das Protokoll liegt in `%LOCALAPPDATA%\ParallelsEntfrierer`.

## Für die IT

Das Programm ist ein Pflaster auf dem einzelnen Rechner. Beheben lässt sich der Fehler nur in Parallels.

- **Version prüfen:** Beobachtet wurde er mit Client 19.4.3. Ob eine neuere Version ihn behebt, ist nicht bekannt. In den [Versionshinweisen zu RAS 21](https://kb.parallels.com/en/131037) war bis zum 20.12.2026 kein Eintrag zu finden, der genau diesen Fall nennt.
- **Verwandter Fall:** [KB 130154](https://kb.parallels.com/en/130154) beschreibt unsichtbare Fenster im RemoteApp-Modus und den Schalter `EnableRemoteAppFixes` unter `MemShell` auf dem Sitzungshost. Ob er hier hilft, ist nicht geprüft.
- **Melden:** [BUGREPORT.md](BUGREPORT.md) ist ein fertiger englischer Text für den Support von Parallels.
- **Selbst nachmessen:** `.\ParallelsEntfrierer.ps1 -Diagnose` ändert nichts und nennt das Programm, das über der Taskleiste liegt.

## Prüfen

```powershell
.\tests\Run.ps1
.\ParallelsEntfrierer.ps1 -Status
.\ParallelsEntfrierer.ps1 -Autostart An
```

Die Tests benutzen eigene Fenster auf einem getrennten Windows-Desktop.

## Hinweise

Lizenz: [MIT](LICENSE). Das Projekt gehört nicht zu Parallels. Parallels ist eine Marke der Parallels International GmbH.

Idee & Abnahme: Geiger · Code und Text: LLM-gestützt
