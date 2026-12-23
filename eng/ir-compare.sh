#!/usr/bin/env bash
set -euo pipefail

root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$root"
source eng/dotnet-env.sh

work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
export CDC="$root/artifacts/bin/CDelta.Cli/debug/cdc.dll" WORK="$work"
export STAGES="$work/cdelta-stages"

dotnet "$CDC" build src/native/CDelta.Stages/CDelta.Stages.csproj -o "$STAGES"

roundtrip() {
    local dump="$1" name="$2"
    if "$STAGES" print-ir "$dump" > "$dump.out" && cmp -s "$dump" "$dump.out"; then
        echo same >> "$WORK/results"
    else
        echo "differs: $name" >> "$WORK/results"
    fi
}

compare_case() {
    local source="$1" stage slot
    slot="$(mktemp -d "$WORK/case.XXXXXX")"
    cd "$slot"
    for stage in lowered instantiated final; do
        if dotnet "$CDC" ir "$source" --stage "$stage" > "$stage.ir" 2> /dev/null; then
            roundtrip "$slot/$stage.ir" "$source ($stage)"
        fi
    done
    cd /
    rm -rf "$slot"
}

export -f roundtrip compare_case

for golden in tests/*/Golden/*/*.ir; do
    cp "$golden" "$work/golden.ir"
    roundtrip "$work/golden.ir" "$golden"
done

find "$root/tests/conformance" -name '*.csz' -print0 |
    xargs -0 -P "$(nproc)" -I{} bash -c 'compare_case "$1"' _ {}

compared="$(grep -c '^same$' "$work/results" || true)"
differing="$(grep -v '^same$' "$work/results" || true)"
echo "ir round trip: $compared identical"
if [[ -n "$differing" || "$compared" -eq 0 ]]; then
    printf '%s\n' "$differing"
    exit 1
fi
