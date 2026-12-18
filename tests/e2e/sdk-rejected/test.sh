set -euo pipefail

source ../sdk-common.sh

application
dotnet new classlib -f net10.0 -o "$work/foreign" -n Sample.Foreign > /dev/null
cd "$work/foreign"
dotnet pack -o "$work/feed" > "$work/foreign.log" 2>&1 || { cat "$work/foreign.log"; exit 1; }

package mixed Exe Sample.Mixed '    <PackageReference Include="Sample.Foreign" Version="1.0.0" />'
echo 'static class Program { static int Main() => 0; }' > "$work/mixed/Program.csz"
cd "$work/mixed"
set +e
dotnet build > "$work/mixed.log" 2>&1
status=$?
set -e
test "$status" != 0 || { cat "$work/mixed.log"; exit 1; }
grep -q 'error CD0001' "$work/mixed.log" || { cat "$work/mixed.log"; exit 1; }

echo 'int seven(void) { return 7; }' > "$work/seven.c"

package outside Library Sample.Outside '    <CSource Include="../seven.c" />'
cd "$work/outside"
set +e
dotnet pack -o "$work/feed" > "$work/pack" 2>&1
status=$?
set -e
test "$status" != 0
grep -q 'error CD0001' "$work/pack" || { cat "$work/pack"; exit 1; }
