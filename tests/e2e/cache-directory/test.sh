set -euo pipefail

work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
sdk="$(cd ../../../sdk/CDelta.Sdk/Sdk && pwd)"
export HOME="$work/home"
export XDG_CACHE_HOME="$work/xdg"
mkdir -p "$HOME" "$XDG_CACHE_HOME"
variable="$work/variable"
property="$work/property"
unset CDELTA_CACHE_DIR

printf 'static class Program { static int Main() => 7; }\n' > "$work/script.csz"
cd "$work"
set +e
CDELTA_CACHE_DIR="$variable" $CDC run script.csz > "$work/log" 2>&1
status=$?
set -e
test "$status" = 7 || { cat "$work/log"; exit 1; }
test -n "$(find "$variable/files" -name script -type f)"
test -z "$(ls -A "$XDG_CACHE_HOME")"
test ! -e "$HOME/.cache"
test ! -e "$work/script"
CDELTA_CACHE_DIR="$variable" $CDC cache > "$work/listing"
grep -q '^user files: [1-9]' "$work/listing" || { cat "$work/listing"; exit 1; }

project() {
    mkdir -p "$work/$1"
    cat > "$work/$1/$1.csproj" <<END
<Project>
  <Import Project="$sdk/Sdk.props" />
$2
  <Import Project="$sdk/Sdk.targets" />
</Project>
END
    printf 'static class Program { static int Main() => 0; }\n' > "$work/$1/main.csz"
}

project configured "<PropertyGroup><CDeltaCacheDir>$property</CDeltaCacheDir></PropertyGroup>"
project plain ""

built() {
    (cd "$work/$1" && $CDC build "$1.csproj" --toolchain zig -o "$work/$1/program" > "$work/log" 2>&1) || { cat "$work/log"; exit 1; }
}

CDELTA_CACHE_DIR="$variable" built configured
test -d "$property/zig"
test ! -e "$variable/zig"
test ! -e "$XDG_CACHE_HOME/cdelta"
(cd configured && CDELTA_CACHE_DIR="$variable" $CDC cache) | grep -q '^user zig: [1-9]'

rm -rf "$property" "$variable"
CDELTA_CACHE_DIR="$variable" built plain
test -d "$variable/zig"
test ! -e "$property"
test ! -e "$XDG_CACHE_HOME/cdelta"

rm -rf "$variable"
built plain
test -d "$XDG_CACHE_HOME/cdelta/zig"
test ! -e "$variable"
test ! -e "$property"
