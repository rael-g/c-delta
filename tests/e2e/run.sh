#!/usr/bin/env bash
set -euo pipefail

root="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
export CDC="dotnet $root/artifacts/bin/CDelta.Cli/debug/cdc.dll"
source "$root/eng/dotnet-env.sh"
export DOTNET_TieredPGO="${DOTNET_TieredPGO:-0}"

hosted_case=roslyn
leftover_minutes=180

durations="${XDG_CACHE_HOME:-$HOME/.cache}/cdelta/e2e/case-seconds"
unmeasured_seconds=100000

remove_leftovers() {
    local cache="${XDG_CACHE_HOME:-$HOME/.cache}"
    find "$cache" -maxdepth 1 -type d \( -name 'cdelta-sdk.??????' -o -name 'cdelta-release.??????' \) \
        -mmin "+$leftover_minutes" -exec rm -rf {} + 2> /dev/null || true
    find "$cache/cdelta/e2e" -mindepth 2 -maxdepth 2 -type d -name 'extract.??????' \
        -mmin "+$leftover_minutes" -exec rm -rf {} + 2> /dev/null || true
}
remove_leftovers

share_cache() {
    local real="${XDG_CACHE_HOME:-$HOME/.cache}/cdelta" run
    run="$(mktemp -d)"
    mkdir -p "$run/cdelta" "$real/e2e"
    local shared
    for shared in zig sources comptime e2e; do
        [[ -e "$real/$shared" ]] && ln -s "$real/$shared" "$run/cdelta/$shared"
    done
    echo "$run"
}

extract_sdk() {
    local packages="$root/artifacts/packages" into="$1" sdk version
    sdk=("$packages"/CDelta.Sdk.*.nupkg)
    [[ -e "${sdk[0]}" ]] || return 0
    version="$(basename "${sdk[0]}" .nupkg)"
    version="${version#CDelta.Sdk.}"
    if command -v cygpath > /dev/null; then
        packages="$(cygpath -m "$packages")"
    fi
    mkdir "$into/seed"
    printf '<configuration><packageSources><clear /><add key="cdelta" value="%s" /></packageSources></configuration>\n' \
        "$packages" > "$into/seed/nuget.config"
    printf '<Project Sdk="CDelta.Sdk/%s" />\n' "$version" > "$into/seed/seed.csproj"
    NUGET_PACKAGES="$into/packages" dotnet restore "$into/seed/seed.csproj" > "$into/restore.log" 2>&1 \
        || { cat "$into/restore.log" >&2; return 1; }
    chmod -R a-w "$into/packages"
    export CDELTA_E2E_SDK_PACKAGES="$into/packages"
}

remove_run() {
    chmod -R u+w "$sdk_run"
    rm -rf "$sdk_run" ${run_cache:+"$run_cache"}
}

run_cache=
sdk_run="$(mktemp -d)"
trap remove_run EXIT
if [[ -z "${CDELTA_CACHE_DIR:-}" ]]; then
    run_cache="$(share_cache)"
    export XDG_CACHE_HOME="$run_cache"
fi
extract_sdk "$sdk_run"

if [[ $# -gt 0 ]]; then
    cases=("$@")
else
    cases=()
    for directory in "$root"/tests/e2e/*/; do
        if [[ "$(basename "$directory")" == "$hosted_case" && -z "${CDELTA_FULL:-}" ]]; then
            continue
        fi
        cases+=("$(basename "$directory")")
    done
fi

longest_first() {
    local history="$durations"
    [[ -f "$history" ]] || history=/dev/null
    printf '%s\n' "$@" | LC_ALL=C awk -v unmeasured="$unmeasured_seconds" -v history="$history" '
        BEGIN { while ((getline line < history) > 0) { split(line, field, " "); seconds[field[1]] = field[2] } }
        { print ($1 in seconds ? seconds[$1] : unmeasured), $1 }' | LC_ALL=C sort -s -k1,1gr | cut -d' ' -f2
}

remember_durations() {
    local history="$durations" merged
    [[ -f "$history" ]] || history=/dev/null
    mkdir -p "$(dirname "$durations")"
    merged="$(mktemp "$durations.XXXXXX")"
    awk '{ seconds[$1] = $2 } END { for (name in seconds) print name, seconds[name] }' "$history" "$sdk_run/durations" > "$merged"
    mv "$merged" "$durations"
}

run_case() {
    local name="$1" output status=ok began="$(date +%s.%N)"
    output="$(cd "$root/tests/e2e/$name" && bash test.sh 2>&1)" || status=FAIL
    local seconds
    seconds="$(LC_ALL=C awk -v began="$began" -v ended="$(date +%s.%N)" 'BEGIN { printf "%.1f", ended - began }')"
    echo "$name $seconds" >> "$sdk_run/durations"
    if [[ -n "${CDELTA_CASE_TIMES:-}" ]]; then
        echo "$seconds e2e $name" >> "$CDELTA_CASE_TIMES"
    fi
    if [[ "$status" == ok ]]; then
        echo "ok   $name"
    else
        printf '%s\nFAIL %s\n' "$output" "$name"
        return 1
    fi
}

export root sdk_run
export -f run_case
: > "$sdk_run/durations"
status=0
longest_first "${cases[@]}" | xargs -P "$(getconf _NPROCESSORS_ONLN)" -I {} bash -c 'run_case "$1"' run_case {} || status=$?
remember_durations
exit "$status"
