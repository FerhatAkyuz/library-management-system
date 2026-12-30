# Builds and starts ATLAS (run scripts\start-sql.ps1 once before).
$ErrorActionPreference = 'Stop'
Set-Location (Split-Path -Parent $PSScriptRoot)
dotnet run --project src/ATLAS.Desktop -c Release
