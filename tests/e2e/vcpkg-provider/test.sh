set -euo pipefail

source ../sdk-common.sh
racers=6
registry_files=3000
case_directory="$PWD"
export LC_ALL=C

host="$(uname -m)-linux-gnu"
host_machine="3e 00"
other=aarch64-linux-gnu
other_machine="b7 00"
other_architecture=arm64
if [[ "$(uname -m)" == aarch64 ]]; then
    other=x86_64-linux-gnu
    other_machine="3e 00"
    other_architecture=x64
    host_machine="b7 00"
fi
machine_of() { od -An -tx1 -j18 -N2 "$1" | sed 's/^ *//'; }

cmake_real="$(readlink -f "$(command -v cmake)")"
prefix="$(dirname "$(dirname "$cmake_real")")"
mkdir -p "$work/stage/cmake-local/bin" "$work/stage/cmake-local/share"
cp "$cmake_real" "$work/stage/cmake-local/bin/cmake"
cp -r "$prefix"/share/cmake-* "$work/stage/cmake-local/share/"
tar -czf "$work/cmake-local.tar.gz" -C "$work/stage" cmake-local
cmake_hash="$(sha256sum "$work/cmake-local.tar.gz" | cut -d' ' -f1)"

vcpkg_real="$(readlink -f "$(command -v vcpkg)")"
vcpkg_root="$(dirname "$vcpkg_real")"
cp "$vcpkg_real" "$work/vcpkg-local"
vcpkg_hash="$(sha256sum "$work/vcpkg-local" | cut -d' ' -f1)"

mkdir -p "$work/stage/ninja-local"
cp "$(readlink -f "$(command -v ninja)")" "$work/stage/ninja-local/ninja"
tar -czf "$work/ninja-local.tar.gz" -C "$work/stage/ninja-local" ninja
ninja_hash="$(sha256sum "$work/ninja-local.tar.gz" | cut -d' ' -f1)"

unzip -Z1 "$packages/CDelta.Vcpkg.0.0.0.nupkg" | grep -E '^build/' | sort > "$work/package-files"
printf 'build/CDelta.Vcpkg.props\nbuild/CDelta.Vcpkg.targets\n' | diff - "$work/package-files"
unzip -p "$packages/CDelta.Vcpkg.0.0.0.nupkg" CDelta.Vcpkg.nuspec | grep -q 'dependency id="CDelta.CMake"'

mkdir "$work/ports" "$work/archive"
cp -r "$case_directory/source/demo-1.0" "$work/archive/"
tar -czf "$work/demo-1.0.tar.gz" -C "$work/archive" demo-1.0
cp -r "$case_directory/ports/demo" "$work/ports/"
sed -i "s|@ARCHIVE@|$work/demo-1.0.tar.gz|" "$work/ports/demo/portfile.cmake"

application
mkdir "$work/app"
cp "$case_directory/Program.csz" "$work/app/"

project() {
    local packages_xml="$1" libraries="$2" hash="${3:-$vcpkg_hash}"
    cat > "$work/app/app.csproj" <<XML
<Project Sdk="CDelta.Sdk/$version">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <CDeltaCMakeUrl>file://$work/cmake-local.tar.gz</CDeltaCMakeUrl>
    <CDeltaCMakeSha256>$cmake_hash</CDeltaCMakeSha256>
    <CDeltaNinjaUrl>file://$work/ninja-local.tar.gz</CDeltaNinjaUrl>
    <CDeltaNinjaSha256>$ninja_hash</CDeltaNinjaSha256>
    <CDeltaVcpkgUrl>file://$work/vcpkg-local</CDeltaVcpkgUrl>
    <CDeltaVcpkgSha256>$hash</CDeltaVcpkgSha256>
    <CDeltaVcpkgRoot>$vcpkg_root</CDeltaVcpkgRoot>
    <CDeltaVcpkgOverlayPorts>$work/ports</CDeltaVcpkgOverlayPorts>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="CDelta.Vcpkg" Version="0.0.0" />
    $packages_xml
    $libraries
  </ItemGroup>
</Project>
XML
}

