set -euo pipefail

work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT

mkdir "$work/fresh"
(cd "$work/fresh" && $CDC init)
test -f "$work/fresh/fresh.csproj"
test -f "$work/fresh/Program.csz"
test -f "$work/fresh/.gitignore"
python3 -I - "$work/fresh/.vscode/launch.json" <<'PY'
import json, sys
configurations = json.load(open(sys.argv[1]))["configurations"]
assert configurations == [{"type": "cdelta", "request": "launch", "name": "CΔ: debug", "program": "${workspaceFolder}/fresh.csproj"}], configurations
PY
set +e
(cd "$work/fresh" && $CDC init > "$work/again" 2>&1)
status=$?
set -e
test "$status" = 1
grep -q CD0001 "$work/again"
mkdir -p "$work/kept/.vscode"
echo '{"configurations": []}' > "$work/kept/.vscode/launch.json"
(cd "$work/kept" && $CDC init)
test "$(cat "$work/kept/.vscode/launch.json")" = '{"configurations": []}'
test -f "$work/kept/kept.csproj"
mkdir "$work/Parser"
(cd "$work/Parser" && $CDC init --lib)
grep -q 'public static class Parser' "$work/Parser/Library.csz"
grep -q '<OutputType>Library</OutputType>' "$work/Parser/Parser.csproj"
mkdir "$work/my-lib.core"
(cd "$work/my-lib.core" && $CDC init --lib)
grep -q 'public static class MyLibCore' "$work/my-lib.core/Library.csz"
mkdir "$work/2d"
set +e
(cd "$work/2d" && $CDC init --lib > "$work/digit" 2>&1)
status=$?
set -e
test "$status" = 1
grep -q CD0001 "$work/digit"
test ! -e "$work/2d/2d.csproj"

echo 'static class Program { static void Main() { } }' > "$work/2d/2d.csz"
set +e
$CDC build "$work/2d/2d.csz" > "$work/file" 2>&1
status=$?
set -e
test "$status" = 1
grep -q 'CD0001' "$work/file"

mkdir "$work/named"
cp "$work/fresh/Program.csz" "$work/named/"
cat > "$work/named/named.csproj" <<END
<Project>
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
