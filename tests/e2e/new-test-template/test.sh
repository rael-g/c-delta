set -euo pipefail

source ../sdk-common.sh

application
package lib Library Sample.Lib ''
echo 'namespace Sample; public static class Lib { public static int One() => 1; }' > "$work/lib/Lib.csz"

$CDC new test -o d --project ../lib
test -f d/d.csproj
test -f d/Tests.csz
grep -q '<ProjectReference Include="../../lib/lib.csproj" />' d/d.csproj

$CDC test d/d.csproj > "$work/tests" 2> "$work/errors" || { cat "$work/errors" "$work/tests"; exit 1; }
test "$(grep -c '^ok ' "$work/tests")" = 1
grep -q '^1 passed, 0 failed$' "$work/tests"

if $CDC new test -o d > "$work/again" 2>&1; then
    exit 1
fi
grep -q CD0001 "$work/again"
