set -euo pipefail

work="$(mktemp -d)"
trap 'rm -rf "$work" obj bin' EXIT

$CDC build app.csproj -o "$work/program"
set +e
"$work/program"
status=$?
set -e
test "$status" = 4

cp app.csproj Program.csz "$work/"
sed -i "s#\.\./\.\./\.\./#$PWD/../../../#; s#<OutputType>Exe</OutputType>#<AllocationPanics>Deny</AllocationPanics>#" "$work/app.csproj"
set +e
$CDC build "$work/app.csproj" -o "$work/denied" > "$work/out" 2>&1
status=$?
set -e
test "$status" = 1
test "$(grep -c 'error CD2011' "$work/out")" = 2 || { cat "$work/out"; exit 1; }
grep -q 'Program.csz(7,.*CD2011' "$work/out" || { cat "$work/out"; exit 1; }

sed -i 's/int total = Grow(2);/Func<int, int> grow = Grow;\n        int total = grow(2);/; s/return Grow(total);/return total;/' "$work/Program.csz"
set +e
$CDC build "$work/app.csproj" -o "$work/denied" > "$work/delegate" 2>&1
status=$?
set -e
test "$status" = 1
grep -q 'Program.csz(7,.*CD2011' "$work/delegate" || { cat "$work/delegate"; exit 1; }

set +e
dotnet build "$work/app.csproj" > "$work/analyzed" 2>&1
status=$?
set -e
test "$status" != 0
grep -q 'CD2011' "$work/analyzed" || { cat "$work/analyzed"; exit 1; }
