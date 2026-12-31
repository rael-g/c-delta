set -euo pipefail

sdk="$(cd ../../../sdk/CDelta.Sdk/Sdk && pwd)"
case_directory="$PWD"
work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
export LC_ALL=C

mkdir "$work/shapes-1.0"
cp -r vendor/shapes/. "$work/shapes-1.0/"

hash_of() {
    (cd "$1" && find . -type f -not -path './.git/*' | sed 's|^\./||' | sort | while read -r file; do
        kind=f
        if [[ -x "$file" ]]; then kind=x; fi
        echo "$kind $(sha256sum "$file" | cut -d' ' -f1) $file"
    done) | sha256sum | cut -d' ' -f1
}

hash="sha256-$(hash_of "$work/shapes-1.0")"
tar -czf "$work/shapes.tar.gz" -C "$work" shapes-1.0
(cd "$work" && python3 -m zipfile -c shapes.zip shapes-1.0)

project() {
    mkdir -p "$work/$1"
    cp "$case_directory/Program.csz" "$work/$1/"
    cat > "$work/$1/app.csproj" <<XML
<Project>
  <Import Project="$sdk/Sdk.props" />
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <CToolchain>clang</CToolchain>
  </PropertyGroup>
  <ItemGroup>
    <SourceReference Include="shapes" Url="$2" Hash="$3" Sources="src/**/*.c" IncludeDirs="include" Defines="SHAPES_SCALE=3" />
  </ItemGroup>
  <Import Project="$sdk/Sdk.targets" />
</Project>
XML
}

build() {
    XDG_CACHE_HOME="$work/$1/cache" $CDC build "$work/$1/app.csproj" -o "$work/$1/program"
}

runs() {
    build "$1"
    test -d "$work/$1/cache/cdelta/sources/$hash"
    set +e
    "$work/$1/program"
    status=$?
    set -e
    test "$status" = 48
}

rejected() {
    set +e
    build "$1" > "$work/$1/errors" 2>&1
    status=$?
    set -e
    test "$status" = 1
    grep -q "error $2" "$work/$1/errors" || { cat "$work/$1/errors"; exit 1; }
}

project tar "file://$work/shapes.tar.gz" "$hash"
runs tar
project zip "file://$work/shapes.zip" "$hash"
runs zip

git -C "$work/shapes-1.0" init --quiet
git -C "$work/shapes-1.0" add -A
git -C "$work/shapes-1.0" -c user.name=test -c user.email=test@example.invalid -c commit.gpgsign=false commit --quiet -m content
project commit "git+file://$work/shapes-1.0#$(git -C "$work/shapes-1.0" rev-parse HEAD)" "$hash"
runs commit

project wrong "file://$work/shapes.tar.gz" "sha256-$(printf '0%.0s' {1..64})"
rejected wrong CD0010
project unspelled "file://$work/shapes.tar.gz" "sha256-abc"
rejected unspelled CD0001

project fetched "file://$work/shapes.tar.gz" "$hash"
(cd "$work/fetched" && XDG_CACHE_HOME="$work/fetched/cache" $CDC restore)
test -d "$work/fetched/cache/cdelta/sources/$hash"
project restored "file://$work/shapes.tar.gz" "$hash"
XDG_CACHE_HOME="$work/restored/cache" dotnet restore "$work/restored/app.csproj" > /dev/null
test -d "$work/restored/cache/cdelta/sources/$hash"

mkdir "$work/shapes-2.0"
cp -r vendor/shapes/. "$work/shapes-2.0/"
sed -i 's/side \* side;/side * side + 1;/' "$work/shapes-2.0/src/math.c"
updated_hash="sha256-$(hash_of "$work/shapes-2.0")"
tar -czf "$work/shapes-2.tar.gz" -C "$work" shapes-2.0
project updated "file://$work/shapes.tar.gz" "$hash"
(cd "$work/updated" && XDG_CACHE_HOME="$work/updated/cache" $CDC add "file://$work/shapes-2.tar.gz" --name shapes)
test "$(grep -c '<SourceReference ' "$work/updated/app.csproj")" = 1
grep -q "Hash=\"$updated_hash\"" "$work/updated/app.csproj"
build updated
set +e
"$work/updated/program"
status=$?
set -e
test "$status" = 51

mkdir -p "$work/maths-1.0"
cat > "$work/maths-1.0/maths.csproj" <<XML
<Project>
  <Import Project="$sdk/Sdk.props" />
  <PropertyGroup>
    <OutputType>Library</OutputType>
  </PropertyGroup>
  <Import Project="$sdk/Sdk.targets" />
</Project>
XML
echo 'namespace Maths; public static class Numbers { public static int Eight() => 8; }' > "$work/maths-1.0/Numbers.csz"
maths="sha256-$(hash_of "$work/maths-1.0")"
tar -czf "$work/maths.tar.gz" -C "$work" maths-1.0
mkdir "$work/package"
cat > "$work/package/app.csproj" <<XML
<Project>
  <Import Project="$sdk/Sdk.props" />
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <CToolchain>clang</CToolchain>
  </PropertyGroup>
  <ItemGroup>
    <SourceReference Include="maths" Url="file://$work/maths.tar.gz" Hash="$maths" />
  </ItemGroup>
  <Import Project="$sdk/Sdk.targets" />
</Project>
XML
echo 'static class Program { static int Main() => Maths.Numbers.Eight(); }' > "$work/package/Program.csz"
build package
set +e
"$work/package/program"
status=$?
set -e
test "$status" = 8
