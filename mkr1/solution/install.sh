#!/usr/bin/env bash
# Pack the CLI as a dotnet tool and (re)install it globally as `commitai`.
set -euo pipefail
cd "$(dirname "$0")"

dotnet pack src/CommitAi.Cli -c Release
dotnet tool uninstall --global CommitAi.Tool >/dev/null 2>&1 || true
dotnet tool install --global CommitAi.Tool --add-source ./nupkg --no-cache

echo
echo "Installed. Run: commitai --help"
echo "If 'commitai' is not found, add ~/.dotnet/tools to your PATH."
