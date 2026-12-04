set -euo pipefail

work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT

mkdir "$work/fresh"
(cd "$work/fresh" && $CDC init)
test -f "$work/fresh/fresh.csproj"
test -f "$work/fresh/Program.cs"
test -f "$work/fresh/.gitignore"
set +e
(cd "$work/fresh" && $CDC init > "$work/again" 2>&1)
status=$?
set -e
test "$status" = 1
grep -q CD0001 "$work/again"
mkdir "$work/Parser"
(cd "$work/Parser" && $CDC init --lib)
grep -q 'public static class Parser' "$work/Parser/Library.cs"
grep -q '<OutputType>Library</OutputType>' "$work/Parser/Parser.csproj"
mkdir "$work/my-lib.core"
(cd "$work/my-lib.core" && $CDC init --lib)
grep -q 'public static class MyLibCore' "$work/my-lib.core/Library.cs"
mkdir "$work/2d"
set +e
(cd "$work/2d" && $CDC init --lib > "$work/digit" 2>&1)
status=$?
set -e
test "$status" = 1
grep -q CD0001 "$work/digit"
test ! -e "$work/2d/2d.csproj"

echo 'static class Program { static void Main() { } }' > "$work/2d/2d.cs"
set +e
$CDC build "$work/2d/2d.cs" > "$work/file" 2>&1
status=$?
set -e
test "$status" = 1
grep -q 'CD0001' "$work/file"

mkdir "$work/named"
cp "$work/fresh/Program.cs" "$work/named/"
cat > "$work/named/named.csproj" <<END
<Project Sdk="Microsoft.NET.Sdk">
  <Import Project="$PWD/../../../sdk/CDelta.Sdk/Sdk/Sdk.props" />
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <PackageName>not valid</PackageName>
  </PropertyGroup>
  <Import Project="$PWD/../../../sdk/CDelta.Sdk/Sdk/Sdk.targets" />
</Project>
END
set +e
$CDC build "$work/named/named.csproj" > "$work/explicit" 2>&1
status=$?
set -e
test "$status" = 1
grep -q 'PackageName not valid' "$work/explicit"
