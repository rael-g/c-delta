set -euo pipefail

work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
export HOME_OVERRIDE=1

dotnet build project-items.csproj -o "$work/check" > "$work/check.log" 2>&1 || { cat "$work/check.log"; exit 1; }

$CDC build project-items.csproj -o "$work/items"
set +e
"$work/items"
status=$?
set -e
test "$status" = 22

$CDC build project-items.csproj --option Bonus=5 -o "$work/override"
set +e
"$work/override"
status=$?
set -e
test "$status" = 24

test -f "$work/../" 2> /dev/null || true

$CDC build project-items.csproj
test -x bin/Debug/x86_64-linux-gnu/project-items
rm -rf obj bin
