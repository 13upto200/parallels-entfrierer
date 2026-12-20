<#
  Parallels-Entfrierer für Windows. Ohne Schalter startet das Tray.
  -Once: Klicks jetzt lösen. -Autostart An|Aus: mit Windows starten.
  -Diagnose / -DryRun: nur messen. -Json: ausführliche Ausgabe für die CLI.
#>
[CmdletBinding()]
param(
    [switch]$Once,
    [switch]$Diagnose,
    [switch]$DryRun,
    [switch]$Json,
    [switch]$Status,
    [switch]$Tray,
    [ValidateSet('An','Aus')][string]$Autostart
)
$ErrorActionPreference = 'Stop'
if ($PSVersionTable.PSEdition -eq 'Core') {
    $winPS = Join-Path $env:SystemRoot 'System32\WindowsPowerShell\v1.0\powershell.exe'
    $switches = foreach ($key in 'Once','Diagnose','DryRun','Json','Status','Tray') {
        if ($PSBoundParameters[$key]) { "-$key" }
    }
    if ($Autostart) { $switches = @($switches) + '-Autostart', $Autostart }
    & $winPS -NoLogo -NoProfile -NonInteractive -ExecutionPolicy Bypass -STA -File $PSCommandPath @switches
    exit $LASTEXITCODE
}
$actions = @('Once','Status','Tray','Autostart' | Where-Object { $PSBoundParameters[$_] })
if ($actions.Count -gt 1 -or ($Tray -and ($Json -or $Diagnose -or $DryRun))) {
    throw 'Bitte nur eine Aktion auswählen. Das Tray startet ohne weitere Schalter.'
}
$mode = if ($DryRun -or $Diagnose) { 'Diagnose' }
        elseif ($actions.Count) { $actions[0] }
        elseif ($Json) { 'Diagnose' }
        else { 'Tray' }
try {
    if (-not ('Entfrierer.Rescue' -as [type])) {
        $sources = foreach ($name in 'Desktop.cs','Recovery.cs','Tray.cs') {
            Join-Path $PSScriptRoot "src\$name"
        }
        Add-Type -LiteralPath $sources -ReferencedAssemblies System.dll,System.Core.dll,System.Drawing.dll,System.Windows.Forms.dll,System.Web.Extensions.dll
    }
    if ($mode -eq 'Status') {
        $state = [Entfrierer.TrayApp]::Status()
        if ($Json) { $state | ConvertTo-Json -Compress }
        elseif ($state.Running) {
            "Tray aktiv (PID $($state.Pid))"
            "Klicks lösen    $($state.Once)"
        } else { 'Das Tray ist nicht erreichbar.' }
        return
    }
    if ($mode -eq 'Autostart') {
        [Entfrierer.Autostart]::Set($PSScriptRoot, $Autostart -eq 'An')
        "Start mit Windows: $(if ([Entfrierer.Autostart]::Get($PSScriptRoot)) { 'an' } else { 'aus' })"
        return
    }
    if ($mode -eq 'Tray') {
        [Entfrierer.TrayApp]::Run($PSScriptRoot)
        return
    }
    $result = [Entfrierer.Rescue]::Run($mode)
    if ($Json) {
        $result | ConvertTo-Json -Depth 10 -Compress
    } else {
        $result.Message
        foreach ($step in $result.Steps) { "  $step" }
        if ($result.Logged) { "Protokoll  $([Entfrierer.Rescue]::LogPath)" }
        else { 'Das Protokoll konnte nicht geschrieben werden.' }
    }
    if ($result.Error) { exit 1 }
} catch {
    if ($mode -eq 'Tray') {
        Add-Type -AssemblyName System.Windows.Forms
        [void][Windows.Forms.MessageBox]::Show($_.Exception.Message, 'Parallels-Entfrierer')
    }
    if ($Json) { @{Error=$true;Message=$_.Exception.Message} | ConvertTo-Json -Compress }
    else { [Console]::Error.WriteLine($_.Exception.Message) }
    exit 1
}
