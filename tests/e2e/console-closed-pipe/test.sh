set -euo pipefail

work="$(mktemp -d)"
trap 'rm -rf "$work" obj bin' EXIT

BrokenPipeStatus=141

$CDC build app.csproj -o "$work/program"

"$work/program" once > "$work/once"
test "$(cat "$work/once")" = "line 0"

set +e
"$work/program" 2> "$work/errors" | head -n 1 > "$work/first"
status="${PIPESTATUS[0]}"
set -e
test "$status" = "$BrokenPipeStatus"
test ! -s "$work/errors"
test "$(cat "$work/first")" = "line 0"
