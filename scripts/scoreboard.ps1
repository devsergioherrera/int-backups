# Deterministic task scoreboard: a task is DONE only when every test tagged [Trait("Task","Txx")] passes.
param([string]$Solution = "IntBackups.Core.slnx", [string[]]$Tasks = @("T01","T02","T03","T04","T05","T06","T07","T08","T09","T10","T11","T12"))
$ErrorActionPreference = "Continue"
dotnet build $Solution -c Release --nologo
if ($LASTEXITCODE -ne 0) { Write-Error "BUILD FAILED"; exit 1 }
$rows = @(); $failed = 0
foreach ($t in $Tasks) {
  $out = dotnet test $Solution -c Release --no-build --nologo --filter "Task=$t" 2>&1 | Out-String
  $ok = $LASTEXITCODE -eq 0 -and $out -notmatch "No test matches"
  if (-not $ok) { $failed++ }
  $rows += "| $t | $(if ($ok) { 'DONE' } else { 'NOT DONE' }) |"
  Write-Host "$t => $(if ($ok) { 'DONE' } else { 'NOT DONE' })"
}
$table = "## Task scoreboard`n`n| Task | Status |`n|---|---|`n" + ($rows -join "`n")
if ($env:GITHUB_STEP_SUMMARY) { $table | Out-File -Append -Encoding utf8 $env:GITHUB_STEP_SUMMARY }
Write-Host $table
exit $failed
