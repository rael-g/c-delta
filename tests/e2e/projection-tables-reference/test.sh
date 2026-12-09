set -euo pipefail

work="$(mktemp -d)"
trap 'rm -rf "$work" lib/obj lib/bin app/obj app/bin' EXIT

$CDC build app/app.csproj -o "$work/program"
"$work/program"
