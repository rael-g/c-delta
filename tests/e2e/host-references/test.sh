set -euo pipefail

work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
export MSBUILDDISABLENODEREUSE=1
export LC_ALL=C
sdk="$(cd ../../../sdk/CDelta.Sdk/Sdk && pwd)"

host_machine="3e 00"
other=aarch64-linux-gnu
other_machine="b7 00"
if [[ "$(uname -m)" == aarch64 ]]; then
    host_machine="b7 00"
    other=x86_64-linux-gnu
    other_machine="3e 00"
fi
host="$(uname -m)-linux-gnu"

machine_of() { od -An -tx1 -j18 -N2 "$1" | sed 's/^ *//'; }

mkdir -p "$work/lib" "$work/tool" "$work/app" "$work/shared"
cp "$PWD/Lib.csz" "$PWD/lib.c" "$work/lib/"
cp "$PWD/Tool.csz" "$work/tool/Program.csz"
cp "$PWD/App.csz" "$work/app/Program.csz"
cp "$PWD/Shared.csz" "$work/shared/"

project() {
    local name="$1" type="$2" items="$3" targets="${4:-}" properties="${5:-}"
    cat > "$work/$name/$name.csproj" <<XML
<Project>
  <Import Project="$sdk/Sdk.props" />
  <PropertyGroup>
    <OutputType>$type</OutputType>
$properties
  </PropertyGroup>
  <ItemGroup>
$items
  </ItemGroup>
$targets
  <Import Project="$sdk/Sdk.targets" />
</Project>
XML
}

project lib Library '<CSource Include="lib.c" />'
project shared Library ""
project tool Exe '<ProjectReference Include="../lib/lib.csproj" />' "" "<CDeltaTarget>$other</CDeltaTarget><OptimizeMode>Debug</OptimizeMode>"
project app Exe '<ProjectReference Include="../lib/lib.csproj" />
    <ProjectReference Include="../shared/shared.csproj" Host="true" />
    <ProjectReference Include="../tool/tool.csproj" Host="true" />' '
  <Target Name="Generate" BeforeTargets="CDeltaSources">
    <Exec Command="@(HostTool->'"'"'%(Path)'"'"') 2 &gt; &quot;$(MSBuildProjectDirectory)/Generated.csz&quot;" Condition="'"'"'@(HostTool)'"'"' != '"'"''"'"'" />
    <WriteLinesToFile File="$(MSBuildProjectDirectory)/host-tools.txt" Lines="@(HostTool->'"'"'%(Identity)'"'"')" Overwrite="true" />
  </Target>'

cd "$work/app"
dotnet build app.csproj > "$work/build.log" 2>&1 || { cat "$work/build.log"; exit 1; }
tool="$work/tool/bin/Release/$host/tool"
test -x "$tool"
test ! -e "$work/tool/bin/Debug"
test "$(machine_of "$tool")" = "$host_machine"
grep -c GENERATOR-ONLY-MARKER "$tool" > /dev/null
test "$(cat host-tools.txt)" = tool
test -f "$work/shared/bin/Release/$host/lib/libshared.a"
test "$(machine_of "$work/tool/obj/cdelta/objects/lib/lib.c.o")" = "$host_machine"

program="$work/app/bin/Debug/$host/app"
set +e
"$program"
status=$?
set -e
test "$status" = 7
if grep -q GENERATOR-ONLY-MARKER "$program"; then exit 1; fi
test "$(machine_of "$work/app/obj/cdelta/objects/lib/lib.c.o")" = "$host_machine"

rm -f Generated.csz host-tools.txt
dotnet build app.csproj -p:CDeltaTarget=$other > "$work/cross.log" 2>&1 || { cat "$work/cross.log"; exit 1; }
cross="$work/app/bin/Debug/$other/app"
test "$(machine_of "$cross")" = "$other_machine"
test "$(machine_of "$work/app/obj/cdelta/objects/lib/lib.c.o")" = "$other_machine"
test "$(machine_of "$work/tool/obj/cdelta/objects/lib/lib.c.o")" = "$host_machine"
test "$(machine_of "$tool")" = "$host_machine"
if grep -q GENERATOR-ONLY-MARKER "$cross"; then exit 1; fi
test "$(cat host-tools.txt)" = tool

$CDC deps app.csproj > "$work/graph"
grep -q "^tool.*host" "$work/graph"
grep -q "^shared.*host" "$work/graph"
grep -P "^lib\t" "$work/graph" | grep -q project
grep -P "^lib\t" "$work/graph" | grep -q host

forget() { rm -rf "$work"/*/bin "$work"/*/obj "$work/app/Generated.csz" "$work/app/host-tools.txt"; }
forget
$CDC build app.csproj -o "$work/alone/app" > "$work/alone.log" 2>&1 || { cat "$work/alone.log"; exit 1; }
set +e
"$work/alone/app"
status=$?
set -e
test "$status" = 7
test "$(cat host-tools.txt)" = tool
forget
$CDC build app.csproj --target $other -o "$work/alone-other/app" > "$work/alone-other.log" 2>&1 || { cat "$work/alone-other.log"; exit 1; }
test "$(machine_of "$work/alone-other/app")" = "$other_machine"
test "$(cat host-tools.txt)" = tool

recorded='
  <Target Name="Record" BeforeTargets="CDeltaSources" Condition="'"'"'$(MSBuildRestoreSessionId)'"'"' == '"'"''"'"'">
    <WriteLinesToFile File="'"$work"'/prepared.log" Lines="$(MSBuildProjectName) $(CDeltaTarget) $(OptimizeMode)" />
  </Target>'
mkdir "$work/consumer" "$work/core"
project core Library "" "$recorded"
project consumer Exe '<ProjectReference Include="../core/core.csproj" />' "$recorded"
echo 'namespace Core; public static class Value { public static int Get() => 0; }' > "$work/core/Value.csz"
echo 'static class Program { static int Main() => Core.Value.Get(); }' > "$work/consumer/Program.csz"
cd "$work"
$CDC build consumer/consumer.csproj core/core.csproj --target $other --mode ReleaseSafe > "$work/set.log" 2>&1 || { cat "$work/set.log"; exit 1; }
printf 'core %s ReleaseSafe\nconsumer %s ReleaseSafe\n' "$other" "$other" | diff - "$work/prepared.log"

rm "$work/prepared.log"
dotnet build consumer/consumer.csproj > "$work/consumer.log" 2>&1 || { cat "$work/consumer.log"; exit 1; }
test "$(grep -c '^consumer ' "$work/prepared.log")" = 1

mkdir -p "$work/late/sources"
project late Exe '<ProjectReference Include="../tool/tool.csproj" Host="true" />
    <SourceReference Include="late" Path="sources" Recipe="obj/late.props" />'
$CDC host "$work/late/late.csproj" > "$work/late.log" 2>&1 || { cat "$work/late.log"; exit 1; }
grep -q '<HostTool Include="tool"' "$work/late/obj/cdelta/host-tools.proj"
