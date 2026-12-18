set -euo pipefail

work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
sdk="$(cd ../../../sdk/CDelta.Sdk/Sdk && pwd)"
cp -r ../references/lib ../references/middle ../references/app ../references/tests ../references/cycle "$work/"
rm -rf "$work"/*/obj "$work"/*/bin "$work"/cycle/*/obj "$work"/cycle/*/bin
sed -i "s#\(\.\./\)*sdk/CDelta.Sdk/Sdk#$sdk#" "$work"/*/*.csproj "$work"/cycle/*/*.csproj

sed -i 's/Numbers.Double(21)/Numbers.Double(21) + Numbers.Hidden()/' "$work/app/Program.csz"
set +e
$CDC build "$work/app/app.csproj" > "$work/internal" 2>&1
status=$?
set -e
test "$status" = 1
grep -q 'CS0117\|CS0122' "$work/internal" || { cat "$work/internal"; exit 1; }

set +e
$CDC build "$work/cycle/b/b.csproj" > "$work/cycle.log" 2>&1
status=$?
set -e
test "$status" = 1
grep -q 'cycle' "$work/cycle.log" || { cat "$work/cycle.log"; exit 1; }
