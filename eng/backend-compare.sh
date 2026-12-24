#!/usr/bin/env bash
set -euo pipefail

root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$root"
source eng/dotnet-env.sh

work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
mkdir -p "$work/shared/comptime" "$work/shared/objects" "$work/shared/zig"
export CDC="$root/artifacts/bin/CDelta.Cli/debug/cdc.dll" WORK="$work"
export STAGES="$work/cdelta-stages"

dotnet "$CDC" build src/native/CDelta.Stages/CDelta.Stages.csproj -o "$STAGES"

case "$(uname -m)" in
    aarch64 | arm64) export HOST_TARGET=aarch64-linux-gnu ;;
    *) export HOST_TARGET=x86_64-linux-gnu ;;
esac
case "$(uname -s)" in
    Darwin) export HOST_TARGET="${HOST_TARGET%-linux-gnu}-macos-none" ;;
    MINGW* | MSYS*) export HOST_TARGET="${HOST_TARGET%-linux-gnu}-windows-gnu" ;;
esac

same_file() {
    local expected="$1" actual="$2" label="$3"
    if [[ ! -e "$expected" && ! -e "$actual" ]]; then
        return 0
    fi

    if ! cmp -s "$expected" "$actual"; then
        echo "differs: $label" >> "$WORK/results"
        return 1
    fi
}

compare_build() {
    local source="$1" target="$2" mode="$3" slot stem name package intermediate dump
    slot="$(mktemp -d "$WORK/case.XXXXXX")"
    mkdir -p "$slot/cache" "$slot/out"
    ln -s "$WORK/shared/comptime" "$WORK/shared/objects" "$WORK/shared/zig" "$slot/cache/"
    stem="$(basename "$source" .csz)"
    package="${stem//[^A-Za-z0-9._-]/_}"
    name="${source#"$PWD"/} [$mode, $target]"
    CDELTA_CACHE_DIR="$slot/cache" dotnet "$CDC" build "$source" --target "$target" \
        --mode "$mode" --emit-c --dump-ir final -o "$slot/out/program" > "$slot/log" 2>&1 || true

    dump="$(find "$slot/cache/files" -name final.ir 2> /dev/null || true)"
    intermediate="${dump%/ir/final.ir}"
    if [[ -n "$dump" && -e "$intermediate/$package.c" ]]; then
        local options=(--link-libc --package "$package")
        if [[ "$mode" == Debug || "$mode" == ReleaseSafe ]]; then
            options+=(--line-directives --stack-traces --debug-symbols)
            if [[ "$target" != wasm* ]]; then
                options+=(--frame-capture)
            fi
        fi

        local mine="$slot/mine" identical=1
        if ! "$STAGES" emit-c "$dump" "$mine" "${options[@]}" > "$slot/stage.log" 2>&1; then
            echo "differs: $name (cdelta-stages failed: $(head -c 400 "$slot/stage.log"))" \
                >> "$WORK/results"
        else
            local symbols="$slot/out/$package.symbols" id
            if [[ -e "$symbols" ]]; then
                id="$(awk 'NR == 1 { print $3 }' "$symbols")"
                sed -i.bak -e "s/@@CD_BUILD_ID@@/$id/g" -e "s/@@CD_BUILD_HIGH@@/${id:0:16}/g" \
                    -e "s/@@CD_BUILD_LOW@@/${id:16}/g" "$mine.c"
                tail -n +2 "$symbols" > "$slot/functions"
            fi

            same_file "$intermediate/$package.c" "$mine.c" "$name .c" || identical=0
            same_file "$intermediate/$package.libc.c" "$mine.libc.c" "$name .libc.c" || identical=0
            same_file "$intermediate/$package.h" "$mine.h" "$name .h" || identical=0
            same_file "$slot/functions" "$mine.functions" "$name functions" || identical=0
            local extension
            for extension in gdb.py lldb.py natvis; do
                same_file "$slot/out/$package.$extension" "$mine.$extension" \
                    "$name .$extension" || identical=0
            done

            if [[ "$identical" == 1 ]]; then
                echo same >> "$WORK/results"
            fi
        fi
    fi

    rm -rf "$slot"
}

builds() {
    local source stem targets modes target mode
    for source in "$root"/tests/conformance/*/*.csz; do
        stem="${source%.csz}"
        if [[ -e "$stem.targets" ]]; then
            read -r -d '' -a targets < "$stem.targets" || true
        else
            targets=("$HOST_TARGET")
        fi

        if [[ -e "$stem.modes" ]]; then
            read -r -d '' -a modes < "$stem.modes" || true
        else
            modes=(Debug ReleaseFast)
        fi

        for target in $(printf '%s\n' "${targets[@]/#native/$HOST_TARGET}" | sort -u); do
            for mode in "${modes[@]}"; do
                if [[ "$mode" == Debug || "$mode" == ReleaseFast ]]; then
                    printf '%s\0%s\0%s\0' "$source" "$target" "$mode"
                fi
            done
        done
    done
}

compare_golden() {
    local dump="$1" stem name slot identical=1 extension
    stem="${dump%.ir}"
    name="${stem#"$PWD"/}"
    slot="$(mktemp -d "$WORK/golden.XXXXXX")"
    local options=()
    mapfile -t options < "$stem.options"
    if ! "$STAGES" emit-c "$dump" "$slot/mine" "${options[@]}" > "$slot/log" 2>&1; then
        echo "differs: $name (cdelta-stages failed: $(head -c 400 "$slot/log"))" >> "$WORK/results"
    else
        for extension in c libc.c h functions gdb.py lldb.py natvis; do
            same_file "$stem.$extension" "$slot/mine.$extension" "$name .$extension" ||
                identical=0
        done

        if [[ "$identical" == 1 ]]; then
            echo same >> "$WORK/results"
        fi
    fi

    rm -rf "$slot"
}

export -f same_file compare_build

for golden in tests/CDelta.Backend.C.Tests/Golden/Stage/*.ir; do
    compare_golden "$golden"
done

builds | xargs -0 -P "$(nproc)" -n 3 bash -c 'compare_build "$1" "$2" "$3"' _

compared="$(grep -c '^same$' "$work/results" || true)"
differing="$(grep -v '^same$' "$work/results" || true)"
echo "backend output: $compared identical, $(grep -c '^differs' "$work/results" || true) different"
if [[ -n "$differing" || "$compared" -eq 0 ]]; then
    printf '%s\n' "$differing"
    exit 1
fi
