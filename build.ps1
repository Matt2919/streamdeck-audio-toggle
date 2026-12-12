# Builds the plugin with the C# compiler that ships with Windows. No SDKs needed.
# Usage:  .\build.ps1            build only
#         .\build.ps1 -Install   build, then install into Stream Deck (restarts Stream Deck)
param([switch]$Install)
$ErrorActionPreference = 'Stop'

$root = $PSScriptRoot
$plugin = Join-Path $root 'com.local.audiotoggle.sdPlugin'
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$exe = Join-Path $plugin 'AudioToggle.exe'

$sources = Get-ChildItem (Join-Path $root 'src') -Filter *.cs | ForEach-Object FullName
& $csc /nologo /target:winexe /optimize+ /out:$exe /r:System.Web.Extensions.dll /r:System.Drawing.dll $sources
if ($LASTEXITCODE -ne 0) { throw 'Compile failed' }

Start-Process -FilePath $exe -ArgumentList '--make-images', "`"$(Join-Path $plugin 'images')`"" -Wait -NoNewWindow
Write-Host "Built $plugin"

if ($Install) {
    $target = Join-Path $env:APPDATA 'Elgato\StreamDeck\Plugins\com.local.audiotoggle.sdPlugin'
    $streamDeck = Join-Path $env:ProgramFiles 'Elgato\StreamDeck\StreamDeck.exe'

    Get-Process StreamDeck, AudioToggle -ErrorAction SilentlyContinue | Stop-Process -Force
    Start-Sleep -Seconds 2
    if (Test-Path $target) { Remove-Item $target -Recurse -Force }
    Copy-Item $plugin $target -Recurse
    Remove-Item (Join-Path $target 'plugin.log') -ErrorAction SilentlyContinue
    Start-Process $streamDeck
    Write-Host "Installed to $target and restarted Stream Deck"
}
