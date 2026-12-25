set -euo pipefail

work="$(mktemp -d)"
trap 'rm -rf "$work" one/obj one/bin two/obj two/bin' EXIT

for library in one two; do
    rm -rf "$library/obj" "$library/bin"
    $CDC build "$library/digest.csproj" --target x86_64-linux-gnu -p:Kind=Static --emit-c -o "$work/$library"
    cp -r "$library/obj/cdelta" "$work/emitted-$library"
done

for compiler in gcc clang; do
    cmake -S . -B "$work/$compiler" -DCMAKE_C_COMPILER="$compiler" -DONE="$work/emitted-one" -DTWO="$work/emitted-two" > /dev/null
    cmake --build "$work/$compiler" > "$work/$compiler.log" 2>&1 || { cat "$work/$compiler.log" >&2; exit 1; }
    "$work/$compiler/consumer"
    "$work/$compiler/host"
done
