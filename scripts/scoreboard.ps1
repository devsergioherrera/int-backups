# Deterministic task scoreboard: a task is DONE only when at least one test tagged [Trait("Task","Txx")]
# ran and none of them failed.
param([string]$Solution = "IntBackups.Core.slnx", [string[]]$Tasks = @("T01","T02","T03","T04","T05","T06","T07","T08","T09","T10","T11","T12"))
$ErrorActionPreference = "Continue"
dotnet build $Solution -c Release --nologo
if ($LASTEXITCODE -ne 0) { Write-Error "BUILD FAILED"; exit 1 }
$rows = @(); $failed = 0
foreach ($t in $Tasks) {
  $out = dotnet test $Solution -c Release --no-build --nologo --filter "Task=$t" 2>&1 | Out-String
  $passed = ([regex]::Matches($out, "Passed:\s+(\d+)") | ForEach-Object { [int]$_.Groups[1].Value } | Measure-Object -Sum).Sum
  $fails  = ([regex]::Matches($out, "Failed:\s+(\d+)") | ForEach-Object { [int]$_.Groups[1].Value } | Measure-Object -Sum).Sum
  $ok = ($passed -gt 0) -and ($fails -eq 0)
  if (-not $ok) { $failed++; Write-Host "::group::$t output"; Write-Host $out; Write-Host "::endgroup::" }
  $status = if ($ok) { "DONE" } else { "NOT DONE" }
  $rows += "| $t | $status | $passed | $fails |"
  Write-Host "$t => $status (passed $passed, failed $fails)"
}
$table = "## Task scoreboard`n`n| Task | Status | Passed | Failed |`n|---|---|---|---|`n" + ($rows -join "`n")
if ($env:GITHUB_STEP_SUMMARY) { $table | Out-File -Append -Encoding utf8 $env:GITHUB_STEP_SUMMARY }
Write-Host $table
# Feature branches implement only their own tasks: fail there only on build errors (handled above).
# main must have every task DONE.
if ($env:GITHUB_REF -eq "refs/heads/main" -or $env:STRICT -eq "1") { exit $failed }
exit 0
