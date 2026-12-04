set -euo pipefail

work="$(mktemp -d)"
trap 'rm -rf "$work" obj bin lib/obj lib/bin' EXIT

$CDC build caller.csproj -o "$work/program"
"$work/program" 2> "$work/output"
printf 'Program.cs line of the call\nwhere/Where.cs' | diff - "$work/output"
