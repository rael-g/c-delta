set -euo pipefail

work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
sdk="$(cd ../../../sdk/CDelta.Sdk/Sdk && pwd)"
original="$(cd ../../../samples/count-lines && pwd)"
sample="$work/sample"
mkdir "$sample"
cp "$original"/*.csz "$original"/*.csproj "$original"/three-lines.txt "$sample/"
sed -i "s#\(\.\./\)*sdk/CDelta.Sdk/Sdk#$sdk#" "$sample/count-lines.csproj"
export WINEDEBUG=-all
sysroot="${CDELTA_SYSROOT_AARCH64_LINUX_GNU:-/usr/aarch64-linux-gnu}"

check() {
    local program="$1"
    shift
    local runner=("$@")
    test "$("${runner[@]}" "$program" "$sample/three-lines.txt" | tr -d '\r')" = "3"
    set +e
    "${runner[@]}" "$program" "$work/missing.txt" > "$work/out" 2> "$work/err"
    local status=$?
    "${runner[@]}" "$program" > /dev/null 2>&1
    local usage=$?
    set -e
    test "$status" = 1
    tr -d '\r' < "$work/err" | head -n 1 | grep -qx "error: CannotOpen"
    grep -q "error return trace:" "$work/err"
    test "$usage" = 2
}

$CDC build "$sample/count-lines.csz" -o "$work/host"
check "$work/host"

(cd "$sample" && dotnet build count-lines.csproj -o "$work/checked" > "$work/build.log" 2>&1) || { cat "$work/build.log"; exit 1; }
$CDC build "$sample/count-lines.csproj" -o "$work/project"
check "$work/project"

if [[ -n "${CDELTA_FULL:-}" ]]; then
    if command -v qemu-aarch64 > /dev/null; then
        $CDC build "$sample/count-lines.csz" --target aarch64-linux-gnu -o "$work/arm"
        check "$work/arm" qemu-aarch64 -L "$sysroot"
    fi

    if command -v wine > /dev/null; then
        $CDC build "$sample/count-lines.csz" --target x86_64-windows-gnu -o "$work/windows.exe"
        check "$work/windows.exe" wine
    fi
fi

readelf -d "$work/host" | grep NEEDED | grep -qv 'libc.so\|ld-linux\|libpthread' && exit 1
true
