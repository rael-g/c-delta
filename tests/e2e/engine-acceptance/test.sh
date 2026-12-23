set -euo pipefail

source ../sdk-common.sh
case_directory="$PWD"
export LC_ALL=C

expected=42
wine_seconds=300

if grep -rlE 'CMAKE_TOOLCHAIN_FILE|CMAKE_SYSTEM_NAME|CMAKE_C_COMPILER|VCPKG_TARGET|VCPKG_CHAINLOAD|CToolchain' \
    --exclude=test.sh --exclude-dir=obj --exclude-dir=bin "$case_directory"; then exit 1; fi
test -z "$(find "$case_directory" -ipath '*triplet*' -o -ipath '*toolchain*')"

cp -r "$case_directory"/{engine.slnx,engine,plugin,math,codec,physics,shadergen} "${work:?}/"
rm -rf "${work:?}"/{engine,plugin,shadergen}/{bin,obj}

mkdir "$work/archive"
cp -r "$work/codec/source/codec-1.0" "$work/archive/"
tar -czf "$work/codec-1.0.tar.gz" -C "$work/archive" codec-1.0
sed -i "s|@ARCHIVE@|$work/codec-1.0.tar.gz|" "$work/codec/ports/codec/portfile.cmake"

hash_of() {
    (cd "$1" && find . -type f | sed 's|^\./||' | sort | while read -r file; do
        kind=f
        if [[ -x "$file" ]]; then kind=x; fi
        echo "$kind $(sha256sum "$file" | cut -d' ' -f1) $file"
    done) | sha256sum | cut -d' ' -f1
}

prebuilt() {
    local name="$1" root="$work/prebuilt/$1/physics-1.0"
    mkdir -p "$root/include" "$root/lib" "$work/prebuilt/archives"
    cp "$work/physics/include/physics.h" "$root/include/"
    zig cc -target "$2" -c -fPIC "$work/physics/src/physics.c" -I "$root/include" -o "$work/prebuilt/$name/physics.o"
    zig ar rcs "$root/lib/libphysics.a" "$work/prebuilt/$name/physics.o"
    tar -czf "$work/prebuilt/archives/$name.tar.gz" -C "$work/prebuilt/$name" physics-1.0
    echo "sha256-$(hash_of "$root")"
}

cmake_real="$(readlink -f "$(command -v cmake)")"
cmake_prefix="$(dirname "$(dirname "$cmake_real")")"
mkdir -p "$work/stage/cmake-local/bin" "$work/stage/cmake-local/share" "$work/stage/ninja-local"
cp "$cmake_real" "$work/stage/cmake-local/bin/cmake"
cp -r "$cmake_prefix"/share/cmake-* "$work/stage/cmake-local/share/"
tar -czf "$work/cmake-local.tar.gz" -C "$work/stage" cmake-local
cp "$(readlink -f "$(command -v ninja)")" "$work/stage/ninja-local/ninja"
tar -czf "$work/ninja-local.tar.gz" -C "$work/stage/ninja-local" ninja
vcpkg_real="$(readlink -f "$(command -v vcpkg)")"
cp "$vcpkg_real" "$work/vcpkg-local"

declare -A physics_hash
for entry in x86_64-linux-gnu:linux-x86_64 aarch64-linux-gnu:linux-aarch64 x86_64-windows-gnu:windows-x86_64; do
    physics_hash[${entry#*:}]="$(prebuilt "${entry#*:}" "${entry%:*}")"
done

sum_of() { sha256sum "$1" | cut -d' ' -f1; }
cat > "$work/Directory.Build.props" <<XML
<Project>
  <PropertyGroup>
    <CDeltaCMakeUrl>file://$work/cmake-local.tar.gz</CDeltaCMakeUrl>
    <CDeltaCMakeSha256>$(sum_of "$work/cmake-local.tar.gz")</CDeltaCMakeSha256>
    <CDeltaNinjaUrl>file://$work/ninja-local.tar.gz</CDeltaNinjaUrl>
    <CDeltaNinjaSha256>$(sum_of "$work/ninja-local.tar.gz")</CDeltaNinjaSha256>
    <CDeltaVcpkgUrl>file://$work/vcpkg-local</CDeltaVcpkgUrl>
    <CDeltaVcpkgSha256>$(sum_of "$work/vcpkg-local")</CDeltaVcpkgSha256>
    <CDeltaVcpkgRoot>$(dirname "$vcpkg_real")</CDeltaVcpkgRoot>
    <PhysicsArchives>file://$work/prebuilt/archives</PhysicsArchives>
    <PhysicsHashLinuxX64>${physics_hash[linux-x86_64]}</PhysicsHashLinuxX64>
    <PhysicsHashLinuxArm64>${physics_hash[linux-aarch64]}</PhysicsHashLinuxArm64>
    <PhysicsHashWindowsX64>${physics_hash[windows-x86_64]}</PhysicsHashWindowsX64>
  </PropertyGroup>
</Project>
XML

status_of() {
    set +e
    "$@"
    status=$?
    set -e
}

build() {
    local name="$1"
    shift
    rm -rf "${work:?}/out"
    (cd "$work" && $CDC build engine.slnx "$@") > "$work/$name.log" 2>&1 || { echo "build $name failed"; cat "$work/$name.log"; exit 1; }
}

runs() {
    mkdir -p "$work/elsewhere"
    cd "$work/elsewhere"
    status_of "$@"
    cd "$work"
}

elf_machine() { od -An -tx1 -j18 -N2 "$1" | xargs; }

linux_layout() {
    for file in bin/engine lib/libplugin.so include/plugin.h share/engine/assets/level.txt; do
        test -f "$work/out/$file" || { find "$work/out"; exit 1; }
    done
    test "$(elf_machine "$work/out/bin/engine")" = "$1"
    test "$(elf_machine "$work/out/lib/libplugin.so")" = "$1"
}

pe_machine() {
    local header
    header="$(od -An -tu4 -j60 -N4 "$1" | xargs)"
    od -An -tx1 -j$((header + 4)) -N2 "$1" | xargs
}

host="$(uname -m)-linux-gnu"
host_machine="3e 00"
if [[ "$host" == aarch64-* ]]; then host_machine="b7 00"; fi

build host
linux_layout "$host_machine"
runs "$work/out/bin/engine"
test "$status" = "$expected"

if [[ -z "${CDELTA_FULL:-}" ]]; then
    exit 0
fi

other=aarch64-linux-gnu
other_machine="b7 00"
if [[ "$host" == aarch64-* ]]; then
    other=x86_64-linux-gnu
    other_machine="3e 00"
fi
build other --target "$other"
linux_layout "$other_machine"

build windows --target x86_64-windows-gnu
for file in bin/engine.exe bin/plugin.dll lib/libplugin.dll.a include/plugin.h share/engine/assets/level.txt; do
    test -f "$work/out/$file" || { find "$work/out"; exit 1; }
done
test "$(pe_machine "$work/out/bin/engine.exe")" = "64 86"
test "$(pe_machine "$work/out/bin/plugin.dll")" = "64 86"

export WINEPREFIX="$work/wine" WINEDEBUG=-all WINEDLLOVERRIDES="mscoree,mshtml="
unset DISPLAY WAYLAND_DISPLAY
runs timeout "$wine_seconds" wine "$work/out/bin/engine.exe"
timeout "$wine_seconds" wineserver -w
test "$status" = "$expected"
