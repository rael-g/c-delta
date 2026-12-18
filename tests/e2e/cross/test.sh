set -euo pipefail

work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
export WINEDEBUG=-all
sysroot="${CDELTA_SYSROOT_AARCH64_LINUX_GNU:-/usr/aarch64-linux-gnu}"

magic() {
    head -c "$2" "$1" | od -An -tx1 | tr -d ' \n'
}

build() {
    $CDC build Program.csz --target "$1" -o "$work/$1/hello"
}

build x86_64-linux-gnu
test "$("$work/x86_64-linux-gnu/hello")" = "hello"

if [[ -n "${CDELTA_FULL:-}" ]]; then
    build x86_64-linux-musl
    test "$("$work/x86_64-linux-musl/hello")" = "hello"
    build aarch64-linux-gnu
    test "$(qemu-aarch64 -L "$sysroot" "$work/aarch64-linux-gnu/hello")" = "hello"
    build x86_64-windows-gnu
    test "$(wine "$work/x86_64-windows-gnu/hello" | tr -d '\r')" = "hello"
    build aarch64-macos-none
    test "$(magic "$work/aarch64-macos-none/hello" 4)" = "cffaedfe"
    build wasm32-wasi-musl
    test "$(magic "$work/wasm32-wasi-musl/hello" 4)" = "0061736d"
fi
