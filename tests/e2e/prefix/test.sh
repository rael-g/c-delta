set -euo pipefail

trap 'rm -rf */obj */bin out' EXIT
prefix="$PWD/out"
rm -rf "$prefix"

$CDC build dep/dep.csproj
$CDC build plugin/plugin.csproj
$CDC build engine/engine.csproj

test -f "$prefix/bin/engine"
test -f "$prefix/lib/libplugin.so.1.0.0"
test -f "$prefix/include/plugin.h"
test -f "$prefix/lib/pkgconfig/plugin.pc"
test "$(cat "$prefix/share/engine/data.txt")" = engine-data
test "$(find "$prefix" -name 'libdep.so*' | wc -l)" = 1
test -f "$prefix/lib/libdep.so"
test ! -e "$prefix/bin/libdep.so"
test ! -d engine/bin

runpath() { readelf -d "$1" | sed -n 's/.*\(RUNPATH\|RPATH\).*\[\(.*\)\]/\2/p'; }
test "$(runpath "$prefix/bin/engine")" = '$ORIGIN/../lib'
test "$(runpath "$prefix/lib/libplugin.so.1.0.0")" = '$ORIGIN'

set +e
(cd / && "$prefix/bin/engine")
status=$?
set -e
test "$status" = 42

$CDC build plugin/plugin.csproj
$CDC build engine/engine.csproj
test "$(find "$prefix" -name 'libdep.so*' | wc -l)" = 1

set +e
$CDC build rival/rival.csproj > rival.log 2>&1
status=$?
set -e
test "$status" = 1
grep -q 'error CD0001' rival.log || { cat rival.log; exit 1; }
rm -f rival.log

if [[ -n "${CDELTA_FULL:-}" ]]; then
    rm -rf "$prefix"
    $CDC build plugin/plugin.csproj --target x86_64-windows-gnu
    test -f "$prefix/bin/plugin.dll"
    test -f "$prefix/lib/libplugin.dll.a"
    test -f "$prefix/bin/dep.dll"
    test "$(find "$prefix" -name 'dep.dll' | wc -l)" = 1
fi
