set -euo pipefail

work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
cc="${CC:-clang}"
triple=x86_64-linux-gnu

check_run() {
    set +e
    "$1"
    status=$?
    set -e
    test "$status" = 48
}

$CDC build static/export-static.csproj --emit-c
static="$PWD/static/bin/Debug/$triple"
test -f "$static/include/geometry.h"
test -f "$static/lib/libgeometry.a"
test -f "$static/lib/cmake/geometry/geometryConfig.cmake"
test -f "$static/lib/cmake/geometry/geometryConfigVersion.cmake"
test -f "$static/lib/pkgconfig/geometry.pc"
cmp public/geometry/nested.h "$static/include/geometry/nested.h"
cmp plain.h "$static/include/plain.h"
grep -q '^#ifndef geometry_H$' "$static/include/geometry.h"
symbols="$(nm --defined-only -g "$static/lib/libgeometry.a" | awk 'NF == 3 { print $3 }' | LC_ALL=C sort | tr '\n' ' ')"
test "$symbols" = "Clamp cd_geometry_libc_abort cd_geometry_libc_write_stderr geo_distance2 geo_limit geo_scale geo_twice "
grep -q "The squared distance between two points." "$static/include/geometry.h"
grep -q "A point in the plane." "$static/include/geometry.h"

$cc consumer.c $(PKG_CONFIG_PATH="$static/lib/pkgconfig" pkg-config --cflags --libs geometry) -o "$work/with-pkg-config"
check_run "$work/with-pkg-config"

cmake -S consumer -B "$work/cmake-static" -DCMAKE_PREFIX_PATH="$static" -DCMAKE_C_COMPILER="$cc" > /dev/null
cmake --build "$work/cmake-static" > /dev/null
check_run "$work/cmake-static/consumer"

test -f static/obj/cdelta/CMakeLists.txt
sed 's#<CHeader Include="../plain.h" />#<CHeader Include="../plain.h" /><CHeader Include="../public/geometry.h" />#' static/export-static.csproj > static/clash.csproj.tmp
mkdir "$work/clash"
cp -r Geometry.csz public plain.h "$work/clash/"
echo '' > "$work/clash/public/geometry.h"
mkdir "$work/clash/static"
sed "s#\.\./\.\./\.\./\.\./#$PWD/../../../#g" static/clash.csproj.tmp > "$work/clash/static/clash.csproj"
rm static/clash.csproj.tmp
set +e
$CDC build "$work/clash/static/clash.csproj" > "$work/clash.log" 2>&1
status=$?
set -e
test "$status" = 1
grep -q 'public/geometry.h: error CD0001: ' "$work/clash.log"
mkdir "$work/vendor"
cat > "$work/vendor/CMakeLists.txt" <<VENDOR
cmake_minimum_required(VERSION 3.15)
project(vendor C)
add_subdirectory("$PWD/static/obj/cdelta" geometry)
add_executable(vendor "$PWD/consumer.c")
target_link_libraries(vendor PRIVATE geometry::geometry)
VENDOR
cmake -S "$work/vendor" -B "$work/vendor-build" -DCMAKE_C_COMPILER="$cc" > /dev/null
cmake --build "$work/vendor-build" > /dev/null
check_run "$work/vendor-build/vendor"

$CDC build shared/export-shared.csproj
shared="$PWD/shared/bin/Debug/$triple"
test -f "$shared/lib/libgeometry.so.1.0.0"
test -L "$shared/lib/libgeometry.so.1"
test -L "$shared/lib/libgeometry.so"
readelf -d "$shared/lib/libgeometry.so.1.0.0" | grep -q "Library soname: \[libgeometry.so.1\]"
visible="$(nm -D --defined-only "$shared/lib/libgeometry.so.1.0.0" | awk '{print $3}' | grep -E '^(geo_|Clamp|cd_)' | sort | tr '\n' ' ')"
test "$visible" = "Clamp geo_distance2 geo_limit geo_scale geo_twice "
$cc consumer.c $(PKG_CONFIG_PATH="$shared/lib/pkgconfig" pkg-config --cflags --libs geometry) -Wl,-rpath,"$shared/lib" -o "$work/with-shared"
check_run "$work/with-shared"

cmake -S consumer -B "$work/cmake-shared" -DCMAKE_PREFIX_PATH="$shared" -DCMAKE_C_COMPILER="$cc" > /dev/null
cmake --build "$work/cmake-shared" > /dev/null
check_run "$work/cmake-shared/consumer"

$CDC build soname/export-soname.csproj
soname="$PWD/soname/bin/Debug/$triple"
test -f "$soname/lib/geometry-plugin.so"
test "$(cd "$soname/lib" && ls *.so* | tr '\n' ' ')" = "geometry-plugin.so "
readelf -d "$soname/lib/geometry-plugin.so" | grep -q "Library soname: \[geometry-plugin.so\]"
$cc consumer.c $(PKG_CONFIG_PATH="$soname/lib/pkgconfig" pkg-config --cflags --libs geometry) -Wl,-rpath,"$soname/lib" -o "$work/with-soname"
check_run "$work/with-soname"
cmake -S consumer -B "$work/cmake-soname" -DCMAKE_PREFIX_PATH="$soname" -DCMAKE_C_COMPILER="$cc" > /dev/null
cmake --build "$work/cmake-soname" > /dev/null
check_run "$work/cmake-soname/consumer"

mkdir -p "$work/signatures/static"
cp plain.h "$work/signatures/"
cp -r public "$work/signatures/"
sed -e "s#\.\./\.\./\.\./\.\./#$PWD/../../../#g" -e 's#<Compile Include="../Geometry.csz" />#<Compile Include="../Geometry.csz" /><Compile Include="../Signatures.csz" />#' \
    static/export-static.csproj > "$work/signatures/static/export-static.csproj"
cp Geometry.csz "$work/signatures/"
cat > "$work/signatures/Signatures.csz" <<'SOURCE'
[Export]
public struct Span2
{
    public int Low;
}

[Export]
public unsafe struct Callbacks
{
    public delegate*<int, Span2?> Find;
    public delegate*<Result<Span2>> Fetch;
    public delegate*<Span2?*, void> Store;
}

[Opaque]
public struct Token { }

static class Signatures
{
    [Export("geo_token")]
    public static unsafe Token* Pass(Token* token) => token;

    [Export("geo_low")]
    public static unsafe int Low(Callbacks* callbacks) => callbacks == null ? 0 : 1;
}
SOURCE
$CDC build "$work/signatures/static/export-static.csproj"
echo '#include <geometry.h>' | $cc -std=c11 -Werror -fsyntax-only -x c \
    -I "$work/signatures/static/bin/Debug/$triple/include" -

rm -rf static/obj static/bin shared/obj shared/bin soname/obj soname/bin
