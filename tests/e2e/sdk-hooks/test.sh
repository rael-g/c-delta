set -euo pipefail

work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
export XDG_CACHE_HOME="$work/cache"
export MSBUILDDISABLENODEREUSE=1
sdk="$(cd ../../../sdk/CDelta.Sdk/Sdk && pwd)"
sample="$(cd ../../../samples/generated-fields && pwd)"

cp "$sample"/*.csz "$sample"/*.csproj "$sample"/fields.txt "$work/"
sed -i "s#\(\.\./\)*sdk/CDelta.Sdk/Sdk#$sdk#" "$work/generated-fields.csproj"
cd "$work"

dotnet msbuild -restore -t:Compile -p:DesignTimeBuild=true -p:SkipCompilerExecution=true -p:ProvideCommandLineArgs=true -getItem:CscCommandLineArgs > "$work/design" 2>&1 || { cat "$work/design"; exit 1; }
test -f obj/cdelta/generated/Hooks.Generate/Settings.cszz
grep -q 'generated/Hooks.Generate/Settings.csz' "$work/design" || { cat "$work/design"; exit 1; }

dotnet run > "$work/run" 2>&1 || { cat "$work/run"; exit 1; }
grep -q GF0001 "$work/run" || dotnet build --no-incremental > "$work/run" 2>&1
grep -q GF0001 "$work/run" || { cat "$work/run"; exit 1; }
