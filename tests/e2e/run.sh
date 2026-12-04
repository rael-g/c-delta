#!/usr/bin/env bash
set -euo pipefail

root="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
export CDC="dotnet $root/artifacts/bin/CDelta.Cli/debug/cdc.dll"

if [[ $# -gt 0 ]]; then
    cases=("$@")
else
    cases=()
    for directory in "$root"/tests/e2e/*/; do
        cases+=("$(basename "$directory")")
    done
fi

run_case() {
    local name="$1" output status=ok
    output="$(cd "$root/tests/e2e/$name" && bash test.sh 2>&1)" || status=FAIL
    if [[ "$status" == ok ]]; then
        echo "ok   $name"
    else
        printf '%s\nFAIL %s\n' "$output" "$name"
        return 1
    fi
}

export root
export -f run_case
printf '%s\n' "${cases[@]}" | xargs -P "$(nproc)" -I {} bash -c 'run_case "$1"' run_case {}
