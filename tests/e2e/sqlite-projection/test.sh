set -euo pipefail

work="$(mktemp -d)"
trap 'rm -rf "$work" obj bin' EXIT

$CDC project sqlite-projection.csproj --check

$CDC build sqlite-projection.csproj -o "$work/sqlite"
set +e
"$work/sqlite"
status=$?
set -e
test "$status" = 42
