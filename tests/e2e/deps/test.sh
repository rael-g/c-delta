set -euo pipefail

sdk="$(cd ../../../sdk/CDelta.Sdk/Sdk && pwd)"
case_directory="$PWD"
work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
export XDG_CACHE_HOME="$work/cache"

mkdir "$work/tally-1.0"
cp -r tally/. "$work/tally-1.0/"
tar -czf "$work/tally.tar.gz" -C "$work" tally-1.0

mkdir "$work/app"
cp "$case_directory/Program.cs" "$work/app/"
cat > "$work/app/deps.csproj" <<XML
<Project>

  <Import Project="$sdk/Sdk.props" />

  <PropertyGroup>
    <CToolchain>clang</CToolchain>
  </PropertyGroup>

  <Import Project="$sdk/Sdk.targets" />

</Project>
XML

cd "$work/app"
$CDC add "file://$work/tally.tar.gz" --name tally
$CDC add --system zlib
sed -i 's|<SourceReference Include="tally" |<SourceReference Include="tally" Sources="src/*.c" IncludeDirs="include" |' deps.csproj
$CDC build deps.csproj -o "$work/program"
set +e
"$work/program"
status=$?
set -e
test "$status" = 42
