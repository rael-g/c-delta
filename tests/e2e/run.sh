#!/usr/bin/env bash
set -euo pipefail

root="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
export CDC="dotnet $root/artifacts/bin/CDelta.Cli/debug/cdc.dll"

hosted_case=roslyn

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

run_case() {
    local name="$1" output status=ok began="$(date +%s.%N)"
    output="$(cd "$root/tests/e2e/$name" && bash test.sh 2>&1)" || status=FAIL
    if [[ -n "${CDELTA_CASE_TIMES:-}" ]]; then
        awk -v began="$began" -v ended="$(date +%s.%N)" -v name="$name" 'BEGIN { printf "%.1f e2e %s\n", ended - began, name }' >> "$CDELTA_CASE_TIMES"
    fi
    if [[ "$status" == ok ]]; then
        echo "ok   $name"
    else
        printf '%s\nFAIL %s\n' "$output" "$name"
        return 1
    fi
}

export root
export -f run_case
printf '%s\n' "${cases[@]}" | xargs -P "$(getconf _NPROCESSORS_ONLN)" -I {} bash -c 'run_case "$1"' run_case {}
