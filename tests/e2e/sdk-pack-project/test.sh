set -euo pipefail

source ../sdk-common.sh

application

package lower Library Sample.Lower ''
echo 'namespace Sample; public static class Lower { public static int Eight() => 8; }' > "$work/lower/Lower.csz"
cd "$work/lower"
packs

package upper Library Sample.Upper '    <ProjectReference Include="../lower/lower.csproj" Linkage="Static" />'
echo 'namespace Sample; public static class Upper { public static int Nine() => Lower.Eight() + 1; }' > "$work/upper/Upper.csz"
cd "$work/upper"
packs

package above Exe Sample.Above ''
echo 'static class Program { static int Main() => Sample.Upper.Nine(); }' > "$work/above/Program.csz"
cd "$work/above"
$CDC add Sample.Upper@1.0.0 > "$work/add" 2>&1 || { cat "$work/add"; exit 1; }
grep -q '<PackageReference Include="Sample.Upper" Version="1.0.0" />' above.csproj
set +e
dotnet run > "$work/above.log" 2>&1
status=$?
set -e
test "$status" = 9 || { cat "$work/above.log"; exit 1; }
unzip -p "$work/feed/Sample.Upper.1.0.0.nupkg" cdelta/upper.csproj > "$work/upper.csproj"
grep -q '<PackageReference Include="Sample.Lower" Version="1.0.0" Linkage="Static" />' "$work/upper.csproj"

package mid Library Sample.Mid '    <ProjectReference Include="../lower/lower.csproj" Test="true" />'
echo 'namespace Sample; public static class Mid { public static int Seven() => 7; }' > "$work/mid/Mid.csz"
cd "$work/mid"
packs
unzip -p "$work/feed/Sample.Mid.1.0.0.nupkg" cdelta/mid.csproj > "$work/mid.csproj"
if grep -q 'Sample.Lower' "$work/mid.csproj"; then echo "mid.csproj names Sample.Lower" >&2; exit 1; fi
unzip -p "$work/feed/Sample.Mid.1.0.0.nupkg" Sample.Mid.nuspec > "$work/mid.nuspec"
if grep -q 'Sample.Lower' "$work/mid.nuspec"; then echo "mid.nuspec names Sample.Lower" >&2; exit 1; fi
