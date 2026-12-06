#!/usr/bin/env bash
set -euo pipefail

root="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"

while [[ $# -gt 0 ]]; do
    case "$1" in
        --full) export CDELTA_FULL=1; shift ;;
        --mode) export CDELTA_MODE="$2"; shift 2 ;;
        --target) export CDELTA_TARGET="$2"; shift 2 ;;
        --filter) export CDELTA_FILTER="$2"; shift 2 ;;
        --toolchain-differential) export CDELTA_TOOLCHAIN_DIFFERENTIAL=1; shift ;;
        --toolchain) export CDELTA_TOOLCHAIN="$2"; shift 2 ;;
        *) echo "usage: run.sh [--full] [--mode m] [--target t] [--filter text] [--toolchain t] [--toolchain-differential]" >&2; exit 2 ;;
    esac
done

cd "$root"
if [[ -n "${CDELTA_TOOLCHAIN_DIFFERENTIAL:-}" ]]; then
    dotnet test tests/CDelta.Conformance.Tests --filter "FullyQualifiedName~ToolchainDifferentialTests"
else
    dotnet test tests/CDelta.Conformance.Tests
fi
