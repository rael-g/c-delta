#!/usr/bin/env bash
set -euo pipefail

root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$root"
source eng/dotnet-env.sh

staged="$(git diff --cached --name-only)"
if [[ -n "$staged" ]] && ! grep -qv '^docs/' <<< "$staged"; then
    exit 0
fi

CDELTA_CASE_TIMES="$(mktemp)"
export CDELTA_CASE_TIMES
source eng/phases.sh
phases_begin "$(mktemp)"
trap 'phases_report; bash eng/slowest.sh "$CDELTA_CASE_TIMES"; rm -f "$CDELTA_CASE_TIMES" "$phase_times"' EXIT

phase workflows actionlint
phase scripts bash -c 'git ls-files -z "*.sh" eng/hooks | xargs -0 shellcheck --include=SC2251'
phase build dotnet build CDelta.slnx
phase native eng/native.sh
phase "unit tests" dotnet test CDelta.slnx --no-build --filter "FullyQualifiedName!~CDelta.Conformance.Tests"
CDELTA_MODE=Debug CDELTA_TARGET=native CDELTA_STRICT_C=off phase conformance \
    dotnet test tests/CDelta.Conformance.Tests --no-build \
    --filter "FullyQualifiedName!~ToolchainDifferentialTests"
