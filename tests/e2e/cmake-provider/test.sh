set -euo pipefail

source ../sdk-common.sh
provider="$(cd ../../../packages/CDelta.CMake/msbuild && pwd)"
racers=8
case_directory="$PWD"
export LC_ALL=C

host="$(uname -m)-linux-gnu"
host_machine="3e 00"
other=aarch64-linux-gnu
other_machine="b7 00"
if [[ "$(uname -m)" == aarch64 ]]; then
    other=x86_64-linux-gnu
    other_machine="3e 00"
    host_machine="b7 00"
fi
machine_of() { od -An -tx1 -j18 -N2 "$1" | sed 's/^ *//'; }

cmake_real="$(readlink -f "$(command -v cmake)")"
prefix="$(dirname "$(dirname "$cmake_real")")"
mkdir -p "$work/stage/cmake-local/bin" "$work/stage/cmake-local/share"
cp "$cmake_real" "$work/stage/cmake-local/bin/cmake"
cp -r "$prefix"/share/cmake-* "$work/stage/cmake-local/share/"
tar -czf "$work/cmake-local.tar.gz" -C "$work/stage" cmake-local
archive_hash="$(sha256sum "$work/cmake-local.tar.gz" | cut -d' ' -f1)"

mkdir -p "$work/stage/ninja-local"
cp "$(readlink -f "$(command -v ninja)")" "$work/stage/ninja-local/ninja"
tar -czf "$work/ninja-local.tar.gz" -C "$work/stage/ninja-local" ninja
ninja_hash="$(sha256sum "$work/ninja-local.tar.gz" | cut -d' ' -f1)"

unzip -Z1 "$packages/CDelta.CMake.0.0.0.nupkg" | grep -E '^build/' | sort > "$work/package-files"
printf 'build/CDelta.CMake.props\nbuild/CDelta.CMake.targets\n' | diff - "$work/package-files"

application
mkdir "$work/app"
cp -r "$case_directory/lib" "$work/app/"
cp "$case_directory/Program.csz" "$work/app/"

