# Activates the project-local .NET SDK for the CURRENT PowerShell session only.
# Usage (dot-source!):  . ./scripts/env.ps1
$root = Split-Path $PSScriptRoot -Parent
$dotnet = Join-Path $root '.dotnet'
if (-not (Test-Path (Join-Path $dotnet 'dotnet.exe'))) {
    Write-Warning "Local SDK not found. Run ./scripts/install-sdk.ps1 first."
    return
}
$env:DOTNET_ROOT = $dotnet
$env:DOTNET_MULTILEVEL_LOOKUP = '0'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_NOLOGO = '1'
if (-not ($env:PATH -split ';' | Where-Object { $_ -eq $dotnet })) {
    $env:PATH = "$dotnet;$env:PATH"
}
Write-Host "dcad environment active. dotnet $(& dotnet --version)"
