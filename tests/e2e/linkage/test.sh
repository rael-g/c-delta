set -euo pipefail

work="$(mktemp -d)"
trap 'rm -rf "$work" */obj */bin' EXIT
export WINEDEBUG=-all

$CDC build app/app.csproj -o "$work/linux/program"
test -f "$work/linux/libshapes.so"
test -f "$work/linux/libbase.so"
set +e
(cd / && "$work/linux/program")
status=$?
set -e
test "$status" = 42

if [[ -n "${CDELTA_FULL:-}" ]]; then
    $CDC build app/app.csproj --target x86_64-windows-gnu -o "$work/windows/program.exe"
    test -f "$work/windows/shapes.dll"
    test -f "$work/windows/base.dll"
    set +e
    wine "$work/windows/program.exe" 2> /dev/null
    status=$?
    set -e
    test "$status" = 42
fi

$CDC build system/system.csproj -o "$work/system/program"
"$work/system/program"

mkdir "$work/mixed"
cp -r app shapes base "$work/mixed/"
sdk="$(cd ../../../sdk/CDelta.Sdk/Sdk && pwd)"
sed -i "s#\.\./\.\./\.\./\.\./sdk/CDelta.Sdk/Sdk#$sdk#" "$work"/mixed/*/*.csproj
sed -i 's#<ProjectReference Include="../shapes/shapes.csproj" Linkage="Dynamic" />#&<ProjectReference Include="../base/base.csproj" />#' "$work/mixed/app/app.csproj"
set +e
$CDC build "$work/mixed/app/app.csproj" -o "$work/mixed/program" > "$work/errors" 2>&1
status=$?
set -e
test "$status" = 1
grep -q 'error CD0001' "$work/errors"
