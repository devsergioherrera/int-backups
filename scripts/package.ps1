# T16: install Inno Setup (pinned) if needed and compile the installer from the published app.
param([string]$Version = "0.1.0", [string]$Source = "artifacts/publish")
$ErrorActionPreference = "Stop"
$inno = Join-Path ([IO.Path]::GetTempPath()) "inno-7.1.1"
$iscc = "$inno\ISCC.exe"
if (-not (Test-Path $iscc)) {
  $setup = Join-Path ([IO.Path]::GetTempPath()) "innosetup-7.1.1-x64.exe"
  Invoke-WebRequest "https://github.com/jrsoftware/issrc/releases/download/is-7_1_1/innosetup-7.1.1-x64.exe" -OutFile $setup
  $hash = (Get-FileHash $setup -Algorithm SHA256).Hash
  if ($hash -ne "8a5a6711c3766a6e5fb74f280ba0e3551e719ce94538d901fdbd1f8f9920b3f0") { throw "unexpected Inno Setup checksum $hash" }
  $install = Start-Process $setup -ArgumentList "/VERYSILENT", "/SUPPRESSMSGBOXES", "/NORESTART", "/CURRENTUSER", "/DIR=$inno" -Wait -PassThru
  if ($install.ExitCode -ne 0) { throw "Inno Setup install failed ($($install.ExitCode))" }
}
& $iscc "/DAppVersion=$Version" "/DSourceDir=$((Resolve-Path $Source).Path)" installer\IntBackups.iss
if ($LASTEXITCODE -ne 0) { throw "ISCC failed ($LASTEXITCODE)" }
