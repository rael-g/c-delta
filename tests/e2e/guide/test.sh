set -euo pipefail

work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
samples="$(cd ../../../samples && pwd)"
sdk="$(cd ../../../sdk/CDelta.Sdk/Sdk && pwd)"

check() {
    local directory="$1" expected=0
    [[ -f "$directory/exitcode" ]] && expected="$(cat "$directory/exitcode")"
    set +e
    "${@:2}" > "$work/output" 2>&1
    local status=$?
    set -e
    test "$status" = "$expected"
    if [[ -f "$directory/contains.txt" ]]; then
        while IFS= read -r line; do
            grep -qF -- "$line" "$work/output"
        done < "$directory/contains.txt"
    else
        diff "$directory/expected.txt" "$work/output"
    fi
}

for directory in "$samples"/guide-*/; do
    name="$(basename "$directory")"
    project="$(ls "$directory"*.csproj 2> /dev/null || true)"
    if [[ -n "$project" ]]; then
        copy="$work/$name-project"
        mkdir "$copy"
        cp "$directory"*.* "$copy/"
        sed -i "s#\(\.\./\)*sdk/CDelta.Sdk/Sdk#$sdk#" "$copy/$(basename "$project")"
        (cd "$copy" && $CDC project "$(basename "$project")" --check)
        (cd "$copy" && $CDC build "$(basename "$project")" -o "$work/$name")
        (cd "$copy" && check "$directory" "$work/$name")
        continue
    fi
    source="$(ls "$directory"*.csz)"
    if [[ -f "$directory/test" ]]; then
        (cd "$directory" && check "$directory" $CDC test "$source")
        continue
    fi
    for mode in Debug ReleaseSafe; do
        $CDC build "$source" --mode "$mode" -o "$work/$name"
        check "$directory" "$work/$name"
    done
done
