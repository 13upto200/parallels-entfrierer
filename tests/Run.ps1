# Windows PowerShell 5.1, keine Module erforderlich.
$ErrorActionPreference = 'Stop'
if ($PSVersionTable.PSEdition -eq 'Core') {
    & (Join-Path $env:SystemRoot 'System32\WindowsPowerShell\v1.0\powershell.exe') -NoProfile -NonInteractive -ExecutionPolicy Bypass -STA -File $PSCommandPath
    exit $LASTEXITCODE
}
$base = Split-Path -Parent $PSScriptRoot
$files = foreach ($part in 'src\Desktop.cs','src\Recovery.cs','src\Tray.cs','tests\Checks.cs') {
    Join-Path $base $part
}
Add-Type -LiteralPath $files -ReferencedAssemblies System.dll,System.Core.dll,System.Drawing.dll,System.Windows.Forms.dll,System.Web.Extensions.dll
[Entfrierer.Checks]::Run()
