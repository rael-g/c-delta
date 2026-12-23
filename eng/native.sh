#!/usr/bin/env bash
set -euo pipefail

root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$root"
source eng/dotnet-env.sh

cdc="artifacts/bin/CDelta.Cli/debug/cdc.dll"
status=0
for project in src/native/*/*.csproj; do
    dotnet "$cdc" test "$project" || status=1
done
eng/ir-compare.sh || status=1
exit "$status"
