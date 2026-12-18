set -euo pipefail

work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
sdk="$(cd ../../../sdk/CDelta.Sdk/Sdk && pwd)"
export HOME="$work/home"
export XDG_CACHE_HOME="$work/xdg"
mkdir -p "$HOME" "$XDG_CACHE_HOME" "$work/app"
cd "$work/app"

cat > app.csproj <<END
<Project>
  <Import Project="$sdk/Sdk.props" />
  <Import Project="$sdk/Sdk.targets" />
</Project>
END
printf 'static class Program { static int Main() => 0; }\n' > main.csz

$CDC build app.csproj --toolchain zig -o "$work/program"
"$work/program"

test -d "$XDG_CACHE_HOME/cdelta/zig"
test ! -e "$HOME/.cache/zig"
test ! -e "$XDG_CACHE_HOME/zig"
test ! -e "$work/app/.zig-cache"
test -d obj/cdelta/zig-local
test -z "$(ls -A obj/cdelta/zig-local)"

cp main.csz script.csz
$CDC build script.csz --toolchain zig -o "$work/script"
test ! -e "$HOME/.cache/zig"
test ! -e "$XDG_CACHE_HOME/zig"
for local in "$XDG_CACHE_HOME"/cdelta/files/*/zig-local; do
    test -z "$(ls -A "$local")"
done
