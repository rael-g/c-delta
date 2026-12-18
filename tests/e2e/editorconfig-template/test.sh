set -euo pipefail

sdk="$(cd ../../../sdk/CDelta.Sdk/Sdk && pwd)"
work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
export XDG_CACHE_HOME="$work/cache"

project() {
    cat > "$1/app.csproj" <<END
<Project>
  <Import Project="$sdk/Sdk.props" />
  <PropertyGroup>
    <OutputType>Exe</OutputType>
  </PropertyGroup>
  <Import Project="$sdk/Sdk.targets" />
</Project>
END
}

mkdir -p "$work/top/nested"
(cd "$work/top" && dotnet new editorconfig > /dev/null)
cp "$work/top/.editorconfig" "$work/template"

printf 'static class Fmt\n{\nstatic int Add(int a,int b)\n{\nreturn a+b;\n}\n}\n' > "$work/top/Fmt.csz"
$CDC fmt "$work/top/Fmt.csz" > /dev/null
grep -q '^    static int Add(int a, int b)$' "$work/top/Fmt.csz"
test "$(grep -c '^{$' "$work/top/Fmt.csz")" = 1

printf 'root = false\n[*.cs]\nindent_size = 2\ncsharp_new_line_before_open_brace = none\n' > "$work/top/nested/.editorconfig"
printf 'static class Fmt\n{\nstatic int Add(int a,int b)\n{\nreturn a+b;\n}\n}\n' > "$work/top/nested/Fmt.csz"
$CDC fmt "$work/top/nested/Fmt.csz" > /dev/null
grep -q '^  static int Add(int a, int b) {$' "$work/top/nested/Fmt.csz"

printf 'using Std;\nstatic class Program\n{\n    static int Main()\n    {\n        try\n        {\n            Console.WriteLine("x"u8);\n        }\n        finally\n        {\n        }\n        return 0;\n    }\n}\n' > "$work/top/Program.csz"
project "$work/top"
set +e
$CDC build "$work/top/app.csproj" -o "$work/rejected" > "$work/rejected.out" 2>&1
status=$?
set -e
test "$status" = 1
grep -q 'error CD1010' "$work/rejected.out" || { cat "$work/rejected.out"; exit 1; }

printf 'dotnet_diagnostic.CD1010.severity = none\n' >> "$work/top/nested/.editorconfig"
cp "$work/top/Program.csz" "$work/top/nested/Program.csz"
project "$work/top/nested"
set +e
$CDC build "$work/top/nested/app.csproj" -o "$work/kept" > "$work/kept.out" 2>&1
status=$?
set -e
test "$status" = 1
grep -q 'nested/Program.csz(.*error CD1010' "$work/kept.out" || { cat "$work/kept.out"; exit 1; }
grep -q 'nested/.editorconfig(5,1): warning CD0015: .*dotnet_diagnostic.cd1010.severity' "$work/kept.out" || { cat "$work/kept.out"; exit 1; }

cmp "$work/top/.editorconfig" "$work/template"
