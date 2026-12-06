set -euo pipefail

work="$(mktemp -d)"
trap 'rm -rf "$work" obj bin Zlib.surface' EXIT

$CDC project projection-surface.csproj --surface
test -s Zlib.surface
grep -q 'CompressBound' Zlib.surface
test -s obj/cdelta/imports/Zlib.cs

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
