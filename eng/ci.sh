#!/usr/bin/env bash
set -euo pipefail

root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$root"
unset CDELTA_MODE CDELTA_TARGET CDELTA_FILTER

dotnet build CDelta.slnx
dotnet test CDelta.slnx --no-build

if [[ -x tests/e2e/run.sh ]]; then
    tests/e2e/run.sh
fi
