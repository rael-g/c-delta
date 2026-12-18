set -euo pipefail

source ../sdk-common.sh

dotnet tool install CDelta.Cli --tool-path "$work/tool" --configfile "$work/nuget.config" > "$work/tool-install" 2>&1 || { cat "$work/tool-install"; exit 1; }
mkdir "$work/by-tool"
cd "$work/by-tool"
printf 'static class Program { static int Main() => 3; }\n' > one.csz
"$work/tool/cdc" build one.csz -o "$work/by-tool/one" > "$work/tool-build" 2>&1 || { cat "$work/tool-build"; exit 1; }
set +e
"$work/by-tool/one"
status=$?
set -e
test "$status" = 3
