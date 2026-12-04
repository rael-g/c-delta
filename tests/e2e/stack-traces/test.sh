set -euo pipefail

work="$(mktemp -d)"
trap 'rm -rf "$work" obj bin' EXIT

report() {
    set +e
    $CDC run stack-traces.csproj --mode "$1" > "$work/$1" 2>&1
    set -e
    grep -q '^panic: boom$' "$work/$1"
}

report Debug
grep -qE '^stack [0-9a-f]{32}:$' "$work/Debug"
grep -qE '^  #0 \+0x[0-9a-f]+$' "$work/Debug"
grep -qE '^  #3 \+0x[0-9a-f]+$' "$work/Debug"

report ReleaseFast
! grep -q '^stack ' "$work/ReleaseFast"
