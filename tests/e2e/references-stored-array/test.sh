set -euo pipefail

work="$(mktemp -d)"
trap 'rm -rf "$work" */obj */bin' EXIT

$CDC build app/app.csproj -o "$work/program"
set +e
"$work/program"
status=$?
set -e
test "$status" = 11
