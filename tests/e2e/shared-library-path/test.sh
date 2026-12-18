set -euo pipefail

sdk="$(cd ../../../sdk/CDelta.Sdk/Sdk && pwd)"
vendor="$(cd ../vendored-library/vendor/shapes && pwd)"
work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT

mkdir -p "$work/prebuilt/lib/pkgconfig" "$work/prebuilt/include"
cp "$vendor/include/shapes.h" "$work/prebuilt/include/"
clang -shared -fPIC -DSHAPES_SCALE=3 -I"$vendor/include" "$vendor/src/math.c" "$vendor/src/inner/math.c" -Wl,-soname,libshapes.so.1 -o "$work/prebuilt/lib/libshapes.so.1"
ln -s libshapes.so.1 "$work/prebuilt/lib/libshapes.so"

build() {
    mkdir "$work/$1"
    cp Program.csz "$work/$1/"
    sed -e "s|\.\./\.\./\.\./sdk/CDelta.Sdk/Sdk|$sdk|" -e "s|$2|$3|" app.csproj > "$work/$1/app.csproj"
    $CDC build "$work/$1/app.csproj" -o "$work/$1/out/program"
}

runs() {
    mv "$work/prebuilt" "$work/hidden"
    set +e
    "$work/$1/out/program"
    status=$?
    set -e
    mv "$work/hidden" "$work/prebuilt"
    test "$status" = 48
    test -f "$work/$1/out/libshapes.so.1"
}

build directory '$(Prebuilt)' "$work/prebuilt"
runs directory

cat > "$work/prebuilt/lib/pkgconfig/shapes.pc" <<'PC'
libdir=${pcfiledir}/..
Name: shapes
Description: shapes
Version: 1.0
Cflags: -I${pcfiledir}/../../include
Libs: -L${libdir} -lshapes
PC
mkdir "$work/found"
cp Program.csz "$work/found/"
cat > "$work/found/app.csproj" <<XML
<Project>
  <Import Project="$sdk/Sdk.props" />
  <PropertyGroup>
    <OutputType>Exe</OutputType>
  </PropertyGroup>
  <ItemGroup>
    <PkgConfigPath Include="$work/prebuilt/lib/pkgconfig" />
    <NativeLibrary Include="shapes" PkgConfig="shapes" />
  </ItemGroup>
  <Import Project="$sdk/Sdk.targets" />
</Project>
XML
$CDC build "$work/found/app.csproj" -o "$work/found/out/program"
runs found
