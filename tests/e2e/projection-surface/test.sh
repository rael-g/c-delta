set -euo pipefail

work="$(mktemp -d)"
trap 'rm -rf "$work" obj bin Zlib.surface' EXIT

$CDC project projection-surface.csproj --surface
test -s Zlib.surface
grep -q 'CompressBound' Zlib.surface
test -s obj/cdelta/imports/Zlib.csz

$CDC project projection-surface.csproj --check

echo 'skip not_a_function: variadic' >> Zlib.surface
set +e
$CDC project projection-surface.csproj --check > "$work/out" 2> "$work/errors"
status=$?
set -e
test "$status" = 1
grep -q '^- skip not_a_function: variadic$' "$work/errors"

rm Zlib.surface
set +e
$CDC project projection-surface.csproj --check 2> "$work/errors"
status=$?
set -e
test "$status" = 1
grep -q '^+ ' "$work/errors"

grep -q '^    internal static unsafe class Api$' obj/cdelta/imports/Zlib.csz
if grep -q '^    public ' obj/cdelta/imports/Zlib.csz; then echo "the imports of Zlib have a public member" >&2; exit 1; fi

variant() {
    mkdir "$work/$1"
    sed -e "s|\.\./\.\./\.\./sdk|$(pwd)/../../../sdk|" -e "$2" projection-surface.csproj > "$work/$1/$1.csproj"
    cp Program.csz Zlib.projection "$work/$1/"
}

variant orphan 's|<CProjection Include="Zlib.projection" />|&<CProjection Include="Other.projection" />|'
echo 'prefix Z_' > "$work/orphan/Other.projection"
set +e
$CDC project "$work/orphan/orphan.csproj" --check 2> "$work/errors"
status=$?
set -e
test "$status" = 1
grep -q 'Other.projection.*CD6018' "$work/errors"

variant twice 's|x|x|'
echo '[Import("zlib.h", Only = ["crc32"], Project = "Zlib")] static unsafe partial class Again { }' >> "$work/twice/Program.csz"
set +e
$CDC project "$work/twice/twice.csproj" --check 2> "$work/errors"
status=$?
set -e
test "$status" = 1
grep -q 'CD6018' "$work/errors"

$CDC build projection-surface.csproj -o "$work/program"
set +e
"$work/program"
status=$?
set -e
test "$status" = 0

set +e
$CDC project projection-surface.csproj 2> /dev/null
status=$?
set -e
test "$status" = 2
