set -euo pipefail

work="$(mktemp -d)"
trap 'rm -rf "$work" obj bin' EXIT
export WINEDEBUG=-all

for target in aarch64-linux-gnu x86_64-windows-gnu x86_64-linux-musl; do
    set +e
    $CDC test test-foreign.csproj --target "$target" > "$work/all" 2>&1
    status=$?
    set -e
    test "$status" = 1
    grep -x -e 'leak: 16 bytes' -e '[0-9]* passed, .*' "$work/all" > "$work/lines"
    diff - "$work/lines" <<'END'
leak: 16 bytes
leak: 16 bytes
leak: 16 bytes
leak: 16 bytes
2 passed, 3 failed
END
done

set +e
$CDC test test-foreign.csproj --target wasm32-wasi-musl --filter StartsClean > "$work/none" 2> /dev/null
status=$?
set -e
test "$status" = 1
diff - "$work/none" <<'END'
0 passed, 0 failed, 1 not run
END
