#!/usr/bin/env bash
set -euo pipefail

if [[ $# -ne 2 ]]; then
    echo "usage: ir-compare.sh <stage dumps> <cdelta-stages>" >&2
    exit 2
fi

dumps="$(cd "$1" && pwd)"
stages="$(cd "$(dirname "$2")" && pwd)/$(basename "$2")"
root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$root"

work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
export WORK="$work" STAGES="$stages"
dumps_per_shell=64

roundtrips() {
    local dump out
    out="$(mktemp "$WORK/out.XXXXXX")"
    for dump in "$@"; do
        if "$STAGES" print-ir "$dump" > "$out" && cmp -s "$dump" "$out"; then
            echo same >> "$WORK/results"
        else
            echo "differs: $dump" >> "$WORK/results"
        fi
    done
    rm -f "$out"
}

export -f roundtrips

{
    printf '%s\0' tests/*/Golden/*/*.ir
    find "$dumps" -name '*.ir' -print0
} | xargs -0 -P "$(nproc)" -n "$dumps_per_shell" bash -c 'roundtrips "$@"' _

compared="$(grep -c '^same$' "$work/results" || true)"
differing="$(grep -v '^same$' "$work/results" || true)"
echo "ir round trip: $compared identical"
if [[ -n "$differing" || "$compared" -eq 0 ]]; then
    printf '%s\n' "$differing"
    exit 1
fi
