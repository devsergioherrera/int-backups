# End to end on the PUBLISHED installer: install, hidden start, scheduled run, button, lock warning, screenshots.
param([string]$Tag = "v0.1.1", [string]$Sha256 = "48f8ebb88b129594f8f279bc68576e77e5275b5795987849f677b1cb5a1c2e43")
$ErrorActionPreference = "Stop"
$shots = "$PWD\docs\screenshots"; New-Item -ItemType Directory -Force $shots | Out-Null
$version = $Tag.TrimStart("v")
$setup = "$env:RUNNER_TEMP\IntBackups-Setup-$version.exe"
# Anonymous download, the same way the family will get it.
Invoke-WebRequest "https://github.com/$env:GITHUB_REPOSITORY/releases/download/$Tag/IntBackups-Setup-$version.exe" -OutFile $setup
if ((Get-FileHash $setup).Hash -ne $Sha256) { throw "checksum mismatch" }
Write-Host "PASS download and SHA-256"
$p = Start-Process $setup -ArgumentList "/VERYSILENT","/CURRENTUSER","/SUPPRESSMSGBOXES","/NORESTART" -Wait -PassThru
if ($p.ExitCode -ne 0) { throw "install exit $($p.ExitCode)" }
$exe = "$env:LOCALAPPDATA\Programs\IntBackups\IntBackups.Desktop.exe"
foreach ($f in $exe, "$([Environment]::GetFolderPath('Desktop'))\Respaldos.lnk") { if (-not (Test-Path $f)) { throw "missing $f" } }
Write-Host "PASS install and desktop shortcut"

Add-Type -AssemblyName System.Windows.Forms, System.Drawing, UIAutomationClient, UIAutomationTypes
$auto = [System.Windows.Automation.AutomationElement]
function Shot($name) {
  Start-Sleep 3
  $b = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
  $bmp = New-Object System.Drawing.Bitmap $b.Width, $b.Height
  [System.Drawing.Graphics]::FromImage($bmp).CopyFromScreen($b.Location, [System.Drawing.Point]::Empty, $b.Size)
  $bmp.Save("$shots\$name.png")
}
function Window { $auto::RootElement.FindFirst("Children", (New-Object System.Windows.Automation.PropertyCondition($auto::ProcessIdProperty, $script:app.Id))) }
function Find($name) { (Window).FindAll("Descendants", (New-Object System.Windows.Automation.PropertyCondition($auto::NameProperty, $name))) }
function Press($name) {
  foreach ($e in (Find $name)) {
    $pattern = $null
    if ($e.TryGetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern, [ref]$pattern)) { $pattern.Invoke(); return }
  }
  throw "cannot press '$name'"
}
function Start-App([string[]]$a) {
  $script:app = if ($a) { Start-Process $exe -ArgumentList $a -PassThru } else { Start-Process $exe -PassThru }
  Start-Sleep 15
  if ($script:app.HasExited) { throw "app exited $($script:app.ExitCode)" }
}
function Wait-Zips($dir, $filter, $count, $seconds) {
  $end = (Get-Date).AddSeconds($seconds)
  while (@(Get-ChildItem $dir -Filter $filter -Recurse -ErrorAction SilentlyContinue).Count -lt $count) {
    if ((Get-Date) -gt $end) { throw "no $filter in $dir after $seconds s" }
    Start-Sleep 5
  }
}
$data = "$env:LOCALAPPDATA\IntBackups"; $work = "C:\Prueba"
New-Item -ItemType Directory -Force $data, "$work\Datos", "$work\DiscoInterno", "$work\DiscoExterno" | Out-Null
"contabilidad" | Set-Content "$work\Datos\empresa.txt"
function Seed($destinations) {
  $task = @{ Id = "11111111-1111-1111-1111-111111111111"; Name = "WorldOffice"; Sources = @("$work\Datos")
             Destinations = @($destinations); ScheduledAt = (Get-Date).AddMinutes(2).ToString("HH:mm:00") }
  ConvertTo-Json @($task) -Depth 5 | Set-Content "$data\tasks.json"
}

try {
  Start-App; Shot "1-primera-vez"
  Press "Nueva tarea"; Start-Sleep 3; Shot "2-nueva-tarea"
  $app.Kill(); $app.WaitForExit()

  # Boot path: hidden in the tray, the scheduled backup must run on its own.
  Seed "$work\DiscoInterno", "$work\DiscoExterno"
  Start-App "--minimized"
  if ((Get-Process -Id $app.Id).MainWindowHandle -ne 0) { throw "window visible with --minimized" }
  Wait-Zips $work "*_programado.zip" 2 200
  Write-Host "PASS scheduled backup while hidden in the tray"
  Start-Process $exe | Out-Null; Start-Sleep 6; Shot "3-verde"
  Press "Hacer backup"
  Wait-Zips $work "*_manual.zip" 2 60
  Write-Host "PASS 'Hacer backup' button"

  $zip = (Get-ChildItem "$work\DiscoExterno" -Filter "*_manual.zip" -Recurse)[0]
  Expand-Archive $zip.FullName "$work\Restaurado"
  if ((Get-FileHash "$work\Restaurado\Datos\empresa.txt").Hash -ne (Get-FileHash "$work\Datos\empresa.txt").Hash) { throw "restore differs" }
  Write-Host "PASS restore gives identical file"

  Remove-Item -Recurse -Force "$work\DiscoExterno"
  Press "Hacer backup"; Start-Sleep 8; Shot "4-amarillo"
  Press "Detalles"; Shot "5-detalles"
  $app.Kill(); $app.WaitForExit()

  # A program holds a file: warn, do not copy, retry after 5 minutes.
  Remove-Item "$data\executions.json", "$data\notices.json" -ErrorAction SilentlyContinue
  New-Item -ItemType Directory -Force "$work\DiscoBloqueo" | Out-Null
  Seed "$work\DiscoBloqueo"
  Start-App
  $lock = [IO.File]::Open("$work\Datos\empresa.txt", "Open", "ReadWrite", "None")
  Press "Hacer backup"; Start-Sleep 5; Shot "6-programa-abierto"
  if (Get-ChildItem "$work\DiscoBloqueo" -Filter *.zip -Recurse) { throw "copied while locked" }
  $lock.Close()
  Wait-Zips "$work\DiscoBloqueo" "*.zip" 1 400
  Write-Host "PASS locked file: waited, then copied"

  Remove-Item -Recurse -Force "$work\Datos"
  Press "Hacer backup"; Start-Sleep 8; Shot "7-rojo"
  $app.Kill(); $app.WaitForExit()

  $u = Start-Process (Join-Path (Split-Path $exe) "unins000.exe") -ArgumentList "/VERYSILENT","/SUPPRESSMSGBOXES" -Wait -PassThru
  if ($u.ExitCode -ne 0) { throw "uninstall exit $($u.ExitCode)" }
  Write-Host "PASS uninstall"
}
catch { Shot "error"; throw }
