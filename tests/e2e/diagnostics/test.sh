set -euo pipefail

work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
sdk="$(cd ../../../sdk/CDelta.Sdk/Sdk && pwd)"
escape="$(printf '\033')"

fails() {
    set +e
    $CDC build "$@" -o "$work/out" > "$work/standard" 2> "$work/errors"
    status=$?
    set -e
    test "$status" = 1
    test ! -s "$work/standard"
}

cat > "$work/main.csz" <<'END'
static class Program
{
    static int Main()
    {
        int value = 0;
        value = value;
        return value;
    }
}
END
$CDC build "$work/main.csz" -o "$work/out" > "$work/standard" 2> "$work/errors"
test ! -s "$work/standard"
grep -q "^$work/main.csz(6,9): warning CS1717: " "$work/errors"
$CDC build "$work/main.csz" -o "$work/out" --color always 2> "$work/colored"
grep -q "): ${escape}\[33mwarning${escape}\[0m CS1717: " "$work/colored"
sed "s/${escape}\[[0-9]*m//g" "$work/colored" | cmp - "$work/errors"

fails "$work/main.csz" --target nowhere
grep -q '^cdc: error CD0006: ' "$work/errors"
grep -q '^cdc: note: target nowhere$' "$work/errors"

mkdir "$work/sysroot"
CDELTA_SYSROOT_AARCH64_LINUX_GNU="$work/sysroot" fails "$work/main.csz" --target aarch64-linux-gnu --toolchain clang
grep -q '^cdc: error CD0002: ' "$work/errors"
grep -q '^cdc: note: target aarch64-linux-gnu, toolchain clang$' "$work/errors"
grep -q "signal.h' file not found" "$work/errors"
if grep -q 'CD0003' "$work/errors"; then cat "$work/errors" >&2; exit 1; fi

mkdir "$work/project"
cat > "$work/project/app.csproj" <<END
<Project>
  <Import Project="$sdk/Sdk.props" />
  <ItemGroup>
    <CSource Include="broken.c" />
  </ItemGroup>
  <Import Project="$sdk/Sdk.targets" />
</Project>
END
cp "$work/main.csz" "$work/project/main.csz"
printf 'int one(void) { return missing; }\n' > "$work/project/broken.c"
fails "$work/project/app.csproj"
grep -q "^$work/project/broken.c: error CD0004: " "$work/errors"
grep -q "^$work/project/broken.c(1,24): note: error: " "$work/errors"
test "$(grep -cvE '^[^ ].*: (error|warning|note)' "$work/errors")" = 0
fails "$work/project/app.csproj" --verbose
grep -q "^$work/project/broken.c:1:24: error: " "$work/errors"

if grep -q '(0,0)' "$work/errors"; then echo "a diagnostic has the position (0,0)" >&2; exit 1; fi

mkdir "$work/none"
sed 's#<ItemGroup>#<PropertyGroup><OutputType>None</OutputType></PropertyGroup>\n  <ItemGroup>#; s#<CSource Include="broken.c" />##' "$work/project/app.csproj" > "$work/none/app.csproj"
echo 'public static class Numbers { public static int One() => 1; }' > "$work/none/numbers.csz"
$CDC build "$work/none/app.csproj" 2> "$work/errors" || { cat "$work/errors"; exit 1; }
test ! -e "$work/none/bin"
set +e
$CDC run "$work/none/app.csproj" 2> "$work/errors"
status=$?
set -e
test "$status" = 1
grep -q "^$work/none/app.csproj: error CD0001: " "$work/errors"
