set -euo pipefail

work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT

$CDC build cmacro.csproj -o "$work/cmacro"
set +e
"$work/cmacro"
status=$?
set -e
test "$status" = 57

rm -rf obj bin
