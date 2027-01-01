set -euo pipefail

work="$(mktemp -d)"
trap 'rm -rf "$work" obj bin parts/obj parts/bin program/obj program/bin mismatch/obj mismatch/bin' EXIT
cc="${CC:-clang}"

$CDC build plugin.csproj -o "$work/plugin"
$cc -Werror host.c -I. "$work/plugin/lib/libplugin.so" \
    -Wl,-rpath,"$work/plugin/lib" -o "$work/host"
"$work/host"
objdump -t "$work/plugin/lib/libplugin.so" | grep -q '\.plugin_exports.* pj_largest$'

for mode in Debug ReleaseFast; do
    $CDC run program/program.csproj --mode "$mode"
done

set +e
$CDC build mismatch/mismatch.csproj -o "$work/mismatch" > "$work/mismatch.log" 2>&1
status=$?
set -e
test "$status" = 1
grep -q 'pj_largest is declared .*; its projection is (ReadOnlySpan<int> items) -> Result<int, StatusError>' "$work/mismatch.log"
grep -q 'pj_name is declared .*; it has no projection: raw pointer' "$work/mismatch.log"
grep -q 'pj_each is declared .*; it has no projection: .*private' "$work/mismatch.log"
