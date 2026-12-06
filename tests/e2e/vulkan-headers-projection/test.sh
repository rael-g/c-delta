set -euo pipefail

work="$(mktemp -d)"
trap 'rm -rf "$work" obj bin' EXIT

$CDC project vulkan-headers-projection.csproj --check
$CDC build vulkan-headers-projection.csproj -o "$work/vulkan"
test -x "$work/vulkan"
