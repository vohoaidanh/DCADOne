#!/usr/bin/env bash
# Installs the .NET SDK pinned in global.json into <repo>/.dotnet (project-local, no machine-wide changes).
set -euo pipefail
root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
script="$(mktemp)"
trap 'rm -f "$script"' EXIT

curl -sSfL https://dot.net/v1/dotnet-install.sh -o "$script"
bash "$script" --jsonfile "$root/global.json" --install-dir "$root/.dotnet" --no-path
echo "Installed to $root/.dotnet. Activate with: source ./scripts/env.sh"
