set -euo pipefail

trap 'rm -rf obj bin' EXIT

$CDC test thing.csproj --dump-ir final

grep -q '^#\[ann.owned(release=fn(ptr<opaque thing> nullable many) -> void fn thing_drop)\]$' obj/cdelta/ir/final.ir
