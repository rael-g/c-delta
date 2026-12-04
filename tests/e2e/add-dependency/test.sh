set -euo pipefail

sdk="$(cd ../../../sdk/CDelta.Sdk/Sdk && pwd)"
vendor="$(cd ../vendored-library/vendor/shapes && pwd)"
work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
export XDG_CACHE_HOME="$work/cache"

mkdir -p "$work/app/native" "$work/app/headers" "$work/lib"
cat > "$work/app/app.csproj" <<XML
<Project>

  <Import Project="$sdk/Sdk.props" />

  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <CToolchain>clang</CToolchain>
  </PropertyGroup>

  <Import Project="$sdk/Sdk.targets" />

</Project>
XML
cp "$work/app/app.csproj" "$work/original.csproj"
sed 's/<OutputType>Exe</<OutputType>Library</' "$work/app/app.csproj" > "$work/lib/lib.csproj"
echo 'int one(void) { return 1; }' > "$work/app/native/one.c"
echo 'int one(void);' > "$work/app/headers/one.h"
mkdir "$work/shapes-1.0"
cp -r "$vendor/." "$work/shapes-1.0/"
tar -czf "$work/shapes-1.0.tar.gz" -C "$work" shapes-1.0
mkdir "$work/app/vendored"
cp -r "$vendor/." "$work/app/vendored/"

cd "$work/app"
$CDC add native/one.c
$CDC add 'native/*.s'
$CDC add headers
$CDC add ../lib
$CDC add vendored --name local
$CDC add "file://$work/shapes-1.0.tar.gz"
$CDC add --system zlib --linkage Dynamic

grep -q '<CSource Include="native/one.c" />' app.csproj
grep -q '<AsmSource Include="native/\*.s" />' app.csproj
grep -q '<CIncludeDir Include="headers" />' app.csproj
grep -q '<ProjectReference Include="../lib/lib.csproj" />' app.csproj
grep -q '<SourceReference Include="local" Path="vendored" />' app.csproj
grep -qE '<SourceReference Include="shapes-1.0" Url="file://[^"]*" Hash="sha256-[0-9a-f]{64}" />' app.csproj
grep -q '<NativeLibrary Include="zlib" PkgConfig="zlib" Linkage="Dynamic" />' app.csproj

set +e
$CDC add --system cdelta-no-such-package > "$work/errors" 2>&1
status=$?
set -e
test "$status" = 1
grep -q 'error CD0001' "$work/errors"

set +e
$CDC add --linkage Sideways headers > /dev/null 2>&1
status=$?
set -e
test "$status" = 2

for name in native/one.c 'native/*.s' headers ../lib/lib.csproj local shapes-1.0 zlib; do
    $CDC remove "$name"
done
diff "$work/original.csproj" app.csproj
