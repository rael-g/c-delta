set -euo pipefail

work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
rm -rf obj bin

$CDC build zlib.csproj -o "$work/zlib"
set +e
"$work/zlib"
status=$?
set -e
test "$status" = 42

test "$(ls obj/cdelta/imports-cache | wc -l)" = 1
before="$(stat -c %Y obj/cdelta/imports-cache/*/manifest)"
sleep 1
$CDC build zlib.csproj -o "$work/zlib-again"
set +e
"$work/zlib-again"
status=$?
set -e
test "$status" = 42
test "$(ls obj/cdelta/imports-cache | wc -l)" = 1
test "$(stat -c %Y obj/cdelta/imports-cache/*/manifest)" = "$before"

rm -rf obj bin
