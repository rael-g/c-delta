set -euo pipefail

work="$(mktemp -d)"
trap 'rm -rf "$work" obj bin' EXIT

$CDC project projection-probe.csproj --check

$CDC build projection-probe.csproj -o "$work/program"
set +e
"$work/program"
status=$?
set -e
test "$status" = 42
