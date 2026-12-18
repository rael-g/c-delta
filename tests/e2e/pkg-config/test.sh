set -euo pipefail

work="$(mktemp -d)"
trap 'rm -rf "$work" obj bin' EXIT

$CDC build pkg-config.csproj -o "$work/zlib"
set +e
"$work/zlib"
status=$?
set -e
test "$status" = 42

mkdir "$work/missing"
sed -e 's/PkgConfig="zlib"/PkgConfig="cdelta-no-such-package"/' -e "s|\.\./\.\./\.\./sdk|$(pwd)/../../../sdk|" pkg-config.csproj > "$work/missing/missing.csproj"
cp Program.csz "$work/missing/"
set +e
$CDC build "$work/missing/missing.csproj" -o "$work/none" > "$work/errors" 2>&1
status=$?
set -e
test "$status" = 1
grep -q 'error CD0001' "$work/errors"

mkdir -p "$work/system/vendor/zlib"
echo '#error the sources of a System reference are not built' > "$work/system/vendor/zlib/broken.c"
sed -e 's|<NativeLibrary Include="zlib" PkgConfig="zlib" />|<SourceReference Include="zlib" Path="vendor/zlib" Sources="*.c" Linkage="System" PkgConfig="zlib" />|' \
    -e "s|\.\./\.\./\.\./sdk|$(pwd)/../../../sdk|" pkg-config.csproj > "$work/system/system.csproj"
cp Program.csz "$work/system/"
$CDC build "$work/system/system.csproj" -o "$work/system/program"
set +e
"$work/system/program"
status=$?
set -e
test "$status" = 42

sed -i 's| PkgConfig="zlib" />| />|' "$work/system/system.csproj"
set +e
$CDC build "$work/system/system.csproj" -o "$work/system/none" > "$work/errors" 2>&1
status=$?
set -e
test "$status" = 1
grep -q 'error CD0001' "$work/errors"
