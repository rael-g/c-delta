set -euo pipefail

work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT

package="$($CDC cmake)"
test -f "$package/CDeltaConfig.cmake"
read -r -a words <<< "$CDC"
cdc_list="$(IFS=';'; echo "${words[*]}")"

mkdir "$work/source"
cp -r CMakeLists.txt app parser "$work/source/"
sdk="$(cd ../../../sdk/CDelta.Sdk/Sdk && pwd)"
sed -i "s#\.\./\.\./\.\./\.\./sdk/CDelta.Sdk/Sdk#$sdk#" "$work/source/parser/Parser.csproj"

configure() {
    cmake -S "$work/source" -B "$1" -G "Unix Makefiles" -DCMAKE_BUILD_TYPE="$2" -DCMAKE_C_COMPILER=clang \
        -DCDelta_DIR="$package" -DCDelta_CDC="$cdc_list" -DPARSER_KIND="$3" > /dev/null
}

check_case() {
    local name="$1" build_type="$2" kind="$3" mode="$4" artifact="$5" build="$work/$1"
    configure "$build" "$build_type" "$kind"
    cmake --build "$build" --verbose > "$build.log"
    grep -Eq -- "--mode $mode( |$)" "$build.log"
    grep -q -- "--toolchain clang" "$build.log"
    test -f "$build/cdelta/parser/$artifact"
    test "$("$build/app")" = 105
}

check_case static-debug Debug "" Debug lib/libparser.a
check_case static-release Release "" ReleaseFast lib/libparser.a
check_case shared-debug Debug SHARED Debug lib/libparser.so
check_case shared-release Release SHARED ReleaseFast lib/libparser.so

build="$work/shared-debug"
sed -i 's/value + 100/value + 200/' "$work/source/parser/Parser.csz"
cmake --build "$build" > /dev/null
test "$("$build/app")" = 205
