# T16: silent per-user install, check the files, silent uninstall.
param([Parameter(Mandatory)][string]$Setup)
$ErrorActionPreference = "Stop"
$flags = "/VERYSILENT", "/CURRENTUSER", "/SUPPRESSMSGBOXES", "/NORESTART"
$install = Start-Process $Setup -ArgumentList $flags -Wait -PassThru
if ($install.ExitCode -ne 0) { throw "install exit code $($install.ExitCode)" }

$dir = Join-Path $env:LOCALAPPDATA "Programs\IntBackups"
if (-not (Test-Path "$dir\IntBackups.Desktop.exe")) { throw "exe missing in $dir" }
$run = (Get-ItemProperty "HKCU:\Software\Microsoft\Windows\CurrentVersion\Run").IntBackups
if ($run -notlike "*IntBackups.Desktop.exe*--minimized") { throw "start-at-login entry is wrong: $run" }

$uninstall = Start-Process "$dir\unins000.exe" -ArgumentList $flags -Wait -PassThru
if ($uninstall.ExitCode -ne 0) { throw "uninstall exit code $($uninstall.ExitCode)" }
Write-Host "installer OK"
