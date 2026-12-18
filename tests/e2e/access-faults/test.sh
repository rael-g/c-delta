set -euo pipefail

work="$(mktemp -d)"
trap 'status=$?; [[ $status == 0 ]] || cat "$work"/* 2>&1; rm -rf "$work" obj bin; exit $status' EXIT

overflow() {
    set +e
    $CDC run access-faults.csproj --mode "$1" > "$work/$1" 2>&1
    status=$?
    set -e
    test "$status" != 0
}

for mode in Debug ReleaseSafe; do
    overflow "$mode"
    grep -qE '^panic: access fault at 0x[0-9a-f]+$' "$work/$mode"
    grep -qE '^ #0 .*Program\.csz:[0-9]+ in Sample\.Program\.Recurse$' "$work/$mode"
done
