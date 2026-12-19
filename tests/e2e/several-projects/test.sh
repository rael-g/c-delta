set -euo pipefail

sdk="$(cd ../../../sdk/CDelta.Sdk/Sdk && pwd)"
case_directory="$PWD"
work="$(mktemp -d)"
server=
trap '[[ -n "$server" ]] && kill "$server" 2> /dev/null; rm -rf "$work"' EXIT
export LC_ALL=C
export no_proxy=127.0.0.1 NO_PROXY=127.0.0.1
export MSBUILDDISABLENODEREUSE=1
export XDG_CACHE_HOME="$work/cache"

hash_of() {
    (cd "$1" && find . -type f | sed 's|^\./||' | sort | while read -r file; do
        kind=f
        if [[ -x "$file" ]]; then kind=x; fi
        echo "$kind $(sha256sum "$file" | cut -d' ' -f1) $file"
    done) | sha256sum | cut -d' ' -f1
}

mkdir -p "$work/serve" "$work/shapes-1.0" "$work/other-1.0"
cp -r vendor/shapes/. "$work/shapes-1.0/"
cp -r vendor/shapes/. "$work/other-1.0/"
echo '/* changed */' >> "$work/other-1.0/include/shapes.h"
hash="sha256-$(hash_of "$work/shapes-1.0")"
other_hash="sha256-$(hash_of "$work/other-1.0")"
test "$hash" != "$other_hash"
tar -czf "$work/serve/shapes.tar.gz" -C "$work" shapes-1.0
tar -czf "$work/serve/other.tar.gz" -C "$work" other-1.0

python3 -u -m http.server 0 --bind 127.0.0.1 --directory "$work/serve" > "$work/server.out" 2> "$work/server.log" &
server=$!
for _ in $(seq 100); do
    grep -q 'port [0-9]' "$work/server.out" && break
    sleep 0.1
done
port="$(sed -n 's/.*port \([0-9]*\).*/\1/p' "$work/server.out" | head -1)"
test -n "$port"
fetches() { grep -c "GET /$1 " "$work/server.log" || true; }

project() {
    local name="$1" type="$2" items="$3" properties="${4:-}"
    mkdir -p "$work/$name"
    cat > "$work/$name/$name.csproj" <<XML
<Project>
  <Import Project="$sdk/Sdk.props" />
  <PropertyGroup>
    <OutputType>$type</OutputType>
    <CToolchain>clang</CToolchain>
    $properties
  </PropertyGroup>
  <ItemGroup>
    $items
  </ItemGroup>
  <Import Project="$sdk/Sdk.targets" />
</Project>
XML
}

shapes() { echo "<SourceReference Include=\"shapes\" Url=\"http://127.0.0.1:$port/$1\" Hash=\"$2\" Sources=\"src/**/*.c\" IncludeDirs=\"include\" Defines=\"SHAPES_SCALE=3\" />"; }

project lib Library "$(shapes shapes.tar.gz "$hash")"
project app1 Exe '<ProjectReference Include="../lib/lib.csproj" />'
project app2 Exe "$(shapes shapes.tar.gz "$hash")"
project check1 Exe '<ProjectReference Include="../lib/lib.csproj" />' '<IsTestProject>true</IsTestProject>'
project check2 Exe '<ProjectReference Include="../lib/lib.csproj" />' '<IsTestProject>true</IsTestProject>'
cat > "$work/lib/Lib.csz" <<'CSZ'
namespace Calc;

[Import("shapes.h")]
static partial class Shapes
{
}

public static class Lib
{
    public static int Twelve() => Shapes.shapes_triple(Shapes.shapes_square(2));
}
CSZ
echo 'static class Program { static int Main() => Calc.Lib.Twelve(); }' > "$work/app1/Program.csz"
cat > "$work/app2/Program.csz" <<'CSZ'
namespace Sample;

[Import("shapes.h")]
static partial class Shapes
{
}

static class Program
{
    static int Main() => Shapes.shapes_square(4);
}
CSZ
for check in check1 check2; do
    printf 'using Std;\n\nstatic class Tests\n{\n    [Test]\n    static Result Twelve()\n    {\n        return Assert.Equal(12, Calc.Lib.Twelve());\n    }\n}\n' > "$work/$check/Tests.csz"
done

cat > "$work/x.slnx" <<'XML'
<Solution>
  <Folder Name="/apps/">
    <Project Path="app1/app1.csproj" />
    <Project Path="app2/app2.csproj" />
  </Folder>
  <Project Path="lib/lib.csproj" />
  <Project Path="check1/check1.csproj" />
  <Project Path="check2/check2.csproj" />
</Solution>
XML

plant() {
    for name in "$@"; do
        mkdir -p "$work/$name/obj/cdelta/imports-cache"
        touch "$work/$name/obj/cdelta/imports-cache/marker"
    done
}
swept() {
    for name in "$@"; do
        test ! -e "$work/$name/obj/cdelta/imports-cache/marker"
    done
}

output_of() { find "$work/$1/bin" -type f -name "$2" | head -1; }
exit_of() {
    set +e
    "$@"
    status=$?
    set -e
    return 0
}

cd "$work"

CDC_STATUS=0
$CDC build x.slnx --verbose > build.out 2> build.err || CDC_STATUS=$?
test "$CDC_STATUS" = 0 || { cat build.err; exit 1; }
test "$(fetches shapes.tar.gz)" = 1
for pair in app1:12 app2:16; do
    binary="$(output_of "${pair%%:*}" "${pair%%:*}")"
    test -x "$binary"
    set +e
    "$binary"
    status=$?
    set -e
    test "$status" = "${pair##*:}"
