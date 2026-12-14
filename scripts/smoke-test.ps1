# T14: run the published exe headless and check both copies are identical.
param([Parameter(Mandatory)][string]$Exe, [string]$Work = (Join-Path ([IO.Path]::GetTempPath()) "intbackups-smoke"))
$ErrorActionPreference = "Stop"
Remove-Item -Recurse -Force $Work -ErrorAction SilentlyContinue
$data = "$Work\data"; $source = "$Work\source"; $dest1 = "$Work\dest1"; $dest2 = "$Work\dest2"
New-Item -ItemType Directory -Force $data, "$source\sub", $dest1, $dest2 | Out-Null
"company data" | Set-Content "$source\company.txt"
"more data" | Set-Content "$source\sub\ledger.txt"

$run = Start-Process $Exe -ArgumentList "--smoke-test", $data, $source, $dest1, $dest2 -PassThru `
  -RedirectStandardOutput "$Work\out.json" -RedirectStandardError "$Work\err.txt"
if (-not $run.WaitForExit(180000)) { $run.Kill(); throw "smoke test timed out" }
Get-Content "$Work\out.json", "$Work\err.txt"
if ($run.ExitCode -ne 0) { throw "smoke test exit code $($run.ExitCode)" }

$zips = Get-ChildItem "$dest1\Smoke", "$dest2\Smoke" -Filter "Smoke_*_manual.zip"
if ($zips.Count -ne 2) { throw "expected 2 archives, found $($zips.Count)" }
$hashes = @($zips | ForEach-Object { (Get-FileHash $_.FullName -Algorithm SHA256).Hash } | Sort-Object -Unique)
if ($hashes.Count -ne 1) { throw "archives differ: $($hashes -join ', ')" }
Write-Host "smoke test OK, SHA-256 $($hashes[0])"
