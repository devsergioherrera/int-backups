# The window must start, stay alive and be single-instance. Saves a screenshot for review.
param([Parameter(Mandatory)][string]$Exe, [string]$SeedData, [string]$Screenshot = "artifacts/ui.png")
$ErrorActionPreference = "Stop"
$data = Join-Path $env:LOCALAPPDATA "IntBackups"
if ($SeedData -and (Test-Path $SeedData)) {
  New-Item -ItemType Directory -Force $data | Out-Null
  Copy-Item "$SeedData\*" $data -Force
}

$app = Start-Process $Exe -PassThru
try {
  Start-Sleep -Seconds 20
  if ($app.HasExited) {
    Get-WinEvent -FilterHashtable @{ LogName = 'Application'; Level = 2 } -MaxEvents 5 | Format-List TimeCreated, Message
    throw "app exited with code $($app.ExitCode)"
  }

  $second = Start-Process $Exe -PassThru
  if (-not $second.WaitForExit(30000)) { $second.Kill(); throw "second instance did not exit" }
  if ($app.HasExited) { throw "first instance closed when a second one started" }

  Add-Type -AssemblyName System.Windows.Forms, System.Drawing
  $bounds = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
  $bitmap = New-Object System.Drawing.Bitmap $bounds.Width, $bounds.Height
  $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
  $graphics.CopyFromScreen($bounds.Location, [System.Drawing.Point]::Empty, $bounds.Size)
  New-Item -ItemType Directory -Force (Split-Path $Screenshot) | Out-Null
  $bitmap.Save((Join-Path (Get-Location) $Screenshot), [System.Drawing.Imaging.ImageFormat]::Png)
  Write-Host "UI check OK"
}
finally {
  if (-not $app.HasExited) { $app.Kill() }
}
