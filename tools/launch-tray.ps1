param([switch]$Settings, [switch]$ResolveOnly)

$ErrorActionPreference = 'Stop'
$repo = Split-Path $PSScriptRoot -Parent
$installedName = ([string][char]0x5916) + [char]0x8bbe + [char]0x7535 + [char]0x91cf + '.exe'
$installKey = Get-ItemProperty 'HKCU:\Software\PeripheralBattery' -ErrorAction SilentlyContinue
$installDirs = @($installKey.InstallDir, (Join-Path $env:LOCALAPPDATA 'Programs\PeripheralBattery'))
$paths = @(
    foreach ($dir in $installDirs) {
        if ($dir) { Join-Path $dir $installedName }
    }
    Join-Path (Split-Path $repo -Parent) $installedName
    foreach ($dir in Get-ChildItem (Join-Path $repo 'dist') -Directory -ErrorAction SilentlyContinue) {
        if ($dir.Name -match '^(portable-|PeripheralBattery-v)\d') {
            Join-Path $dir.FullName 'BluetoothBatteryMonitor.App.exe'
        }
    }
)

$best = $null
foreach ($path in $paths) {
    $file = Get-Item -LiteralPath $path -ErrorAction SilentlyContinue
    if (!$file) { continue }
    $version = $file.VersionInfo.FileVersionRaw
    if (!$best -or $version -gt $best.VersionInfo.FileVersionRaw) { $best = $file }
}
if (!$best) { throw 'Peripheral Battery could not be found. Install the release or run build-portable.ps1.' }
if ($ResolveOnly) { $best.FullName }
elseif ($Settings) { Start-Process -FilePath $best.FullName -ArgumentList '--settings' }
else { Start-Process -FilePath $best.FullName }
