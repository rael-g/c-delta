set -euo pipefail

sdk="$(cd ../../../sdk/CDelta.Sdk/Sdk && pwd)"
case_directory="$PWD"
work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
export LC_ALL=C

host="$(uname -m)-linux-gnu"
other=aarch64-linux-gnu
machine_of_other="b7 00"
if [[ "$(uname -m)" == aarch64 ]]; then
    other=x86_64-linux-gnu
    machine_of_other="3e 00"
fi

hash_of() {
    (cd "$1" && find . -type f -not -path './.git/*' | sed 's|^\./||' | sort | while read -r file; do
        kind=f
        if [[ -x "$file" ]]; then kind=x; fi
        echo "$kind $(sha256sum "$file" | cut -d' ' -f1) $file"
    done) | sha256sum | cut -d' ' -f1
}

mkdir -p "$work/src"
cat > "$work/src/answer.h" <<'END'
int answer(void);
END
cat > "$work/src/answer.c" <<'END'
#include "answer.h"
int answer(void) { return ANSWER; }
END

# prefix NAME VALUE CC... : builds static and shared libraries into a prefix and archives it
prefix() {
    local name="$1" value="$2"
    shift 2
    local root="$work/$name-1.0"
    mkdir -p "$root/include" "$root/lib"
    cp "$work/src/answer.h" "$root/include/"
    "$@" -DANSWER="$value" -c -fPIC "$work/src/answer.c" -o "$work/$name.o"
    ar rcs "$root/lib/libanswer.a" "$work/$name.o"
    "$@" -DANSWER="$value" -shared -fPIC "$work/src/answer.c" -o "$root/lib/libanswer.so"
    tar -czf "$work/$name.tar.gz" -C "$work" "$name-1.0"
    eval "hash_$name=sha256-$(hash_of "$root")"
}

prefix host 42 cc
prefix other 7 zig cc -target "$other"

project() {
    local dir="$1" toolchain="$2" items="$3"
    mkdir -p "$work/$dir"
    cp "$case_directory/Program.csz" "$work/$dir/"
    cat > "$work/$dir/app.csproj" <<XML
<Project>
  <Import Project="$sdk/Sdk.props" />
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <CToolchain>$toolchain</CToolchain>
  </PropertyGroup>
  <ItemGroup>
$items
  </ItemGroup>
  <Import Project="$sdk/Sdk.targets" />
</Project>
XML
}

both() {
    echo "    <PrebuiltLibrary Include=\"answer\" Url=\"file://$work/host.tar.gz\" Hash=\"$hash_host\" Targets=\"$host\" Linkage=\"$1\" />"
    echo "    <PrebuiltLibrary Include=\"answer\" Url=\"file://$work/other.tar.gz\" Hash=\"$hash_other\" Targets=\"$other\" Linkage=\"$1\" />"
}

build() {
    $CDC build "$work/$1/app.csproj" -o "$work/$1/out/program" "${@:2}"
}

status_of() {
    set +e
    "$@"
    status=$?
    set -e
}

rejected() {
    set +e
    build "$1" "${@:3}" > "$work/$1/errors" 2>&1
    status=$?
    set -e
    test "$status" = 1
    grep -q "error $2" "$work/$1/errors" || { cat "$work/$1/errors"; exit 1; }
}

project static clang "$(both Static)"
build static
status_of "$work/static/out/program"
test "$status" = 42
test ! -e "$work/static/out/libanswer.so"


project staticzig zig "$(both Static)"
build staticzig
status_of "$work/staticzig/out/program"
test "$status" = 42
rm -rf "$work/staticzig/out"
build staticzig --target "$other"
test "$(od -An -tx1 -j18 -N2 "$work/staticzig/out/program" | xargs)" = "$machine_of_other"
test ! -e "$work/staticzig/out/libanswer.so"

project shared zig "$(both Dynamic)"
build shared
test -e "$work/shared/out/libanswer.so"
mkdir "$work/elsewhere"
(cd "$work/elsewhere" && status_of "$work/shared/out/program")
test "$status" = 42
rm -rf "$work/shared/out"
build shared --target "$other"
test "$(od -An -tx1 -j18 -N2 "$work/shared/out/program" | xargs)" = "$machine_of_other"
cmp -s "$work/shared/out/libanswer.so" "$work/other-1.0/lib/libanswer.so"

project missing clang "    <PrebuiltLibrary Include=\"answer\" Url=\"file://$work/other.tar.gz\" Hash=\"$hash_other\" Targets=\"$other\" />"
rejected missing CD0001

project optional clang "    <PrebuiltLibrary Include=\"answer\" Url=\"file://$work/other.tar.gz\" Hash=\"$hash_other\" Targets=\"$other\" Optional=\"true\" />"
cat > "$work/optional/Program.csz" <<'END'
static class Program
{
    static int Main() => 5;
}
END
build optional
status_of "$work/optional/out/program"
test "$status" = 5

project twice clang "    <PrebuiltLibrary Include=\"answer\" Url=\"file://$work/host.tar.gz\" Hash=\"$hash_host\" Targets=\"$host\" />
    <PrebuiltLibrary Include=\"answer\" Url=\"file://$work/host.tar.gz\" Hash=\"$hash_host\" Targets=\"$host;$other\" />"
rejected twice CD0001

project wrong clang "    <PrebuiltLibrary Include=\"answer\" Url=\"file://$work/host.tar.gz\" Hash=\"sha256-$(printf '0%.0s' {1..64})\" Targets=\"$host\" />"
rejected wrong CD0010

(cd "$work/static" && $CDC deps) > "$work/deps"
grep -q "answer" "$work/deps"
grep -q "native" "$work/deps"
grep -q "${hash_host:7:12}" "$work/deps"
