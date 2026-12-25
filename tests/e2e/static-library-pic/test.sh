set -euo pipefail

work="$(mktemp -d)"
trap 'rm -rf "$work" obj bin' EXIT

for toolchain in gcc clang zig; do
    into="$work/$toolchain"
    case "$toolchain" in
        zig) link=(zig cc -target x86_64-linux-gnu) ;;
        *) link=("$toolchain") ;;
    esac
    $CDC build table.csproj --target x86_64-linux-gnu --toolchain "$toolchain" -o "$into"
    "${link[@]}" -shared -fPIC user.c -Wl,--whole-archive "$into/lib/libtable.a" -Wl,--no-whole-archive -o "$into/libuser.so"
    "${link[@]}" host.c "$into/libuser.so" -Wl,-rpath,"$into" -o "$into/host"
    "$into/host"
done