status_of() {
    set +e
    "$@"
    status=$?
    set -e
}

build() {
    dotnet build > "$work/$1.log" 2>&1 || { cat "$work/$1.log"; exit 1; }
}

cd "$work/app"
static_library='<NativeLibrary Include="demo" PkgConfig="demo" Linkage="Static" />'
project '<VcpkgPackage Include="demo" Features="extra" />' "$static_library"
build first
grep -q "vcpkg packages are installed for $host" "$work/first.log" || { cat "$work/first.log"; exit 1; }
program="$work/app/bin/Debug/$host/app"
status_of "$program"
test "$status" = 40

installed="obj/cdelta/vcpkg/$host/installed/cdelta-$(echo "$host" | tr _ -)"
test -f "$installed/lib/libdemo.a"
test -f "$installed/include/demo.h"
test -f "$installed/lib/pkgconfig/demo.pc"
test -f "$installed/debug/lib/libdemo.a"
grep -q 'NativeLibraryDir Include="[^"]*/debug/lib"' "obj/cdelta/vcpkg/$host/items.props"
test -z "$(grep 'VCPKG_BUILD_TYPE' "obj/cdelta/vcpkg/$host/triplets/cdelta-$(echo "$host" | tr _ -).cmake" || true)"
test -f "obj/cdelta/vcpkg/$host/triplets/cdelta-$(echo "$host" | tr _ -).cmake"
test -f "obj/cdelta/vcpkg/$host/triplets/cdelta-host-$(echo "$host" | tr _ -).cmake"
grep -q 'VCPKG_LIBRARY_LINKAGE static' "obj/cdelta/vcpkg/$host/triplets/cdelta-$(echo "$host" | tr _ -).cmake"
test "$(machine_of "$program")" = "$host_machine"

