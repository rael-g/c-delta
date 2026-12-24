set -euo pipefail

work="$(mktemp -d)"
trap 'rm -rf "$work" obj bin' EXIT
export WINEDEBUG=-all

archive() {
    local target="$1" into="$work/$1"
    mkdir -p "$into"
    local source
    for source in dependency unused; do
        zig cc -target "$target" -c -fPIC -fno-sanitize=undefined "$source.c" -o "$into/$source.o"
    done
    zig ar rcs "$into/libdependency.a" "$into/dependency.o" "$into/unused.o"
}

archive x86_64-linux-gnu
$CDC build plugin.csproj --target x86_64-linux-gnu -p:DependencyDirectory="$work/x86_64-linux-gnu" -o "$work/linux"
visible="$(nm -D --defined-only "$work/linux/lib/libplugin.so.1.0.0" | awk '{print $3}' | LC_ALL=C sort | tr '\n' ' ')"
test "$visible" = "plugin_run "
cc host.c "$work/linux/lib/libplugin.so" -Wl,-rpath,"$work/linux/lib" -o "$work/host"
"$work/host"

if [[ -n "${CDELTA_FULL:-}" ]]; then
    archive x86_64-windows-gnu
    $CDC build plugin.csproj --target x86_64-windows-gnu -p:DependencyDirectory="$work/x86_64-windows-gnu" -o "$work/windows"
    exported="$(llvm-readobj --coff-exports "$work/windows/bin/plugin.dll" | awk '$1 == "Name:" { print $2 }' | tr '\n' ' ')"
    test "$exported" = "plugin_run "
fi
