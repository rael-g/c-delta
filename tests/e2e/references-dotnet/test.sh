set -euo pipefail

work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
sdk="$(cd ../../../sdk/CDelta.Sdk/Sdk && pwd)"
cp -r ../references/lib ../references/middle ../references/app ../references/tests ../references/cycle "$work/"
rm -rf "$work"/*/obj "$work"/*/bin "$work"/cycle/*/obj "$work"/cycle/*/bin
sed -i "s#\(\.\./\)*sdk/CDelta.Sdk/Sdk#$sdk#" "$work"/*/*.csproj "$work"/cycle/*/*.csproj
cd "$work"

dotnet build tests/tests.csproj > "$work/build" 2>&1 || { cat "$work/build"; exit 1; }
test -n "$(find lib/bin -name 'liblib.a')"
