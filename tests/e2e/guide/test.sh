set -euo pipefail

work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
samples="$(cd ../../../samples && pwd)"
sdk="$(cd ../../../sdk/CDelta.Sdk/Sdk && pwd)"

check() {
    local directory="$1" expected=0 output="$work/$(basename "$1").output"
    [[ -f "$directory/exitcode" ]] && expected="$(cat "$directory/exitcode")"
    set +e
    "${@:2}" > "$output" 2>&1
    local status=$?
    set -e
    test "$status" = "$expected" || return 1
    if [[ -f "$directory/contains.txt" ]]; then
        while IFS= read -r line; do
            grep -qF -- "$line" "$output" || return 1
        done < "$directory/contains.txt"
    else
        diff "$directory/expected.txt" "$output"
    fi
}

sample() {
    local directory="$1" name project source mode copy
    name="$(basename "$directory")"
    project="$(ls "$directory"*.csproj 2> /dev/null || true)"
    if [[ -n "$project" ]]; then
        copy="$work/$name-project"
        mkdir "$copy"
        cp "$directory"*.* "$copy/"
        sed -i "s#\(\.\./\)*sdk/CDelta.Sdk/Sdk#$sdk#" "$copy/$(basename "$project")"
        (cd "$copy" && $CDC project "$(basename "$project")" --check) || return 1
        for lang in csharp zig; do
            if [[ -d "$directory$lang" ]]; then
                (cd "$copy" && $CDC project "$(basename "$project")" --lang "$lang" \
                    --out "$directory$lang" --check) || return 1
            fi
        done
        (cd "$copy" && $CDC build "$(basename "$project")" -o "$work/$name") || return 1
        (cd "$copy" && check "$directory" "$work/$name") || return 1
        return
    fi
    source="$(ls "$directory"*.csz)"
    if [[ -f "$directory/test" ]]; then
        (cd "$directory" && check "$directory" $CDC test "$source") || return 1
        return
    fi
    for mode in Debug ReleaseSafe; do
        $CDC build "$source" --mode "$mode" -o "$work/$name-$mode" || return 1
        check "$directory" "$work/$name-$mode" || return 1
    done
}

run_sample() {
    local log="$work/$(basename "$1").log"
    sample "$1" > "$log" 2>&1 || { cat "$log"; echo "FAIL $1"; return 1; }
}

export -f check sample run_sample
export work sdk CDC
jobs=4
printf '%s\0' "$samples"/guide-*/ | xargs -0 -P "$jobs" -I {} bash -c 'set -euo pipefail; run_sample "$1"' run_sample {}
