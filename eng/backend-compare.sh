#!/usr/bin/env bash
set -euo pipefail

if [[ $# -ne 2 ]]; then
    echo "usage: backend-compare.sh <stage dumps> <cdelta-stages>" >&2
    exit 2
fi

dumps="$(cd "$1" && pwd)"
stages="$(cd "$(dirname "$2")" && pwd)/$(basename "$2")"
root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$root"

work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
export WORK="$work" STAGES="$stages" DUMPS="$dumps"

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
    local build="$1" final slot name stem package mode target
    final="$build/final.ir"
    mode="${build##*/}"
    target="${mode#*-}"
    mode="${mode%%-*}"
    name="${build%/*}"
    stem="${name##*/}"
    package="${stem//[^A-Za-z0-9._-]/_}"
    name="${name#"$DUMPS"/} [$mode, $target]"
    if [[ ! -e "$build/$package.c" ]]; then
        return 0
    fi

    slot="$(mktemp -d "$WORK/case.XXXXXX")"
    local options=(--link-libc --package "$package")
    if [[ "$mode" == Debug || "$mode" == ReleaseSafe ]]; then
        options+=(--line-directives --stack-traces --debug-symbols)
        if [[ "$target" != wasm* ]]; then
            options+=(--frame-capture)
        fi
    fi

    local mine="$slot/mine" identical=1
    if ! "$STAGES" emit-c "$final" "$mine" "${options[@]}" > "$slot/stage.log" 2>&1; then
        echo "differs: $name (cdelta-stages failed: $(head -c 400 "$slot/stage.log"))" \
            >> "$WORK/results"
    else
        local symbols="$build/$package.symbols" id
        if [[ -e "$symbols" ]]; then
            id="$(awk 'NR == 1 { print $3 }' "$symbols")"
            sed -i.bak -e "s/@@CD_BUILD_ID@@/$id/g" -e "s/@@CD_BUILD_HIGH@@/${id:0:16}/g" \
                -e "s/@@CD_BUILD_LOW@@/${id:16}/g" "$mine.c"
            tail -n +2 "$symbols" > "$slot/functions"
        fi

        same_file "$build/$package.c" "$mine.c" "$name .c" || identical=0
        same_file "$build/$package.libc.c" "$mine.libc.c" "$name .libc.c" || identical=0
        same_file "$build/$package.h" "$mine.h" "$name .h" || identical=0
        same_file "$slot/functions" "$mine.functions" "$name functions" || identical=0
        local extension
        for extension in gdb.py lldb.py natvis; do
            same_file "$build/$package.$extension" "$mine.$extension" "$name .$extension" ||
                identical=0
        done

        if [[ "$identical" == 1 ]]; then
            echo same >> "$WORK/results"
        fi
    fi

    rm -rf "$slot"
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

find "$dumps" -name final.ir -print0 |
    xargs -0 -P "$(nproc)" -I{} bash -c 'compare_build "${1%/*}"' _ {}

compared="$(grep -c '^same$' "$work/results" || true)"
differing="$(grep -v '^same$' "$work/results" || true)"
echo "backend output: $compared identical, $(grep -c '^differs' "$work/results" || true) different"
if [[ -n "$differing" || "$compared" -eq 0 ]]; then
    printf '%s\n' "$differing"
    exit 1
fi
