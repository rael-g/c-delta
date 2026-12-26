set -euo pipefail

work="$(mktemp -d)"
trap 'status=$?; [[ $status == 0 ]] || cat "$work"/* 2>&1; rm -rf "$work" obj bin; exit $status' EXIT

fault() {
    set +e
    $CDC run debug-pages.csproj --mode "$1" -- "$2" > "$work/$1-$2" 2>&1
    status=$?
    set -e
    test "$status" != 0
}

for mode in Debug ReleaseSafe; do
    fault "$mode" after-free
    out="$work/$mode-after-free"
    grep -qx 'allocated at:' "$out"
    grep -qx 'freed at:' "$out"
    grep -qx 'panic: use after free' "$out"
    grep -qE '^ #[0-9]+ .*Program\.csz:17 in Sample\.Program\.Main$' "$out"

    fault "$mode" past-end
    out="$work/$mode-past-end"
    grep -qx 'allocated at:' "$out"
    if grep -qx 'freed at:' "$out"; then echo "an access past the end reported a free" >&2; exit 1; fi
    grep -qx 'panic: access past the end of a block' "$out"
    grep -qE '^ #[0-9]+ .*Program\.csz:21 in Sample\.Program\.Main$' "$out"
done
