# Installs the .NET SDK pinned in global.json into <repo>/.dotnet (project-local, no machine-wide changes).
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$installDir = Join-Path $root '.dotnet'
$script = Join-Path ([IO.Path]::GetTempPath()) ("dotnet-install-{0}.ps1" -f [guid]::NewGuid())
[Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12

Invoke-WebRequest -UseBasicParsing -Uri 'https://dot.net/v1/dotnet-install.ps1' -OutFile $script
& $script -JSonFile (Join-Path $root 'global.json') -InstallDir $installDir -NoPath
Remove-Item $script -ErrorAction SilentlyContinue
Write-Host "Installed to $installDir. Activate with: . ./scripts/env.ps1"
