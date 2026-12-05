#!/usr/bin/env bash
set -euo pipefail

root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$root"

staged="$(git diff --cached --name-only)"
if [[ -n "$staged" ]] && ! grep -qv '^docs/' <<< "$staged"; then
    exit 0
fi

CDELTA_CASE_TIMES="$(mktemp)"
export CDELTA_CASE_TIMES
trap 'bash eng/slowest.sh "$CDELTA_CASE_TIMES"; rm -f "$CDELTA_CASE_TIMES"' EXIT

dotnet build CDelta.slnx
CDELTA_MODE=Debug CDELTA_TARGET=native CDELTA_STRICT_C=off dotnet test CDelta.slnx --no-build
