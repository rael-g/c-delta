set -euo pipefail

work="$(mktemp -d)"
trap 'rm -rf "$work" obj bin' EXIT

$CDC build vendored-library.csproj -o "$work/shapes"
set +e
"$work/shapes"
status=$?
set -e
test "$status" = 48
