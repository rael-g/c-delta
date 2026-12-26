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
export WORK="$work" STAGES="$stages" DUMPS="$dumps"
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

binaries() {
    local dump expected out
    out="$(mktemp "$WORK/out.XXXXXX")"
    for dump in "$@"; do
        if [[ "$dump" == "$DUMPS"/* ]]; then
            expected="${dump%.ir}.cdir"
        else
            expected="$DUMPS/${dump%.ir}.cdir"
        fi

        if "$STAGES" write-ir "$dump" "$out" && cmp -s "$expected" "$out" &&
            "$STAGES" read-ir "$expected" > "$out" && cmp -s "$dump" "$out"; then
            echo same >> "$WORK/binary-results"
        else
            echo "differs in binary: $dump" >> "$WORK/binary-results"
        fi
    done
    rm -f "$out"
}

records() {
    local record out
    out="$(mktemp "$WORK/out.XXXXXX")"
    for record in "$@"; do
        if "$STAGES" rewrite-record "$record" "$out" && cmp -s "$record" "$out"; then
            echo same >> "$WORK/record-results"
        else
            echo "differs as a record: $record" >> "$WORK/record-results"
        fi
    done
    rm -f "$out"
}

export -f roundtrips binaries records

texts() {
    printf '%s\0' tests/*/Golden/*/*.ir
    find "$dumps" -name '*.ir' -print0
}

texts | xargs -0 -P "$(nproc)" -n "$dumps_per_shell" bash -c 'roundtrips "$@"' _
texts | xargs -0 -P "$(nproc)" -n "$dumps_per_shell" bash -c 'binaries "$@"' _
find "$dumps" -name '*.cdrec' -print0 | xargs -0 -P "$(nproc)" -n "$dumps_per_shell" bash -c 'records "$@"' _

status=0
report() {
    local results="$1" label="$2" compared differing
    compared="$(grep -c '^same$' "$results" || true)"
    differing="$(grep -v '^same$' "$results" || true)"
    echo "$label: $compared identical"
    if [[ -n "$differing" || "$compared" -eq 0 ]]; then
        printf '%s\n' "$differing"
        status=1
    fi
}

report "$work/results" "ir round trip"
report "$work/binary-results" "ir binary"
report "$work/record-results" "provider records"
exit "$status"
