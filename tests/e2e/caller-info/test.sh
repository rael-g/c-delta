set -euo pipefail

work="$(mktemp -d)"
trap 'rm -rf "$work" obj bin lib/obj lib/bin' EXIT

$CDC build caller.csproj -o "$work/program"
set +e
"$work/program" 2> "$work/panic"
set -e
printf 'Program.cs line of the call\nwhere/Where.cspanic: \nfailed for the caller\n  at Program.cs:9\n' > "$work/expected"
head -n 4 "$work/panic" | diff "$work/expected" -
