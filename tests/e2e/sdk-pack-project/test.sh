set -euo pipefail

source ../sdk-common.sh

application

package lower Library Sample.Lower ''
echo 'namespace Sample; public static class Lower { public static int Eight() => 8; }' > "$work/lower/Lower.cs"
cd "$work/lower"
packs

package upper Library Sample.Upper '    <ProjectReference Include="../lower/lower.csproj" Linkage="Static" />'
echo 'namespace Sample; public static class Upper { public static int Nine() => Lower.Eight() + 1; }' > "$work/upper/Upper.cs"
cd "$work/upper"
packs

package above Exe Sample.Above '    <PackageReference Include="Sample.Upper" Version="1.0.0" />'
echo 'static class Program { static int Main() => Sample.Upper.Nine(); }' > "$work/above/Program.cs"
cd "$work/above"
set +e
dotnet run > "$work/above.log" 2>&1
status=$?
set -e
test "$status" = 9 || { cat "$work/above.log"; exit 1; }
unzip -p "$work/feed/Sample.Upper.1.0.0.nupkg" cdelta/upper.csproj > "$work/upper.csproj"
grep -q '<PackageReference Include="Sample.Lower" Version="1.0.0" Linkage="Static" />' "$work/upper.csproj"
