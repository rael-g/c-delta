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

instantiations() {
    local record dir out errors code
    out="$(mktemp "$WORK/out.XXXXXX")"
    errors="$(mktemp "$WORK/out.XXXXXX")"
    for record in "$@"; do
        dir="${record%/*}"
        [[ -f "$dir/instantiated.ir" ]] || continue
        code=0
        "$STAGES" instantiate "$record" > "$out" 2> "$errors" || code=$?
        if [[ "$code" -eq 0 ]] && cmp -s "$dir/instantiated.ir" "$out" &&
            cmp -s "$dir/instantiated.diagnostics" "$errors"; then
            echo same >> "$WORK/instantiation-results"
        else
            echo "differs in instantiation (exit $code): $record" >> "$WORK/instantiation-results"
        fi
    done
    rm -f "$out" "$errors"
}

cached() {
    diff -r --exclude='*.lock' "$1" "$2" > /dev/null
}

warmed() {
    sed -E 's/ size [0-9]+ align [0-9]+//; s/ @[0-9]+( |$)/\1/g; s/synthetic:heap:[0-9]+/synthetic:heap/g' "$1" |
        LC_ALL=C sort
}

comptime_caches() {
    local record dir scratch entries
    for record in "$@"; do
        dir="${record%/*}"
        [[ -f "$dir/instantiated.ir" && -d "$dir/comptime-identities" ]] || continue
        scratch="$(mktemp -d "$WORK/cache.XXXXXX")"
        mkdir -p "$dir/comptime-cache" "$scratch/cold" "$scratch/identities"
        if "$STAGES" instantiate "$record" "$scratch/cold" "$dir/compiler" "$scratch/identities" > "$scratch/out" 2> "$scratch/errors" &&
            cmp -s "$dir/instantiated.ir" "$scratch/out" &&
            cmp -s "$dir/instantiated.diagnostics" "$scratch/errors" &&
            cached "$dir/comptime-identities" "$scratch/identities" &&
            cached "$dir/comptime-cache" "$scratch/cold"; then
            echo same >> "$WORK/cache-results"
        else
            echo "differs with a cold cache: $record" >> "$WORK/cache-results"
        fi

        cp -r "$dir/comptime-cache" "$scratch/warm"
        if "$STAGES" instantiate "$record" "$scratch/warm" "$dir/compiler" "$scratch/identities" warm > "$scratch/out" 2> "$scratch/errors" &&
            cmp -s <(warmed "$dir/instantiated.ir") <(warmed "$scratch/out") &&
            cmp -s "$dir/instantiated.diagnostics" "$scratch/errors" &&
            cached "$dir/comptime-cache" "$scratch/warm"; then
            echo same >> "$WORK/warm-results"
        else
            echo "differs with a warm cache: $record" >> "$WORK/warm-results"
        fi

        entries="$(find "$dir/comptime-cache" -type f ! -name '*.lock' | wc -l)"
        echo "$entries" >> "$WORK/cache-entries"
        rm -rf "$scratch"
    done
}

hook_runs() {
    local record dir name scratch
    for record in "$@"; do
        dir="${record%/*}"
        name="${record##*/}"
        name="${name%.cdrec}"
        scratch="$(mktemp -d "$WORK/hooks.XXXXXX")"
        mkdir -p "$dir/$name-cache" "$scratch/cold" "$scratch/identities"
        if "$STAGES" hooks "$record" > "$scratch/out" 2> "$scratch/errors" &&
            cmp -s "$dir/$name.output" "$scratch/out" &&
            cmp -s "$dir/$name.diagnostics" "$scratch/errors"; then
            echo same >> "$WORK/hook-results"
        else
            echo "differs in the hooks: $record" >> "$WORK/hook-results"
        fi

        if "$STAGES" hooks "$record" "$scratch/cold" "$dir/compiler" "$scratch/identities" > "$scratch/out" 2> "$scratch/errors" &&
            cmp -s "$dir/$name.output" "$scratch/out" &&
            cmp -s "$dir/$name.diagnostics" "$scratch/errors" &&
            cached "$dir/$name-identities" "$scratch/identities" &&
            cached "$dir/$name-cache" "$scratch/cold"; then
            echo same >> "$WORK/hook-cache-results"
        else
            echo "differs in the hooks with a cold cache: $record" >> "$WORK/hook-cache-results"
        fi

        cp -r "$dir/$name-cache" "$scratch/warm"
        if "$STAGES" hooks "$record" "$scratch/warm" "$dir/compiler" "$scratch/identities" warm > "$scratch/out" 2> "$scratch/errors" &&
            cmp -s "$dir/$name.output" "$scratch/out" &&
            cached "$dir/$name-cache" "$scratch/warm"; then
            echo same >> "$WORK/hook-warm-results"
        else
            echo "differs in the hooks with a warm cache: $record" >> "$WORK/hook-warm-results"
        fi

        grep -a -c '^hook ' "$dir/$name.output" >> "$WORK/hooks-run" || true
        find "$dir/$name-cache" -type f ! -name '*.lock' | wc -l >> "$WORK/hook-entries"
        rm -rf "$scratch"
    done
}

export -f hook_runs roundtrips binaries records instantiations cached warmed comptime_caches

texts() {
    printf '%s\0' tests/*/Golden/*/*.ir
    find "$dumps" -name '*.ir' -print0
}

texts | xargs -0 -P "$(nproc)" -n "$dumps_per_shell" bash -c 'roundtrips "$@"' _
texts | xargs -0 -P "$(nproc)" -n "$dumps_per_shell" bash -c 'binaries "$@"' _
find "$dumps" -name '*.cdrec' -print0 | xargs -0 -P "$(nproc)" -n "$dumps_per_shell" bash -c 'records "$@"' _
find "$dumps" -name provider.cdrec -print0 | xargs -0 -P "$(nproc)" -n "$dumps_per_shell" bash -c 'instantiations "$@"' _
find "$dumps" -name provider.cdrec -print0 | xargs -0 -P "$(nproc)" -n "$dumps_per_shell" bash -c 'comptime_caches "$@"' _
find "$dumps" -name 'hooks-*.cdrec' -print0 | xargs -0 -P "$(nproc)" -n "$dumps_per_shell" bash -c 'hook_runs "$@"' _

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
report "$work/instantiation-results" "instantiation"
report "$work/cache-results" "comptime cache, cold"
report "$work/warm-results" "comptime cache, warm"
awk '{ total += $1 } END { print "comptime cache entries: " total + 0 }' "$work/cache-entries"
report "$work/hook-results" "hook records"
report "$work/hook-cache-results" "hook cache, cold"
report "$work/hook-warm-results" "hook cache, warm"
awk '{ total += $1 } END { print "hooks run: " total + 0 }' "$work/hooks-run"
awk '{ total += $1 } END { print "hook cache entries: " total + 0 }' "$work/hook-entries"
exit "$status"
