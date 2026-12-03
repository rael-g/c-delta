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