cmake_tool="$cache/cdelta/tools/cmake-${cmake_hash:0:16}/bin/cmake"
grep -h '^CMAKE_COMMAND:INTERNAL=' obj/cdelta/vcpkg/$host/buildtrees/demo/*-rel/CMakeCache.txt | grep -qx "CMAKE_COMMAND:INTERNAL=$cmake_tool"

ninja_tool="$cache/cdelta/tools/ninja-${ninja_hash:0:16}/ninja"
grep -h '^CMAKE_MAKE_PROGRAM:' obj/cdelta/vcpkg/$host/buildtrees/demo/*-rel/CMakeCache.txt | grep -qx "CMAKE_MAKE_PROGRAM:[A-Z]*=$ninja_tool"

test -f "$cache/cdelta/tools/vcpkg-${vcpkg_hash:0:16}/.installed"
grep -q 'Building demo\[core,extra\]' "obj/cdelta/vcpkg/$host/vcpkg.log"

build second
status_of "$program"
test "$status" = 40

dotnet build -p:OptimizeMode=ReleaseFast > "$work/release.log" 2>&1 || { cat "$work/release.log"; exit 1; }
test ! -e "$installed/debug"
grep -qx 'set(VCPKG_BUILD_TYPE release)' "obj/cdelta/vcpkg/$host/triplets/cdelta-$(echo "$host" | tr _ -).cmake"
test -z "$(grep '/debug/' "obj/cdelta/vcpkg/$host/items.props" || true)"
status_of "$work/app/bin/Release/$host/app"
test "$status" = 40
build debug_again

rm -rf "$work/by-cdc"
$CDC build app.csproj -o "$work/by-cdc/app" > "$work/cdc.log" 2>&1 || { cat "$work/cdc.log"; exit 1; }
status_of "$work/by-cdc/app"
test "$status" = 40

project '<VcpkgPackage Include="demo" />' "$static_library"
build plain
status_of "$program"
test "$status" = 30

project '<VcpkgPackage Include="demo" Features="extra" />' "$static_library"
build again
status_of "$program"
test "$status" = 40

if [[ -n "${CDELTA_FULL:-}" ]]; then
    build_other() {
        dotnet build -p:CDeltaTarget=$other > "$work/other.log" 2>&1 || { cat "$work/other.log"; exit 1; }
    }
    build_other
    other_installed="obj/cdelta/vcpkg/$other/installed/cdelta-$(echo "$other" | tr _ -)"
    test "$(machine_of "bin/Debug/$other/app")" = "$other_machine"
    mkdir "$work/members"
    (cd "$work/members" && ar x "$work/app/$other_installed/lib/libdemo.a" && test "$(machine_of demo.c.o)" = "$other_machine")
    other_triplet="obj/cdelta/vcpkg/$other/triplets/cdelta-$(echo "$other" | tr _ -).cmake"
    grep -qx "set(VCPKG_TARGET_ARCHITECTURE $other_architecture)" "$other_triplet"
    grep -qx 'set(VCPKG_CMAKE_SYSTEM_NAME Linux)' "$other_triplet"
    test -f "obj/cdelta/vcpkg/$other/triplets/cdelta-host-$(echo "$host" | tr _ -).cmake"

    $CDC build app.csproj --target "$other" -o "$work/by-cdc-other/app" > "$work/cdc-other.log" 2>&1 || { cat "$work/cdc-other.log"; exit 1; }
    test "$(machine_of "$work/by-cdc-other/app")" = "$other_machine"

    mkdir "$work/cross"
    cp Program.csz app.csproj "$work/cross/"
    cd "$work/cross"
    dotnet build -p:CDeltaTarget=$other > "$work/cross.log" 2>&1 || { cat "$work/cross.log"; exit 1; }
    test "$(machine_of "bin/Debug/$other/app")" = "$other_machine"
    test ! -e "obj/cdelta/vcpkg/$host"
    cd "$work/app"
fi

rm -rf "obj/cdelta/vcpkg"
build cached
grep -Eq 'Restored [1-9][0-9]* package\(s\) from' "obj/cdelta/vcpkg/$host/vcpkg.log" || { cat "obj/cdelta/vcpkg/$host/vcpkg.log"; exit 1; }
test -z "$(grep 'Building demo' "obj/cdelta/vcpkg/$host/vcpkg.log" || true)"
status_of "$program"
test "$status" = 40

dynamic_library='<NativeLibrary Include="demo" Linkage="Dynamic" />'
project '<VcpkgPackage Include="demo" Features="extra" Linkage="Dynamic" />' "$dynamic_library"
build dynamic
test -f "$installed/lib/libdemo.so"
test ! -e "$installed/lib/libdemo.a"
test "$(machine_of "$installed/lib/libdemo.so")" = "$host_machine"
test -f "bin/Debug/$host/libdemo.so"
status_of "$program"
test "$status" = 40
rm -rf "$work/moved"
mkdir "$work/moved"
cp "$program" "bin/Debug/$host/libdemo.so" "$work/moved/"
status_of bash -c "cd / && '$work/moved/app'"
test "$status" = 40

project '<VcpkgPackage Include="demo" Features="extra" />' "$static_library"
build static_again
status_of "$program"
test "$status" = 40

mkdir "$work/manifest"
cp "$work/app/Program.csz" "$work/manifest/"
cat > "$work/manifest/vcpkg.json" <<'JSON'
{
  "name": "manifest-app",
  "version": "1.0",
  "dependencies": [
    { "name": "demo", "features": ["extra"] }
  ]
}
JSON
sed '/VcpkgPackage/d' "$work/app/app.csproj" > "$work/manifest/app.csproj"
cd "$work/manifest"
build manifest
status_of "$work/manifest/bin/Debug/$host/app"
test "$status" = 40

sed -i 's|<PackageReference Include="CDelta.Vcpkg" Version="0.0.0" />|&<VcpkgPackage Include="demo" Features="extra" />|' app.csproj
set +e
dotnet build > "$work/features.log" 2>&1
status=$?
set -e
test "$status" != 0
grep -q "error CD0001" "$work/features.log" || { cat "$work/features.log"; exit 1; }

mkdir "$work/unbuilt"
cd "$work/app"
project '<VcpkgPackage Include="demo" Features="extra" />' "$static_library"
cp app.csproj Program.csz "$work/unbuilt/"
cd "$work/unbuilt"
$CDC build app.csproj -o "$work/unbuilt/program" > "$work/unbuilt.log" 2>&1 || { cat "$work/unbuilt.log"; exit 1; }
status_of "$work/unbuilt/program"
test "$status" = 40
if [[ -n "${CDELTA_FULL:-}" ]]; then
    $CDC build app.csproj --target "$other" -o "$work/unbuilt/other" > "$work/unbuilt-other.log" 2>&1 || { cat "$work/unbuilt-other.log"; exit 1; }
    test "$(machine_of "$work/unbuilt/other")" = "$other_machine"
fi

mkdir "$work/wrong"
cp "$work/app/Program.csz" "$work/wrong/"
cd "$work/app"
project '<VcpkgPackage Include="demo" />' "$static_library" "$(printf '0%.0s' {1..64})"
cp app.csproj "$work/wrong/"
cd "$work/wrong"
set +e
dotnet build > "$work/wrong.log" 2>&1
status=$?
set -e
test "$status" != 0
grep -q "error CD0010" "$work/wrong.log" || { cat "$work/wrong.log"; exit 1; }
test ! -e "$cache/cdelta/tools/vcpkg-$(printf '0%.0s' {1..16})/.installed"

registry="$work/registry"
mkdir -p "$registry/scripts" "$registry/filler"
touch "$registry/scripts/ports.cmake"
for filler in $(seq "$registry_files"); do
    echo "$filler" > "$registry/filler/$filler"
done
git -C "$registry" init --quiet
git -C "$registry" add .
git -C "$registry" -c user.name=test -c user.email=test@invalid commit --quiet -m registry
git -C "$registry" config uploadpack.allowFilter true
commit="$(git -C "$registry" rev-parse HEAD)"

printf '#!/bin/sh\nexit 0\n' > "$work/vcpkg-idle"
idle_hash="$(sha256sum "$work/vcpkg-idle" | cut -d' ' -f1)"
sed -e "s|$work/vcpkg-local|$work/vcpkg-idle|" -e "s|$vcpkg_hash|$idle_hash|" \
    -e "s|<CDeltaVcpkgRoot>.*</CDeltaVcpkgRoot>|<CDeltaCacheDir>$work/raced</CDeltaCacheDir><CDeltaVcpkgRegistry>file://$registry</CDeltaVcpkgRegistry><CDeltaVcpkgCommit>$commit</CDeltaVcpkgCommit>|" \
    "$work/unbuilt/app.csproj" > "$work/race.csproj"
for racer in $(seq "$racers"); do
    mkdir "$work/race-$racer"
    cp "$work/race.csproj" "$work/race-$racer/app.csproj"
    cp "$work/unbuilt/Program.csz" "$work/race-$racer/"
    (cd "$work/race-$racer" && dotnet restore > restore.log 2>&1) || { cat "$work/race-$racer/restore.log"; exit 1; }
done
races=()
for racer in $(seq "$racers"); do
    (cd "$work/race-$racer" && dotnet msbuild app.csproj -t:CDeltaPrepare -nologo > build.log 2>&1) &
    races+=($!)
done
failed=
for racer in $(seq "$racers"); do
    wait "${races[racer - 1]}" || failed="$racer"
done
if [[ -n "$failed" ]]; then
    cat "$work/race-$failed/build.log"
    exit 1
fi
test "$(ls "$work/raced/vcpkg/registry" | wc -l)" = 1
test "$(ls "$work/raced/vcpkg/registry/${commit:0:16}/filler" | wc -l)" = "$registry_files"
