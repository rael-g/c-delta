set -euo pipefail

root="$(cd ../../.. && pwd)"
library="$root/artifacts/roslyn"
work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT

clang client.c "$library/cdelta-roslyn.so" -Wl,-rpath,"$library" -o "$work/client"
cp -r managed "$work/harness"
dotnet build "$work/harness/Managed.csproj" -o "$work/managed" -p:FrontendDirectory="$root/artifacts/bin/CDelta.Roslyn/debug" > "$work/build" 2>&1 || { cat "$work/build"; exit 1; }

projects=()
count=0
for source in "$root"/tests/conformance/*/*.csz; do
    count=$((count + 1))
    mkdir "$work/$count"
    cp "$source" "$work/$count/"
    projects+=("$work/$count" "$work/$count/$(basename "$source")")
done

lib="$root/artifacts/bin/CDelta.Cli/debug/lib"
shards="$(nproc)"
size=$(((count + shards - 1) / shards * 2))
running=()
for ((start = 0; start < ${#projects[@]}; start += size)); do
    "$work/client" "$lib" "${projects[@]:start:size}" &
    running+=($!)
    dotnet "$work/managed/Managed.dll" "$lib" "${projects[@]:start:size}" &
    running+=($!)
done
for process in "${running[@]}"; do
    wait "$process"
done

different=0
for ((i = 1; i <= count; i++)); do
    test -s "$work/$i/native.txt"
    if grep -q '^internal: ' "$work/$i/native.txt"; then echo "cdelta-roslyn reported an internal error" >&2; exit 1; fi
    cmp -s "$work/$i/native.txt" "$work/$i/managed.txt" || { ls "$work/$i"/*.csz; different=1; }
done
test "$different" = 0
