set -euo pipefail

source ../sdk-common.sh

application

cd "$work/my-app"
defines() {
    dotnet msbuild -getProperty:DefineConstants "$@" | tr ';' '\n'
}
defines -p:CDeltaTarget=aarch64-windows-gnu > "$work/symbols"
for symbol in ARCH_AARCH64 OS_WINDOWS ABI_GNU LINK_LIBC MODE_DEBUG DEBUG; do
    grep -qx "$symbol" "$work/symbols" || { cat "$work/symbols"; exit 1; }
done
defines -p:OptimizeMode=ReleaseSafe > "$work/symbols"
if grep -qx DEBUG "$work/symbols"; then echo "a build that is not Debug defines DEBUG" >&2; exit 1; fi
defines -p:CDeltaTarget=thumbv7em-none-eabihf > "$work/symbols"
grep -qx ARCH_ARM "$work/symbols"
grep -qx OS_FREESTANDING "$work/symbols"
if grep -qE '^(LINK_LIBC|ABI_.*|OS_LINUX)$' "$work/symbols"; then echo "a freestanding build defines a symbol of a hosted one" >&2; exit 1; fi
