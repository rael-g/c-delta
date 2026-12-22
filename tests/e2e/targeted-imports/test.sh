set -euo pipefail

source ../sdk-common.sh
case_directory="$PWD"
export LC_ALL=C

target=aarch64-linux-gnu

application
mkdir "$work/app"
cp -r "$case_directory/aarch64" "$case_directory/Program.csz" "$work/app/"
cat > "$work/app/app.csproj" <<XML
<Project Sdk="CDelta.Sdk/$version">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
  </PropertyGroup>
  <ItemGroup>
    <CIncludeDir Include="aarch64" Condition="'\$(CDeltaTarget)' == '$target'" />
  </ItemGroup>
</Project>
XML
cd "$work/app"

dotnet build -p:CDeltaTarget=$target > "$work/build.log" 2>&1 || { cat "$work/build.log"; exit 1; }
test -f "bin/Debug/$target/app"

$CDC build app.csproj --target $target -o "$work/by-cdc/app" > "$work/cdc.log" 2>&1 || { cat "$work/cdc.log"; exit 1; }
test -f "$work/by-cdc/app"
