set -euo pipefail

work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
samples="$(cd ../../../samples && pwd)"

for directory in "$samples"/guide-*/; do
    name="$(basename "$directory")"
    source="$(ls "$directory"*.cs)"
    for mode in Debug ReleaseSafe; do
        $CDC build "$source" --mode "$mode" -o "$work/$name"
        "$work/$name" > "$work/output"
        diff "$directory/expected.txt" "$work/output"
    done
done
