set -euo pipefail

work="$(mktemp -d)"
trap 'rm -rf "$work" one/obj one/bin' EXIT

rm -rf one/obj one/bin
$CDC build one/digest.csproj --target x86_64-linux-gnu -p:Kind=Static --emit-c -o "$work/one"
cp -r one/obj/cdelta "$work/emitted-one"

for compiler in gcc clang; do
    cmake -S . -B "$work/$compiler" -DCMAKE_C_COMPILER="$compiler" -DONE="$work/emitted-one" > /dev/null
    cmake --build "$work/$compiler" > "$work/$compiler.log" 2>&1 || { cat "$work/$compiler.log" >&2; exit 1; }
    "$work/$compiler/consumer"
done
