set -euo pipefail

work="$(mktemp -d)"
trap 'status=$?; [[ $status == 0 ]] || cat "$work"/out-* 2>&1; rm -rf "$work" obj bin; exit $status' EXIT
export WINEDEBUG=-all

for mode in Debug ReleaseSafe; do
    $CDC build fault-frame-walk.csproj --mode "$mode" -o "$work/$mode/program.exe"
    for stray in above below backward; do
        out="$work/out-$mode-$stray"
        set +e
        STRAY_MODE="$stray" timeout 60 wine "$work/$mode/program.exe" 2>&1 | tr -d '\r' > "$out"
        status=${PIPESTATUS[0]}
        set -e
        test "$status" != 0
        test "$status" != 124
        grep -qE '^panic: access fault at 0x0$' "$out"
        test "$(grep -c '^panic: ' "$out")" = 1
        grep -qE '^stack [0-9a-f]{32}:$' "$out"
        grep -qE '^  #0 \+0x[0-9a-f]+$' "$out"
    done
done
