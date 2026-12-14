# T13: publish the self-contained, unpackaged desktop app.
param([string]$Output = "artifacts/publish", [string]$Version = "0.1.0")
$ErrorActionPreference = "Stop"
dotnet publish src/IntBackups.Desktop -c Release -r win-x64 -p:Platform=x64 -p:Version=$Version -o $Output --nologo
if ($LASTEXITCODE -ne 0) { throw "publish failed ($LASTEXITCODE)" }
