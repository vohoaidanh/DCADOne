#!/usr/bin/env bash
# Activates the project-local .NET SDK for the CURRENT shell only.
# Usage (source!):  source ./scripts/env.sh
_dcad_root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
if [ ! -x "$_dcad_root/.dotnet/dotnet" ] && [ ! -x "$_dcad_root/.dotnet/dotnet.exe" ]; then
  echo "Local SDK not found. Run ./scripts/install-sdk.sh first." >&2
  return 1 2>/dev/null || exit 1
fi
export DOTNET_ROOT="$_dcad_root/.dotnet"
export DOTNET_MULTILEVEL_LOOKUP=0
export DOTNET_CLI_TELEMETRY_OPTOUT=1
export DOTNET_NOLOGO=1
case ":$PATH:" in *":$DOTNET_ROOT:"*) ;; *) export PATH="$DOTNET_ROOT:$PATH" ;; esac
echo "dcad environment active. dotnet $(dotnet --version)"
unset _dcad_root
