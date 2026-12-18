set -euo pipefail

work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT

for source in Program.csz Variable.csz; do
    set +e
    $CDC build "$source" -o "$work/program" > "$work/errors" 2>&1
    status=$?
    set -e
    test "$status" = 1
    grep -q "$source([0-9]*,[0-9]*): error CD2012: " "$work/errors" || { cat "$work/errors"; exit 1; }
done
