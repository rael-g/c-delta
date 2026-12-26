set -euo pipefail

root="$(cd ../../.. && pwd)"
sdk="$root/sdk/CDelta.Sdk/Sdk"
work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
export XDG_CACHE_HOME="$work/cache"

printf 'using Std;\nstatic class Program\n{\n    static int Main()\n    {\n        Console.WriteLine("loose"u8);\n        return 7;\n    }\n}\n' > "$work/loose.csz"
set +e
$CDC run "$work/loose.csz" -o "$work/loose" > "$work/loose.out"
status=$?
set -e
test "$status" = 7
test "$(cat "$work/loose.out")" = loose

cp "$work/loose.csz" "$work/accepted.cs"
set +e
$CDC run "$work/accepted.cs" -o "$work/accepted" > /dev/null
status=$?
set -e
test "$status" = 7

project() {
    mkdir -p "$work/$1"
    cat > "$work/$1/$1.csproj" <<END
<Project>
  <Import Project="$sdk/Sdk.props" />
  <Import Project="$sdk/Sdk.targets" />
</Project>
END
}

project only
printf 'namespace Sample;\n\npublic static class Numbers\n{\n    public static int Six() => 6;\n}\n' > "$work/only/Numbers.csz"
printf 'static class Program\n{\n    static int Main() => Sample.Numbers.Six();\n}\n' > "$work/only/Program.csz"
$CDC build "$work/only/only.csproj" -o "$work/only/out"
set +e
"$work/only/out"
status=$?
set -e
test "$status" = 6

project mixed
printf 'namespace Sample;\n\npublic static class Numbers\n{\n    public static int Six() => 6;\n}\n' > "$work/mixed/Numbers.cs"
printf 'static class Program\n{\n    static int Main() => Sample.Numbers.Six() + 1;\n}\n' > "$work/mixed/Program.csz"
$CDC build "$work/mixed/mixed.csproj" -o "$work/mixed/out"
set +e
"$work/mixed/out"
status=$?
set -e
test "$status" = 7

printf 'static class Fmt\n{\nstatic int Add(int a,int b)\n{\nreturn a+b;\n}\n}\n' > "$work/Fmt.csz"
set +e
$CDC fmt --check "$work/Fmt.csz" > /dev/null
status=$?
set -e
test "$status" = 1
$CDC fmt "$work/Fmt.csz" > /dev/null
$CDC fmt --check "$work/Fmt.csz" > /dev/null
grep -q '^    static int Add(int a, int b)$' "$work/Fmt.csz"

mkdir "$work/tree"
cp "$work/only/Numbers.csz" "$work/tree/"
printf 'static class Messy{static int One()=>1;}\n' > "$work/tree/Messy.csz"
printf 'static class Other{static int Two()=>2;}\n' > "$work/tree/Other.txt"
set +e
$CDC fmt --check "$work/tree" > "$work/listed"
status=$?
set -e
test "$status" = 1
grep -q 'Messy.csz' "$work/listed"
if grep -q 'Other.txt' "$work/listed"; then echo "cdc fmt --check listed Other.txt" >&2; exit 1; fi
