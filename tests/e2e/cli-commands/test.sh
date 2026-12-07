set -euo pipefail

work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT

set +e
$CDC > "$work/usage" 2>&1
status=$?
set -e
test "$status" = 2
for command in build run test symbolize generate project lsp cimport refasm fetch ir fmt fix init targets toolchain cmake version add remove deps recipe publish; do
    grep -q "cdc $command" "$work/usage"
done
grep -q 'cdc toolchain install <target>' "$work/usage"
grep -q 'cdc <file.cs> \[args\]' "$work/usage"

$CDC version > "$work/version"
for name in cdc corelib roslyn libclang toolchain; do
    grep -q "^$name " "$work/version"
done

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
