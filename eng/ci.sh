#!/usr/bin/env bash
set -euo pipefail

root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$root"
unset CDELTA_MODE CDELTA_TARGET CDELTA_FILTER CDELTA_FULL CDELTA_STRICT_C CDELTA_TOOLCHAIN CDELTA_TOOLCHAIN_DIFFERENTIAL

case "${1:-}" in
    "") ;;
    --full) export CDELTA_FULL=1 ;;
    *) echo "usage: ci.sh [--full]" >&2; exit 2 ;;
esac

logs="$(mktemp -d)"
export CDELTA_CASE_TIMES="$logs/times"
touch "$CDELTA_CASE_TIMES"
trap 'bash eng/slowest.sh "$CDELTA_CASE_TIMES"; rm -rf "$logs"' EXIT

build=()
if [[ -n "${CDELTA_FULL:-}" ]]; then
    eng/publish-editor.sh
    build=(-p:PackEditor=true)
fi
dotnet build CDelta.slnx "${build[@]}"
eng/docs.sh
eng/design.sh
if [[ -n "${CDELTA_FULL:-}" ]]; then
    eng/publish-roslyn.sh
fi

tests/e2e/run.sh > "$logs/e2e" 2>&1 &
cases=$!
status=0
dotnet test CDelta.slnx --no-build || status=1
for project in lib/std/CDelta.Std.csproj packages/*/*.csproj; do
    [[ -e "$project" ]] || continue
    dotnet artifacts/bin/CDelta.Cli/debug/cdc.dll test "$project" || status=1
done
if [[ -n "${CDELTA_FULL:-}" ]]; then
    tests/conformance/run.sh --toolchain-differential || status=1
fi
wait "$cases" || status=1
cat "$logs/e2e"
if [[ "$status" == 0 && -z "$(git status --porcelain --untracked-files=no)" ]]; then
    git rev-parse 'HEAD^{tree}' > "$(git rev-parse --git-dir)/cdelta-ci-tree"
fi
exit "$status"
