set -euo pipefail

work="$(mktemp -d)"
trap 'rm -rf "$work" obj bin' EXIT

$CDC build option-type.csproj -o "$work/typed"
set +e
"$work/typed"
status=$?
set -e
test "$status" = 28

set +e
$CDC build option-type.csproj --option Level=Missing -o "$work/value" > "$work/value.log" 2>&1
status=$?
set -e
test "$status" = 1
grep -q CD4014 "$work/value.log"

cp option-type.csproj Program.csz "$work/"
sed -i "s#\.\./\.\./\.\./#$PWD/../../../#; s#System\.Int64#System.Int32#" "$work/option-type.csproj"
set +e
$CDC build "$work/option-type.csproj" -o "$work/declared" > "$work/declared.log" 2>&1
status=$?
set -e
test "$status" = 1
grep -q CD4014 "$work/declared.log"
