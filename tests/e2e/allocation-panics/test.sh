set -euo pipefail

work="$(mktemp -d)"
trap 'rm -rf "$work" obj bin' EXIT

$CDC build app.csproj -o "$work/program"
set +e
"$work/program"
status=$?
set -e
test "$status" = 4

cp app.csproj Program.cs "$work/"
sed -i "s#\.\./\.\./\.\./#$PWD/../../../#; s#<OutputType>Exe</OutputType>#<AllocationPanics>Deny</AllocationPanics>#" "$work/app.csproj"
set +e
$CDC build "$work/app.csproj" -o "$work/denied" > "$work/out" 2>&1
status=$?
set -e
test "$status" = 1
test "$(grep -c 'error CD2011' "$work/out")" = 2 || { cat "$work/out"; exit 1; }
grep -q 'Program.cs(7,.*CD2011' "$work/out" || { cat "$work/out"; exit 1; }
