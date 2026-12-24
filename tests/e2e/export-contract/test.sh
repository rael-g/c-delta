set -euo pipefail

work="$(mktemp -d)"
trap 'rm -rf "$work" obj bin mismatch/obj mismatch/bin' EXIT
cc="${CC:-clang}"

$CDC build plugin.csproj -o "$work/plugin"
header="$work/plugin/include/plugin.h"
grep -q '^#include "contract.h"$' "$header"
test "$(grep -c 'struct plugin_point' "$header")" = 0

$cc -Werror host.c -I"$work/plugin/include" "$work/plugin/lib/libplugin.so" \
    -Wl,-rpath,"$work/plugin/lib" -o "$work/host"
"$work/host"

set +e
$CDC build mismatch/mismatch.csproj -o "$work/mismatch" > "$work/mismatch.log" 2>&1
status=$?
set -e
test "$status" = 1
grep -q 'Mismatch.csz(7,24): error CD6023: ' "$work/mismatch.log"
grep -q 'declared (\*const plugin_point, plugin_mode) -> c.int' "$work/mismatch.log"
grep -q 'exported (\*plugin_point, plugin_mode) -> i64' "$work/mismatch.log"
