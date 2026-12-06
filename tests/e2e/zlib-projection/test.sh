set -euo pipefail

work="$(mktemp -d)"
trap 'rm -rf "$work" obj bin' EXIT

$CDC project zlib-projection.csproj --check

$CDC build zlib-projection.csproj -o "$work/zlib"
set +e
"$work/zlib"
status=$?
set -e
test "$status" = 42