done
test -n "$(find lib/bin -name 'libLib.a' -o -name 'liblib.a' | head -1)"

events="$(grep -E '^(start|end) ' build.err | sed "s|$work/||; s|/[a-z0-9]*.csproj||")"
if (( $(getconf _NPROCESSORS_ONLN) > 1 )); then
    test "$(grep -E '^(start|end) ' build.err | head -2 | grep -c '^start ')" = 2
fi
test "$(grep -nE '^end .*/lib/lib.csproj' build.err | head -1 | cut -d: -f1)" -lt "$(grep -nE '^start .*/app1/app1.csproj' build.err | head -1 | cut -d: -f1)"

plant app1 app2 lib check1 check2
$CDC clean x.slnx > /dev/null
swept app1 app2 lib check1 check2

$CDC build app1/app1.csproj app2/app2.csproj
test -x "$(output_of app1 app1)"
test -x "$(output_of app2 app2)"
test "$(fetches shapes.tar.gz)" = 1
plant app1 app2 lib
$CDC clean app1/app1.csproj app2/app2.csproj > /dev/null
swept app1 app2
test -e lib/obj/cdelta/imports-cache/marker

cat > old.sln <<'SLN'
Microsoft Visual Studio Solution File, Format Version 12.00
Project("{9A19103F-16F7-4668-BE54-9A1E7A4F7556}") = "lib", "lib\lib.csproj", "{11111111-1111-1111-1111-111111111111}"
EndProject
Project("{9A19103F-16F7-4668-BE54-9A1E7A4F7556}") = "app1", "app1\app1.csproj", "{22222222-2222-2222-2222-222222222222}"
EndProject
Project("{2150E333-8FDC-42A3-9474-1A3956D46DE8}") = "apps", "apps", "{33333333-3333-3333-3333-333333333333}"
EndProject
SLN
$CDC build old.sln
test -x "$(output_of app1 app1)"
plant app1 app2 lib
$CDC clean old.sln > /dev/null
swept app1 lib
test -e app2/obj/cdelta/imports-cache/marker

rm -rf app1/bin app2/bin lib/bin
$CDC build x.slnx --mode ReleaseFast -p:CDeltaPrefix="$work/prefix"
test -x prefix/bin/app1
test -x prefix/bin/app2
test -f prefix/lib/liblib.a
test ! -e app1/bin
$CDC clean x.slnx > /dev/null

rm -rf prefix
$CDC build x.slnx --mode ReleaseFast > /dev/null
test -x "$(output_of app1 app1)"
case "$(output_of app1 app1)" in */Release/*) ;; *) exit 1 ;; esac
case "$(output_of app2 app2)" in */Release/*) ;; *) exit 1 ;; esac
$CDC clean x.slnx > /dev/null

$CDC test x.slnx > test.out 2> test.err || { cat test.err test.out; exit 1; }
test "$(grep -c '^ok ' test.out)" = 2
test "$(grep -c '^1 passed, 0 failed$' test.out)" = 2

printf 'using Std;\n\nstatic class Tests\n{\n    [Test]\n    static Result Broken()\n    {\n        return Assert.Equal(1, 2);\n    }\n}\n' > check2/Tests.csz
CDC_STATUS=0
$CDC test x.slnx > test.out 2> test.err || CDC_STATUS=$?
test "$CDC_STATUS" = 1
grep -q '^ok ' test.out
grep -q '^FAIL ' test.out || grep -q 'failed' test.out
printf 'using Std;\n\nstatic class Tests\n{\n    [Test]\n    static Result Twelve()\n    {\n        return Assert.Equal(12, Calc.Lib.Twelve());\n    }\n}\n' > check2/Tests.csz

scrub() { rm -rf app1/bin app2/bin app3/bin lib/bin check1/bin check2/bin; }
scrub
echo 'static class Program { static int Main() => Missing.Call(); }' > app2/Program.csz
$CDC clean x.slnx > /dev/null
CDC_STATUS=0
$CDC build x.slnx > build.out 2> build.err || CDC_STATUS=$?
test "$CDC_STATUS" = 1
test -x "$(output_of app1 app1)"
test -z "$(output_of app2 app2)"
grep -q 'app2/Program.csz' build.err
$CDC clean x.slnx > /dev/null

scrub
echo 'static class Program { static int Main() => 0 + ; }' > "$work/lib/Lib.csz"
CDC_STATUS=0
$CDC build x.slnx > build.out 2> build.err || CDC_STATUS=$?
test "$CDC_STATUS" = 1
grep -q 'skipped' build.err
grep -q "app1/app1.csproj: skipped" build.err
test -z "$(output_of app1 app1)"

scrub
project app3 Exe "$(shapes other.tar.gz "$other_hash")"
echo 'static class Program { static int Main() => 0; }' > app3/Program.csz
cat > disagree.slnx <<'XML'
<Solution>
  <Project Path="app2/app2.csproj" />
  <Project Path="app3/app3.csproj" />
</Solution>
XML
echo 'static class Program { static int Main() => 0; }' > app2/Program.csz
CDC_STATUS=0
$CDC build disagree.slnx > build.out 2> build.err || CDC_STATUS=$?
test "$CDC_STATUS" = 1
grep -q 'error CD0001' build.err
test -z "$(output_of app2 app2)"
test -z "$(output_of app3 app3)"
