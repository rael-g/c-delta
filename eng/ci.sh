#!/usr/bin/env bash
set -euo pipefail

root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$root"
source eng/dotnet-env.sh
unset CDELTA_MODE CDELTA_TARGET CDELTA_FILTER CDELTA_FULL CDELTA_STRICT_C CDELTA_TOOLCHAIN CDELTA_TOOLCHAIN_DIFFERENTIAL \
    CDELTA_STAGE_DUMPS

case "${1:-}" in
    "") ;;
    --full) export CDELTA_FULL=1 ;;
    *) echo "usage: ci.sh [--full]" >&2; exit 2 ;;
esac

std_and_package_tests() {
    local project status=0
    for project in lib/std/CDelta.Std.csproj packages/*/*.csproj; do
        [[ -e "$project" ]] || continue
        compgen -G "$(dirname "$project")/*.csz" > /dev/null || continue
        dotnet artifacts/bin/CDelta.Cli/debug/cdc.dll test "$project" || status=1
    done
    dotnet artifacts/bin/CDelta.Cli/debug/cdc.dll build benchmarks/allocators/allocators.csproj \
        -o "$logs/allocators" || status=1
    return "$status"
}

logs="$(mktemp -d)"
export CDELTA_CASE_TIMES="$logs/times"
touch "$CDELTA_CASE_TIMES"
source eng/phases.sh
phases_begin "$logs/phases"
trap 'phases_report; bash eng/slowest.sh "$CDELTA_CASE_TIMES"; rm -rf "$logs"' EXIT

build=()
if [[ -n "${CDELTA_FULL:-}" ]]; then
    phase "publish editor" eng/publish-editor.sh
    build=(-p:PackEditor=true)
fi
phase build dotnet build CDelta.slnx "${build[@]}"
phase native eng/native.sh
phase docs eng/docs.sh
phase design eng/design.sh
if [[ -n "${CDELTA_FULL:-}" ]]; then
    phase "publish roslyn" eng/publish-roslyn.sh
fi

phase e2e tests/e2e/run.sh > "$logs/e2e" 2>&1 &
cases=$!
status=0
phase "unit tests" dotnet test CDelta.slnx --no-build --filter "FullyQualifiedName!~CDelta.Conformance.Tests" || status=1
phase "std and package tests" std_and_package_tests || status=1
dumps="$logs/stage-dumps" stages="$logs/cdelta-stages"
phase conformance env CDELTA_STAGE_DUMPS="$dumps" dotnet test tests/CDelta.Conformance.Tests \
    --no-build --filter "FullyQualifiedName!~ToolchainDifferentialTests" || status=1
phase "stages tool" dotnet artifacts/bin/CDelta.Cli/debug/cdc.dll build \
    src/native/CDelta.Stages/CDelta.Stages.csproj --mode ReleaseSafe -o "$stages" || status=1
phase registry-compare eng/registry-compare.sh "$dumps" "$stages" || status=1
phase ir-compare eng/ir-compare.sh "$dumps" "$stages" || status=1
phase backend-compare eng/backend-compare.sh "$dumps" "$stages" || status=1
phase core-compare eng/core-compare.sh "$dumps" "$stages" || status=1
if [[ -n "${CDELTA_FULL:-}" ]]; then
    phase "toolchain differential" tests/conformance/run.sh --toolchain-differential || status=1
fi
wait "$cases" || status=1
cat "$logs/e2e"
if [[ "$status" == 0 && -z "$(git status --porcelain --untracked-files=no)" ]]; then
    git rev-parse 'HEAD^{tree}' > "$(git rev-parse --git-dir)/cdelta-ci-tree"
fi
exit "$status"
