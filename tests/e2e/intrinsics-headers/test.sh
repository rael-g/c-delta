set -euo pipefail

work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
export WINEDEBUG=-all

$CDC build intrinsics-headers.csproj --toolchain zig --target x86_64-linux-gnu -o "$work/linux/program"
"$work/linux/program"

$CDC build intrinsics-headers.csproj --toolchain zig --target x86_64-windows-gnu -o "$work/windows/program"
wine "$work/windows/program"

rm -rf obj bin
