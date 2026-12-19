set -euo pipefail

source ../sdk-common.sh

application
package assets Library Sample.Assets '    <Content Include="data/message.txt" Pack="true" PackagePath="contentFiles/any/any/data/" PackageCopyToOutput="true" PackageFlatten="false" />'
mkdir "$work/assets/data"
echo 'packaged' > "$work/assets/data/message.txt"
echo 'namespace Sample; public static class Assets { public static int Count() => 1; }' > "$work/assets/Assets.csz"
cd "$work/assets"
packs

package consumer Exe Sample.Consumer '    <PackageReference Include="Sample.Assets" Version="1.0.0" />'
echo 'static class Program { static int Main() => 0; }' > "$work/consumer/Program.csz"
cd "$work/consumer"
dotnet build > "$work/build.log" 2>&1 || { cat "$work/build.log"; exit 1; }
copied="$(find "$work/consumer/bin" -path '*/x86_64-linux-gnu/data/message.txt')"
test -n "$copied" || { cat "$work/build.log"; exit 1; }
test "$(cat "$copied")" = packaged
