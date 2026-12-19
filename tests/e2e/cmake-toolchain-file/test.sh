set -euo pipefail

work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
export WINEDEBUG=-all
sdk="$(cd ../../../sdk/CDelta.Sdk/Sdk && pwd)"
source_dir="$(pwd)"
machine_of() {
    readelf -h "$1" | awk -F: '/Machine/ { gsub(/^ +/, "", $2); print $2 }'
}

configure() {
    local target="$1" build="$work/$1"
    local file
    file="$($CDC toolchain --target "$target" --cmake)"
    test -f "$file"
    test "$file" = "$($CDC toolchain --target "$target" --cmake)"
    cmake -S "$source_dir" -B "$build" -G "Unix Makefiles" -DCMAKE_BUILD_TYPE=Release \
        -DCMAKE_TOOLCHAIN_FILE="$file" > "$work/$target.log" 2>&1 || { cat "$work/$target.log"; return 1; }
    cmake --build "$build" >> "$work/$target.log" 2>&1 || { cat "$work/$target.log"; return 1; }
}

host="$($CDC toolchain --json | python3 -c 'import json,sys; print(json.load(sys.stdin)["target"])')"
configure "$host"
test "$("$work/$host/app")" = "answer 42"
test -f "$work/$host/libanswer.a"

$CDC toolchain --target "$host" --cmake --json > "$work/toolchain.json"
python3 - "$work/toolchain.json" "$($CDC toolchain --target "$host" --cmake)" <<'PY'
import json, sys
data = json.load(open(sys.argv[1]))
assert data["cmakeToolchainFile"] == sys.argv[2], data
PY
$CDC toolchain --target "$host" --json | python3 -c 'import json,sys; assert "cmakeToolchainFile" not in json.load(sys.stdin)'

mkdir "$work/program"
cat > "$work/program/program.csproj" <<END
<Project>
  <Import Project="$sdk/Sdk.props" />
  <PropertyGroup>
    <OutputType>Exe</OutputType>
  </PropertyGroup>
  <ItemGroup>
    <NativeLibraryDir Include="$work/$host" />
    <NativeLibrary Include="answer" />
    <CIncludeDir Include="$source_dir/lib" />
  </ItemGroup>
  <Import Project="$sdk/Sdk.targets" />
</Project>
END
cat > "$work/program/Program.csz" <<'END'
using System.Runtime.InteropServices;

static class Program
{
    [DllImport("answer")]
    private static extern int answer();

    static int Main() => answer() - 42;
}
END
$CDC build "$work/program/program.csproj" -o "$work/program/out" > "$work/program.log" 2>&1 || { cat "$work/program.log"; exit 1; }
"$work/program/out"

configure aarch64-linux-gnu
test "$(machine_of "$work/aarch64-linux-gnu/app")" = "AArch64"

if [[ -n "${CDELTA_FULL:-}" ]]; then
    configure x86_64-windows-gnu
    test "$(head -c 2 "$work/x86_64-windows-gnu/app.exe")" = "MZ"
    file "$work/x86_64-windows-gnu/app.exe" | grep -q 'PE32+'
    test "$(wine "$work/x86_64-windows-gnu/app.exe" | tr -d '\r')" = "answer 42"
fi
