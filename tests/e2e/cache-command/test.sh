set -euo pipefail

work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
sdk="$(cd ../../../sdk/CDelta.Sdk/Sdk && pwd)"
export XDG_CACHE_HOME="$work/cache"
cache="$XDG_CACHE_HOME/cdelta"
app="$work/app"

mkdir -p "$app"
cat > "$app/app.csproj" <<END
<Project>
  <Import Project="$sdk/Sdk.props" />
  <ItemGroup>
    <CSource Include="answer.c" />
  </ItemGroup>
  <Import Project="$sdk/Sdk.targets" />
</Project>
END
printf 'int answer(void) { return 7; }\n' > "$app/answer.c"
cat > "$app/main.csz" <<'END'
using System.Runtime.InteropServices;

static class Program
{
    [DllImport("c")]
    private static extern int answer();

    static int Main() => answer() - 7;
}
END

cd "$app"
$CDC build app.csproj -o "$work/program" > "$work/log" 2>&1 || { cat "$work/log"; exit 1; }
mkdir -p "$cache/zig/o/entry" "$cache/sources/fetched"
echo data > "$cache/zig/o/entry/object"
echo data > "$cache/sources/fetched/file"
$CDC toolchain --cmake > "$work/toolchain-file"
test -f "$(cat "$work/toolchain-file")"

$CDC cache > "$work/listing"
for name in "user comptime" "user verdicts" "user objects" "user files" "user zig" "user toolchains" "user sources" "project imports-cache" "project hooks" "project zig-local"; do
    grep -q "^$name: " "$work/listing" || { cat "$work/listing"; exit 1; }
done
grep -q '^user sources: .* (kept)$' "$work/listing"
grep -q '^user zig: 5 B$' "$work/listing"
grep -q '^user toolchains: [1-9]' "$work/listing"
grep -q '^user verdicts: [1-9]' "$work/listing"
grep -q '^user objects: [1-9]' "$work/listing"
grep -q '^project zig-local: 0 B$' "$work/listing"

$CDC cache clean > "$work/cleaned"
grep -q '^user zig: 0 B$' "$work/cleaned"
grep -q '^user toolchains: 0 B$' "$work/cleaned"
test -z "$(ls -A "$cache/toolchains")"
grep -q '^user verdicts: 0 B$' "$work/cleaned"
grep -q '^user objects: 0 B$' "$work/cleaned"
grep -q '^project imports-cache: 0 B$' "$work/cleaned"
grep -q '^user sources: 5 B (kept)$' "$work/cleaned"
test -z "$(ls -A "$cache/verdicts")"
test -z "$(ls -A "$cache/objects")"
test ! -e "$cache/zig/o/entry"
test -e "$cache/sources/fetched/file"

$CDC build app.csproj -o "$work/program" > "$work/log" 2>&1 || { cat "$work/log"; exit 1; }
"$work/program"
$CDC cache | grep -q '^user verdicts: [1-9]'
$CDC cache | grep -q '^user objects: [1-9]'

mkdir "$work/empty"
cd "$work/empty"
$CDC cache > "$work/outside"
grep -q '^user comptime: ' "$work/outside"
if grep -q '^project ' "$work/outside"; then echo "cdc cache outside a project listed project caches" >&2; exit 1; fi
