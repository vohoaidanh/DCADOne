# Installs the .NET SDK pinned in global.json into <repo>/.dotnet (project-local, no machine-wide changes).
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$installDir = Join-Path $root '.dotnet'
$script = Join-Path ([IO.Path]::GetTempPath()) 'dotnet-install.ps1'

Invoke-WebRequest -UseBasicParsing -Uri 'https://dot.net/v1/dotnet-install.ps1' -OutFile $script
& $script -JSonFile (Join-Path $root 'global.json') -InstallDir $installDir -NoPath
Write-Host "Installed to $installDir. Activate with: . ./scripts/env.ps1"
