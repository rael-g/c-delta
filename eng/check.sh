#!/usr/bin/env bash
set -euo pipefail

root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$root"

staged="$(git diff --cached --name-only)"
if [[ -n "$staged" ]] && ! grep -qv '^docs/' <<< "$staged"; then
    exit 0
fi

dotnet build CDelta.slnx
CDELTA_MODE=Debug CDELTA_TARGET=native dotnet test CDelta.slnx --no-build --filter 'FullyQualifiedName!~StrictCTests'
