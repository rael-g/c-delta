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
cp Program.cs "$work/missing/"
set +e
$CDC build "$work/missing/missing.csproj" -o "$work/none" > "$work/errors" 2>&1
status=$?
set -e
test "$status" = 1
grep -q 'error CD0001' "$work/errors"
