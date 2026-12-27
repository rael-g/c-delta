#!/usr/bin/env bash
set -euo pipefail

if [[ $# -ne 2 ]]; then
    echo "usage: core-compare.sh <stage dumps> <cdelta-stages>" >&2
    exit 2
fi

dumps="$(cd "$1" && pwd)"
stages="$(cd "$(dirname "$2")" && pwd)/$(basename "$2")"
root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$root"

work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
export WORK="$work" STAGES="$stages" DUMPS="$dumps"

compare() {
    local input="$1" expected="$2" label="$3" out
    shift 3
    out="$(mktemp "$WORK/out.XXXXXX")"
    if ! "$STAGES" finalize-ir "$input" "$@" > "$out" 2> "$out.log"; then
        echo "differs: $label (cdelta-stages failed: $(head -c 400 "$out.log"))" >> "$WORK/results"
    elif cmp -s "$expected" "$out"; then
        echo same >> "$WORK/results"
    else
        echo "differs: $label" >> "$WORK/results"
    fi

    rm -f "$out" "$out.log"
}

compare_build() {
    local build="$1" name mode target
    if [[ ! -e "$build/instantiated.ir" ]]; then
        return 0
    fi

    mode="${build##*/}"
    target="${mode#*-}"
    mode="${mode%%-*}"
    name="${build%/*}"
    name="${name#"$DUMPS"/} [$mode, $target]"
    local options=()
    if [[ -e "$build/finalize.options" ]]; then
        mapfile -t options < "$build/finalize.options"
    fi

    compare "$build/instantiated.ir" "$build/final.ir" "$name" --target "$target" --mode "$mode" \
        "${options[@]}"
}

export -f compare compare_build

for golden in tests/CDelta.Core.Tests/Golden/Stage/*.options; do
    stem="${golden%.options}"
    mapfile -t options < "$golden"
    compare "$stem.ir" "$stem.final.ir" "$stem" "${options[@]}"
done

find "$dumps" -name final.ir -print0 |
    xargs -0 -P "$(nproc)" -I{} bash -c 'compare_build "${1%/*}"' _ {}

compared="$(grep -c '^same$' "$work/results" || true)"
differing="$(grep -v '^same$' "$work/results" || true)"
echo "core output: $compared identical, $(grep -c '^differs' "$work/results" || true) different"
if [[ -n "$differing" || "$compared" -eq 0 ]]; then
    printf '%s\n' "$differing"
    exit 1
fi