project() {
    local options="$1" hash="${2:-$archive_hash}"
    cat > "$work/app/app.csproj" <<XML
<Project Sdk="CDelta.Sdk/$version">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <CDeltaCMakeUrl>file://$work/cmake-local.tar.gz</CDeltaCMakeUrl>
    <CDeltaCMakeSha256>$hash</CDeltaCMakeSha256>
    <CDeltaNinjaUrl>file://$work/ninja-local.tar.gz</CDeltaNinjaUrl>
    <CDeltaNinjaSha256>$ninja_hash</CDeltaNinjaSha256>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="CDelta.CMake" Version="0.0.0" />
    <CMakeLibrary Include="lib" Targets="shapes;generated" Options="$options" />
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

cd "$work/app"
project "SHAPES_LEVEL=1"
dotnet build > "$work/first.log" 2>&1 || { cat "$work/first.log"; exit 1; }
grep -q "CMake library lib is configured" "$work/first.log" || { cat "$work/first.log"; exit 1; }
program="$work/app/bin/Debug/$host/app"
status_of "$program"
test "$status" = 152

cmake_build="obj/cdelta/cmake/$host/lib/build"
test -f "$cmake_build/libgenerated.a"
ninja_tool="$cache/cdelta/tools/ninja-${ninja_hash:0:16}/ninja"
grep -q '^CMAKE_GENERATOR:INTERNAL=Ninja$' "$cmake_build/CMakeCache.txt"
grep -q "^CMAKE_MAKE_PROGRAM:[A-Z]*=$ninja_tool$" "$cmake_build/CMakeCache.txt"
recipe="obj/cdelta/cmake/$host/lib.props"
grep -q 'Flags="[^"]*-DSHAPES_SECRET=5' "$recipe"
test -z "$(grep -E 'CDefine Include="SHAPES_SECRET"' "$recipe" || true)"
grep -q 'CDefine Include="SHAPES_SCALE"' "$recipe"
test -z "$(find "$cmake_build" -name '*.o' | grep -E 'shapes|unused' || true)"
test -f obj/cdelta/objects/lib/shapes.c.o
test ! -e obj/cdelta/objects/lib/unused.c.o
test "$(machine_of obj/cdelta/objects/lib/shapes.c.o)" = "$host_machine"
test ! -e "$cmake_build/CMakeFiles/unused.dir"/src/unused.c.o

stamp="$(stat -c %Y "$cmake_build/CMakeCache.txt")"
sleep 1
dotnet build > "$work/second.log" 2>&1 || { cat "$work/second.log"; exit 1; }
grep -q "CMake library lib is up to date" "$work/second.log" || { cat "$work/second.log"; exit 1; }
test "$stamp" = "$(stat -c %Y "$cmake_build/CMakeCache.txt")"

echo "# edited" >> lib/CMakeLists.txt
dotnet build > "$work/edited.log" 2>&1 || { cat "$work/edited.log"; exit 1; }
grep -q "CMake library lib is configured" "$work/edited.log" || { cat "$work/edited.log"; exit 1; }
test "$stamp" != "$(stat -c %Y "$cmake_build/CMakeCache.txt")"
status_of "$program"
test "$status" = 152

echo 'add_compile_definitions(SHAPES_LEVEL_BONUS=3)' > "$work/include.cmake"
sed -i 's/return SHAPES_LEVEL;/return SHAPES_LEVEL + SHAPES_LEVEL_BONUS;/' lib/src/shapes.c
sed -i '1i #ifndef SHAPES_LEVEL_BONUS\n#define SHAPES_LEVEL_BONUS 0\n#endif' lib/src/shapes.c
project "SHAPES_LEVEL=1;CMAKE_PROJECT_INCLUDE=$work/include.cmake"
dotnet build > "$work/include.log" 2>&1 || { cat "$work/include.log"; exit 1; }
status_of "$program"
test "$status" = $((152 + 3 * 20))
grep -q 'CDefine Include="SHAPES_SCALE"' "$recipe"

project "SHAPES_LEVEL=2"
dotnet build > "$work/option.log" 2>&1 || { cat "$work/option.log"; exit 1; }
grep -q "CMake library lib is configured" "$work/option.log" || { cat "$work/option.log"; exit 1; }
status_of "$program"
test "$status" = 172

dotnet build > "$work/again.log" 2>&1 || { cat "$work/again.log"; exit 1; }
grep -q "CMake library lib is up to date" "$work/again.log" || { cat "$work/again.log"; exit 1; }

rm -rf "$work/by-cdc"
$CDC build app.csproj -o "$work/by-cdc/app" > "$work/cdc.log" 2>&1 || { cat "$work/cdc.log"; exit 1; }
status_of "$work/by-cdc/app"
test "$status" = 172

if [[ -n "${CDELTA_FULL:-}" ]]; then
    dotnet build -p:CDeltaTarget=$other > "$work/other.log" 2>&1 || { cat "$work/other.log"; exit 1; }
    grep -q "CMake library lib is configured" "$work/other.log" || { cat "$work/other.log"; exit 1; }
    test "$(machine_of "bin/Debug/$other/app")" = "$other_machine"
    test "$(machine_of obj/cdelta/objects/lib/shapes.c.o)" = "$other_machine"
    mkdir "$work/members"
    (cd "$work/members" && ar x "$work/app/obj/cdelta/cmake/$other/lib/build/libgenerated.a" && test "$(machine_of generated.c.o)" = "$other_machine")
    test -z "$(find "obj/cdelta/cmake/$other/lib/build" -name '*.o' | grep -E 'shapes|unused' || true)"

    $CDC build app.csproj --target "$other" -o "$work/by-cdc-other/app" > "$work/cdc-other.log" 2>&1 || { cat "$work/cdc-other.log"; exit 1; }
    test "$(machine_of "$work/by-cdc-other/app")" = "$other_machine"
fi

hash_of() {
    (cd "$1" && find . -type f -not -path './.git/*' | sed 's|^\./||' | sort | while read -r file; do
        kind=f
        if [[ -x "$file" ]]; then kind=x; fi
        echo "$kind $(sha256sum "$file" | cut -d' ' -f1) $file"
    done) | sha256sum | cut -d' ' -f1
}

mkdir -p "$work/archive/shapes-1.0"
cp -r "$case_directory/lib/." "$work/archive/shapes-1.0/"
tar -czf "$work/shapes.tar.gz" -C "$work/archive" shapes-1.0
mkdir "$work/fetched"
cp "$work/app/Program.csz" "$work/fetched/"
sed -e "/CMakeLibrary/d" \
    -e "s|</ItemGroup>|    <SourceReference Include=\"shapes\" Url=\"file://$work/shapes.tar.gz\" Hash=\"sha256-$(hash_of "$work/archive/shapes-1.0")\" />\n    <CMakeLibrary Include=\"shapes\" Targets=\"shapes;generated\" Options=\"SHAPES_LEVEL=2\" />\n  </ItemGroup>|" \
    "$work/app/app.csproj" > "$work/fetched/app.csproj"
cd "$work/fetched"
dotnet build > "$work/fetched.log" 2>&1 || { cat "$work/fetched.log"; exit 1; }
grep -q "CMake library shapes is configured" "$work/fetched.log" || { cat "$work/fetched.log"; exit 1; }
status_of "$work/fetched/bin/Debug/$host/app"
test "$status" = 172

mkdir "$work/wrong"
cp -r "$work/app/Program.csz" "$work/app/lib" "$work/wrong/"
sed "s/$archive_hash/$(printf '0%.0s' {1..64})/" "$work/app/app.csproj" > "$work/wrong/app.csproj"
cd "$work/wrong"
set +e
dotnet build > "$work/wrong.log" 2>&1
status=$?
set -e
test "$status" != 0
grep -q "error CD0010" "$work/wrong.log" || { cat "$work/wrong.log"; exit 1; }
test ! -e "$cache/cdelta/tools/cmake-$(printf '0%.0s' {1..16})/.installed"
test -f "$cache/cdelta/tools/cmake-${archive_hash:0:16}/.installed"

cd "$work/app"
sed "s/$ninja_hash/$(printf '1%.0s' {1..64})/" app.csproj > "$work/wrong/app.csproj"
cd "$work/wrong"
set +e
dotnet build > "$work/wrong-ninja.log" 2>&1
status=$?
set -e
test "$status" != 0
grep -q "error CD0010" "$work/wrong-ninja.log" || { cat "$work/wrong-ninja.log"; exit 1; }
test ! -e "$cache/cdelta/tools/ninja-$(printf '1%.0s' {1..16})/.installed"

mkdir "$work/unconfigured"
cp -r "$work/app/Program.csz" "$work/app/lib" "$work/app/app.csproj" "$work/unconfigured/"
cd "$work/unconfigured"
$CDC build app.csproj -o "$work/unconfigured/program" > "$work/unconfigured.log" 2>&1 || { cat "$work/unconfigured.log"; exit 1; }
status_of "$work/unconfigured/program"
test "$status" = 172
if [[ -n "${CDELTA_FULL:-}" ]]; then
    $CDC build app.csproj --target "$other" -o "$work/unconfigured/other" > "$work/unconfigured-other.log" 2>&1 || { cat "$work/unconfigured-other.log"; exit 1; }
    test "$(machine_of "$work/unconfigured/other")" = "$other_machine"
fi

test -f "$work/unconfigured/obj/project.assets.json"

mkdir "$work/plain"
echo 'static class Program { static int Main() => 0; }' > "$work/plain/Program.csz"
echo "<Project Sdk=\"CDelta.Sdk/$version\"><PropertyGroup><OutputType>Exe</OutputType></PropertyGroup></Project>" > "$work/plain/app.csproj"
cd "$work/plain"
$CDC build app.csproj -o "$work/plain/program" > "$work/plain.log" 2>&1 || { cat "$work/plain.log"; exit 1; }
test ! -e "$work/plain/obj/project.assets.json"

cat > "$work/race.proj" <<XML
<Project>
  <Import Project="$provider/CDelta.CMake.props" />
  <Import Project="$provider/CDelta.CMake.targets" />
</Project>
XML
races=()
for racer in $(seq "$racers"); do
    dotnet msbuild "$work/race.proj" -t:CDeltaNinjaTool -nologo -p:CDeltaCacheDir="$work/raced" \
        -p:CDeltaCMakeUrl="file://$work/cmake-local.tar.gz" -p:CDeltaCMakeSha256="$archive_hash" \
        -p:CDeltaNinjaUrl="file://$work/ninja-local.tar.gz" -p:CDeltaNinjaSha256="$ninja_hash" \
        > "$work/race-$racer.log" 2>&1 &
    races+=($!)
done
for racer in $(seq "$racers"); do
    wait "${races[racer - 1]}" || { cat "$work/race-$racer.log"; exit 1; }
done
test "$(ls "$work/raced/tools" | wc -l)" = 2
