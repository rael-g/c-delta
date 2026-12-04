set -euo pipefail

work="$(mktemp -d)"
trap 'rm -rf "$work" obj bin' EXIT

report() {
    set +e
    $CDC run panic-handler-frames.csproj --mode "$1" > "$work/$1" 2>&1
    status=$?
    set -e
    test "$status" = 3
}

report Debug
grep -qx 'frames True' "$work/Debug"
grep -qE '^ #0 .*Program\.cs:[0-9]+ in Sample\.Program\.Inner$' "$work/Debug"

report ReleaseFast
grep -qx 'frames False' "$work/ReleaseFast"
grep -qx 'stack 00000000000000000000000000000000:' "$work/ReleaseFast"
