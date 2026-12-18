set -euo pipefail

work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT

set +e
$CDC > "$work/usage" 2>&1
status=$?
set -e
test "$status" = 2
for command in build ir cache targets run test symbolize generate project lsp cimport refasm fetch init toolchain version add remove recipe publish; do
    grep -q "cdc $command" "$work/usage"
done

$CDC version > "$work/version"
for name in cdc corelib roslyn libclang toolchain; do
    grep -q "^$name " "$work/version"
done

$CDC targets > "$work/targets"
grep -q '^x86_64-linux-gnu tier 1$' "$work/targets"
grep -q '^x86_64-linux-musl tier 2$' "$work/targets"
grep -q '^thumbv6m-none-eabi tier 3$' "$work/targets"

printf 'static class P { static int Main() => 0; }\n' > "$work/ir.csz"
for stage in lowered instantiated final; do
    $CDC ir "$work/ir.csz" --stage "$stage" -o "$work/ir-out" > "$work/ir" 2>&1
    grep -q 'Main' "$work/ir"
done
set +e
$CDC ir "$work/ir.csz" > /dev/null 2>&1
status=$?
set -e
test "$status" = 2

$CDC toolchain --target x86_64-linux-gnu > "$work/toolchain"
grep -q '^target: x86_64-linux-gnu$' "$work/toolchain"
grep -q '^toolchain: ' "$work/toolchain"
grep -q '^executable: ' "$work/toolchain"
grep -q '^include: ' "$work/toolchain"

$CDC toolchain --target x86_64-linux-gnu.2.34 --json > "$work/toolchain.json"
python3 - "$work/toolchain.json" <<'PY'
import json, sys
data = json.load(open(sys.argv[1]))
assert data["target"] == "x86_64-linux-gnu"
assert data["toolchain"] and data["executable"] and data["version"]
assert isinstance(data["includeDirectories"], list) and data["includeDirectories"]
PY

$CDC toolchain > "$work/native"
grep -q '^target: ' "$work/native"

set +e
$CDC toolchain --target riscv64-linux-gnu > "$work/unknown" 2>&1
status=$?
set -e
test "$status" = 1
grep -q CD0006 "$work/unknown"
