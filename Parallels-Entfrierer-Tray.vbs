Option Explicit
Dim fso, sh, ps, script, q
Set fso = CreateObject("Scripting.FileSystemObject")
Set sh = CreateObject("WScript.Shell")
ps = fso.BuildPath(sh.ExpandEnvironmentStrings("%SystemRoot%"), "System32\WindowsPowerShell\v1.0\powershell.exe")
script = fso.BuildPath(fso.GetParentFolderName(WScript.ScriptFullName), "ParallelsEntfrierer.ps1")
q = Chr(34)
If Not fso.FileExists(script) Then
    MsgBox "ParallelsEntfrierer.ps1 fehlt im selben Ordner.", 48, "Parallels-Entfrierer"
    WScript.Quit 1
End If
sh.Run q & ps & q & " -NoLogo -NoProfile -NonInteractive -ExecutionPolicy Bypass -WindowStyle Hidden -STA -File " & q & script & q & " -Tray", 0, False
