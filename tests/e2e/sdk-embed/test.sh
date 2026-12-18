set -euo pipefail

source ../sdk-common.sh

application
package data Library Sample.Data ''
echo 'abcd' > "$work/data/letters.txt"
echo 'using static CDelta.Intrinsics; namespace Sample; public static class Letters { public static int Count() => Embed("letters.txt").Length; }' > "$work/data/Letters.csz"

package reader Exe Sample.Reader '    <ProjectReference Include="../data/data.csproj" />'
echo 'static class Program { static int Main() => Sample.Letters.Count(); }' > "$work/reader/Program.csz"
cd "$work/reader"
set +e
dotnet run > "$work/read" 2>&1
status=$?
set -e
test "$status" = 5 || { cat "$work/read"; exit 1; }

cd "$work/data"
packs
unzip -l "$work/feed/Sample.Data.1.0.0.nupkg" > "$work/data.listing"
grep -qE "cdelta/+letters\.txt" "$work/data.listing"

package packaged Exe Sample.Packaged '    <PackageReference Include="Sample.Data" Version="1.0.0" />'
echo 'static class Program { static int Main() => Sample.Letters.Count(); }' > "$work/packaged/Program.csz"
cd "$work/packaged"
set +e
dotnet run > "$work/packaged.log" 2>&1
status=$?
set -e
test "$status" = 5 || { cat "$work/packaged.log"; exit 1; }
